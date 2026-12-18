using Microsoft.AspNetCore.Authorization;
using ResourceBooking.Api.Auth;
using ResourceBooking.Api.Configuration;
using System.Text.Encodings.Web;
using ResourceBooking.Application.Interfaces.Integrations;

using Microsoft.AspNetCore.Mvc;
using ResourceBooking.Api.Files;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ResourcesController : ControllerBase
{
    private readonly IResourceService _resourceService;
    private readonly IUserService _userService;
    private readonly ResourcePhotoService _photos;
    private readonly PhotoStorage _storage;

    public ResourcesController(
        IResourceService resourceService,
        IUserService userService, ResourcePhotoService photos, PhotoStorage storage)
    {
        _resourceService = resourceService;
        _userService = userService;
        _photos = photos;
        _storage = storage;
    }

    /// <summary>Get a filtered, sorted and paginated list of resources.</summary>
    /// <param name="parameters">Query filters, sorting and pagination.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200">Page of results.</response>
    /// <response code="400">Invalid query parameters.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ResourceResponseDto>), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    public async Task<ActionResult<PagedResult<ResourceResponseDto>>> GetAll(
        [FromQuery] ResourceQueryParameters parameters,
        CancellationToken cancellationToken)
    {
        if (parameters.MinRate < 0 || parameters.MaxRate < 0 ||
            (parameters.MinRate.HasValue &&
             parameters.MaxRate.HasValue &&
             parameters.MinRate > parameters.MaxRate))
        {
            return Problem(
                title: "Invalid filter parameters",
                detail: "Rates must be non-negative and MinRate cannot exceed MaxRate.",
                statusCode: 400);
        }

        var allowedSortFields = new[] { "name", "rate", "type" };

        if (string.IsNullOrWhiteSpace(parameters.SortBy) || string.IsNullOrWhiteSpace(parameters.Order) ||
            !allowedSortFields.Contains(parameters.SortBy.ToLowerInvariant()) ||
            (parameters.Order.ToLowerInvariant() != "asc" &&
             parameters.Order.ToLowerInvariant() != "desc"))
        {
            return Problem(
                title: "Invalid sorting parameters",
                detail: "SortBy must be name, rate or type. Order must be asc or desc.",
                statusCode: 400);
        }

        var page = await _resourceService.GetPagedAsync(
            parameters,
            cancellationToken);

        return Ok(page);
    }


    /// <summary>Get a resource by identifier.</summary>
    /// <param name="id">Entity identifier.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200">Entity found.</response>
    /// <response code="404">Entity not found.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ResourceResponseDto), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public async Task<ActionResult<ResourceResponseDto>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var resource = await _resourceService.GetByIdAsync(
            id, cancellationToken);

        if (resource is null)
            return NotFound();

        return Ok(MapToDto(resource));
    }

    /// <summary>Create a resource.</summary>
    /// <param name="request">Creation data.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="201">Entity created.</response>
    /// <response code="400">Invalid input or missing referenced entity.</response>
    /// <response code="500">Unexpected server error.</response>
    [Authorize(Policy = AccessRules.ManageResources)]
    [HttpPost]
    [ProducesResponseType(typeof(ResourceResponseDto), 201)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<ActionResult<ResourceResponseDto>> Create(
        CreateResourceRequest request,
        CancellationToken cancellationToken)
    {
        if (request.HourlyRate < 0)
            return Problem(
            title: "Invalid hourly rate",
            detail: "Hourly rate cannot be negative.",
            statusCode: 400);

        if (!User.IsAdmin() && request.OwnerId != User.UserId()) return Forbid();

        var owner = await _userService.GetByIdAsync(
            request.OwnerId, cancellationToken);

        if (owner is null)
            return Problem(
            title: "Owner not found",
            detail: "The specified owner does not exist.",
            statusCode: 400);

        var resource = new Resource
        {
            Name = request.Name.Trim(),
            Type = request.Type.Trim(),
            Description = request.Description?.Trim(),
            PhotoUrl = request.PhotoUrl?.Trim(),
            HourlyRate = request.HourlyRate,
            OwnerId = User.IsAdmin() ? request.OwnerId : User.UserId()
        };

        await _resourceService.CreateAsync(resource, cancellationToken);

        var created = await _resourceService.GetByIdAsync(
            resource.Id, cancellationToken);

        if (created is null)
            return StatusCode(500);

        return CreatedAtAction(
            nameof(GetById),
            new { id = created.Id },
            MapToDto(created));
    }

    /// <summary>Update a resource.</summary>
    /// <param name="id">Entity identifier.</param>
    /// <param name="request">Updated entity data.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="204">Entity updated.</response>
    /// <response code="400">Invalid data.</response>
    /// <response code="404">Entity not found.</response>
    [Authorize(Policy = AccessRules.ManageResources)]
    [HttpPut("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public async Task<IActionResult> Update(
        int id,
        UpdateResourceRequest request,
        CancellationToken cancellationToken)
    {
        if (request.HourlyRate < 0)
            return Problem(title: "Invalid hourly rate", detail: "Hourly rate cannot be negative.", statusCode: 400);

        var resource = await _resourceService.GetByIdAsync(
            id, cancellationToken);

        if (resource is null)
            return NotFound();

        if (!User.CanManage(resource)) return Forbid();
        if (!User.IsAdmin() && request.OwnerId != User.UserId()) return Forbid();

        var owner = await _userService.GetByIdAsync(
            request.OwnerId, cancellationToken);

        if (owner is null)
            return Problem(title: "Owner not found", detail: "Owner does not exist.", statusCode: 400);

        resource.Name = request.Name.Trim();
        resource.Type = request.Type.Trim();
        resource.Description = request.Description?.Trim();
        resource.PhotoUrl = request.PhotoUrl?.Trim();
        resource.HourlyRate = request.HourlyRate;
        resource.OwnerId = User.IsAdmin() ? request.OwnerId : User.UserId();

        await _resourceService.UpdateAsync(resource, cancellationToken);

        return NoContent();
    }

    /// <summary>Delete a resource.</summary>
    /// <param name="id">Entity identifier.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="204">Entity deleted.</response>
    /// <response code="404">Entity not found.</response>
    /// <response code="409">Resource has existing bookings.</response>
    [Authorize(Policy = AccessRules.ManageResources)]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    [ProducesResponseType(typeof(ProblemDetails), 409)]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        var resource = await _resourceService.GetByIdAsync(
            id, cancellationToken);

        if (resource is null)
            return NotFound();

        if (!User.CanManage(resource)) return Forbid();

        if (resource.Bookings.Any())
            return Problem(
            title: "Resource cannot be deleted",
            detail: "Cannot delete a resource that has existing bookings.",
            statusCode: 409);

        if (!await _resourceService.DeleteAsync(id, cancellationToken)) return NotFound();
        _storage.Delete(resource.PhotoFileName);

        return NoContent();
    }

    /// <summary>Upload or replace the resource photo (JPEG or PNG, within the configured file size limit (up to 10 MiB)).</summary>
    /// <param name="id">Resource identifier.</param>
    /// <param name="photo">Image in the multipart/form-data field photo.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200">Photo saved.</response>
    /// <response code="400">Missing, invalid or oversized image.</response>
    /// <response code="404">Resource does not exist.</response>
    /// <response code="413">HTTP request exceeds the hard request limit.</response>
    /// <response code="415">Unsupported request content type.</response>
    [Authorize(Policy = AccessRules.ManageResources)]
    [HttpPost("{id:int}/photo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(RequestBodyLimits.PhotoRequestSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestBodyLimits.PhotoRequestSize)]
    [ProducesResponseType(typeof(ResourceResponseDto), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    [ProducesResponseType(413)]
    [ProducesResponseType(415)]
    public async Task<ActionResult<ResourceResponseDto>> UploadPhoto(int id, IFormFile? photo, CancellationToken cancellationToken)
    {
        var existing = await _resourceService.GetByIdAsync(id, cancellationToken);
        if (existing is null) return NotFound();
        if (!User.CanManage(existing)) return Forbid();
        if (Request.Form.Files.Count != 1 || Request.Form.Count != 0)
            return Problem(title: "Invalid photo", detail: "Send exactly one photo file.", statusCode: 400);
        var status = await _photos.UploadAsync(id, photo, cancellationToken);
        if (status == 404) return NotFound();
        if (status == 400) return Problem(title: "Invalid photo", detail: "Use a non-empty JPEG or PNG within the configured size limit.", statusCode: 400);
        var resource = await _resourceService.GetByIdAsync(id, cancellationToken);
        return resource is null ? NotFound() : Ok(MapToDto(resource));
    }

    /// <summary>Download the current uploaded photo.</summary>
    /// <param name="id">Resource identifier.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200">Image bytes.</response>
    /// <response code="404">Resource or image does not exist.</response>
    [HttpGet("{id:int}/photo")]
    [ProducesResponseType(typeof(FileStreamResult), 200, "image/png", "image/jpeg")]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public async Task<IActionResult> GetPhoto(int id, CancellationToken cancellationToken)
    {
        var photo = await _photos.OpenAsync(id, cancellationToken);
        if (photo is null) return NotFound();
        return File(photo.Value.Content, photo.Value.ContentType);
    }

    /// <summary>Delete the current photo; repeated deletion returns 204.</summary>
    /// <param name="id">Resource identifier.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="204">Photo removed or already absent.</response>
    /// <response code="404">Resource does not exist.</response>
    [Authorize(Policy = AccessRules.ManageResources)]
    [HttpDelete("{id:int}/photo")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public async Task<IActionResult> DeletePhoto(int id, CancellationToken cancellationToken)
    {
        var resource = await _resourceService.GetByIdAsync(id, cancellationToken);
        if (resource is null) return NotFound();
        if (!User.CanManage(resource)) return Forbid();
        return await _photos.DeleteAsync(id, cancellationToken) ? NoContent() : NotFound();
    }

    /// <summary>Estimate the hourly price using the official NBU exchange rate.</summary>
    /// <param name="id">Resource identifier.</param>
    /// <param name="currency">Three-letter currency code, for example USD, EUR or UAH.</param>
    /// <param name="rates">Exchange rate provider.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200">Price estimate, or original UAH price with rateStatus notFound/unavailable.</response>
    /// <response code="400">Invalid currency code.</response>
    /// <response code="404">Resource not found.</response>
    [HttpGet("{id:int}/price")]
    [ProducesResponseType(typeof(ResourcePriceDto), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public async Task<ActionResult<ResourcePriceDto>> GetPrice(int id, [FromQuery] string currency,
        [FromServices] IExchangeRateProvider rates, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3 ||
            !currency.Trim().All(char.IsAsciiLetter))
            return Problem(title: "Invalid currency code", statusCode: 400);
        currency = currency.Trim().ToUpperInvariant();
        var resource = await _resourceService.GetByIdAsync(id, cancellationToken);
        if (resource is null) return NotFound();
        var rate = await rates.GetRateAsync(currency, cancellationToken);
        var rateStatus = rate.Status switch
        {
            ExchangeRateStatus.Success => "success",
            ExchangeRateStatus.NotFound => "notFound",
            _ => "unavailable"
        };
        decimal? converted = rate.Status == ExchangeRateStatus.Success && rate.Rate is > 0
            ? Math.Round(resource.HourlyRate / rate.Rate.Value, 2, MidpointRounding.AwayFromZero) : null;
        return Ok(new ResourcePriceDto(id, resource.HourlyRate, currency, converted, rate.Rate, rate.Date, rateStatus));
    }

    /// <summary>Render resource name and description as encoded plain text in HTML.</summary>
    [HttpGet("{id:int}/card")]
    [Produces("text/html")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetCard(int id, CancellationToken cancellationToken)
    {
        var resource = await _resourceService.GetByIdAsync(id, cancellationToken);
        if (resource is null) return NotFound();
        var name = HtmlEncoder.Default.Encode(resource.Name);
        var description = HtmlEncoder.Default.Encode(resource.Description ?? "");
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
        return Content($"<!doctype html><html lang=\"uk\"><meta charset=\"utf-8\"><title>{name}</title><h1>{name}</h1><p>{description}</p></html>", "text/html; charset=utf-8");
    }

    private static ResourceResponseDto MapToDto(Resource resource)
    {
        return new ResourceResponseDto(
            resource.Id,
            resource.Name,
            resource.Type,
            resource.Description,
            resource.PhotoFileName is null ? resource.PhotoUrl : $"/api/resources/{resource.Id}/photo",
            resource.HourlyRate,
            resource.OwnerId,
            resource.Owner.Username,
            resource.Bookings.Count);
    }
}
