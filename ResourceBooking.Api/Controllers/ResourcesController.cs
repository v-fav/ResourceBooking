
using Microsoft.AspNetCore.Mvc;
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

    public ResourcesController(
        IResourceService resourceService,
        IUserService userService)
    {
        _resourceService = resourceService;
        _userService = userService;
    }

    // GET: api/resources

    [HttpGet]
    public async Task<ActionResult<PagedResult<ResourceResponseDto>>> GetAll(
        [FromQuery] ResourceQueryParameters parameters,
        CancellationToken cancellationToken)
    {
        if (parameters.MinRate < 0 ||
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

        if (!allowedSortFields.Contains(parameters.SortBy.ToLowerInvariant()) ||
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

        var result = new PagedResult<ResourceResponseDto>(
            page.Items.Select(MapToDto).ToList(),
            page.TotalCount,
            page.Page,
            page.PageSize);

        return Ok(result);
    }


    // GET: api/resources/1
    [HttpGet("{id:int}")]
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

    // POST: api/resources
    [HttpPost]
    public async Task<ActionResult<ResourceResponseDto>> Create(
        CreateResourceRequest request,
        CancellationToken cancellationToken)
    {
        if (request.HourlyRate < 0)
            return Problem(
            title: "Invalid hourly rate",
            detail: "Hourly rate cannot be negative.",
            statusCode: 400);

        var owner = await _userService.GetByIdAsync(
            request.OwnerId, cancellationToken);

        if (owner is null)
            return Problem(
            title: "Owner not found",
            detail: "The specified owner does not exist.",
            statusCode: 400);

        var resource = new Resource
        {
            Name = request.Name,
            Type = request.Type,
            Description = request.Description,
            PhotoUrl = request.PhotoUrl,
            HourlyRate = request.HourlyRate,
            OwnerId = request.OwnerId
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

    // PUT: api/resources/1
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        UpdateResourceRequest request,
        CancellationToken cancellationToken)
    {
        if (request.HourlyRate < 0)
            return BadRequest("Hourly rate cannot be negative.");

        var resource = await _resourceService.GetByIdAsync(
            id, cancellationToken);

        if (resource is null)
            return NotFound();

        var owner = await _userService.GetByIdAsync(
            request.OwnerId, cancellationToken);

        if (owner is null)
            return BadRequest("Owner does not exist.");

        resource.Name = request.Name;
        resource.Type = request.Type;
        resource.Description = request.Description;
        resource.PhotoUrl = request.PhotoUrl;
        resource.HourlyRate = request.HourlyRate;
        resource.OwnerId = request.OwnerId;

        await _resourceService.UpdateAsync(resource, cancellationToken);

        return NoContent();
    }

    // DELETE: api/resources/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        var resource = await _resourceService.GetByIdAsync(
            id, cancellationToken);

        if (resource is null)
            return NotFound();

        if (resource.Bookings.Any())
            return Problem(
            title: "Resource cannot be deleted",
            detail: "Cannot delete a resource that has existing bookings.",
            statusCode: 409);

        await _resourceService.DeleteAsync(id, cancellationToken);

        return NoContent();
    }

    private static ResourceResponseDto MapToDto(Resource resource)
    {
        return new ResourceResponseDto(
            resource.Id,
            resource.Name,
            resource.Type,
            resource.Description,
            resource.PhotoUrl,
            resource.HourlyRate,
            resource.OwnerId,
            resource.Owner.Username,
            resource.Bookings.Count);
    }
}
