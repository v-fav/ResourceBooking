
using Microsoft.AspNetCore.Mvc;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly IResourceService _resourceService;
    private readonly IUserService _userService;

    public BookingsController(
        IBookingService bookingService,
        IResourceService resourceService,
        IUserService userService)
    {
        _bookingService = bookingService;
        _resourceService = resourceService;
        _userService = userService;
    }

    // GET: api/bookings

    [HttpGet]
    public async Task<ActionResult<PagedResult<BookingResponseDto>>> GetAll(
        [FromQuery] BookingQueryParameters parameters,
        CancellationToken cancellationToken)
    {
        if (parameters.DateFrom.HasValue &&
            parameters.DateTo.HasValue &&
            parameters.DateFrom > parameters.DateTo)
        {
            return Problem(
                title: "Invalid date range",
                detail: "DateFrom cannot be later than DateTo.",
                statusCode: 400);
        }

        var allowedSortFields = new[] { "startTime", "endTime", "status" };

        if (!allowedSortFields.Contains(parameters.SortBy, StringComparer.OrdinalIgnoreCase) ||
            (parameters.Order.ToLowerInvariant() != "asc" &&
             parameters.Order.ToLowerInvariant() != "desc"))
        {
            return Problem(
                title: "Invalid sorting parameters",
                detail: "SortBy must be startTime, endTime or status. Order must be asc or desc.",
                statusCode: 400);
        }

        var page = await _bookingService.GetPagedAsync(
            parameters,
            cancellationToken);

        var result = new PagedResult<BookingResponseDto>(
            page.Items.Select(MapToDto).ToList(),
            page.TotalCount,
            page.Page,
            page.PageSize);

        return Ok(result);
    }


    // GET: api/bookings/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<BookingResponseDto>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var booking = await _bookingService.GetByIdAsync(
            id, cancellationToken);

        if (booking is null)
            return NotFound();

        return Ok(MapToDto(booking));
    }

    // POST: api/bookings
    [HttpPost]
    public async Task<ActionResult<BookingResponseDto>> Create(
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (request.EndTime <= request.StartTime)
            return Problem(
            title: "Invalid booking period",
            detail: "EndTime must be later than StartTime.",
            statusCode: 400);

        var resource = await _resourceService.GetByIdAsync(
            request.ResourceId, cancellationToken);

        if (resource is null)
            return Problem(
            title: "Resource not found",
            detail: "The specified resource does not exist.",
            statusCode: 400);

        var user = await _userService.GetByIdAsync(
            request.UserId, cancellationToken);

        if (user is null)
            return Problem(
            title: "User not found",
            detail: "The specified user does not exist.",
            statusCode: 400);

        var booking = new Booking
        {
            ResourceId = request.ResourceId,
            UserId = request.UserId,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Status = "Pending",
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _bookingService.CreateAsync(booking, cancellationToken);

        var created = await _bookingService.GetByIdAsync(
            booking.Id, cancellationToken);

        if (created is null)
            return StatusCode(500);

        return CreatedAtAction(
            nameof(GetById),
            new { id = created.Id },
            MapToDto(created));
    }

    // PUT: api/bookings/1
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        UpdateBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (request.EndTime <= request.StartTime)
            return BadRequest("EndTime must be later than StartTime.");

        var booking = await _bookingService.GetByIdAsync(
            id, cancellationToken);

        if (booking is null)
            return NotFound();

        var resource = await _resourceService.GetByIdAsync(
            request.ResourceId, cancellationToken);

        if (resource is null)
            return BadRequest("Resource does not exist.");

        var user = await _userService.GetByIdAsync(
            request.UserId, cancellationToken);

        if (user is null)
            return BadRequest("User does not exist.");

        if (request.Status is not ("Pending" or "Confirmed" or "Cancelled"))
            return Problem(
            title: "Invalid booking status",
            detail: "Status must be Pending, Confirmed or Cancelled.",
            statusCode: 400);

        booking.ResourceId = request.ResourceId;
        booking.UserId = request.UserId;
        booking.StartTime = request.StartTime;
        booking.EndTime = request.EndTime;
        booking.Status = request.Status;

        await _bookingService.UpdateAsync(booking, cancellationToken);

        return NoContent();
    }

    // DELETE: api/bookings/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        var deleted = await _bookingService.DeleteAsync(
            id, cancellationToken);

        if (!deleted)
            return NotFound();

        return NoContent();
    }

    private static BookingResponseDto MapToDto(Booking booking)
    {
        return new BookingResponseDto(
            booking.Id,
            booking.ResourceId,
            booking.Resource.Name,
            booking.UserId,
            booking.User.Username,
            booking.StartTime,
            booking.EndTime,
            booking.Status,
            booking.CreatedAt);
    }
}
