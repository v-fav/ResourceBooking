using Microsoft.AspNetCore.Authorization;
using ResourceBooking.Api.Auth;
using ResourceBooking.Api.Background;

using Microsoft.AspNetCore.Mvc;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly IResourceService _resourceService;
    private readonly IUserService _userService;
    private readonly BookingJobQueue _jobs;
    private readonly JobStatusStore _jobStates;

    public BookingsController(
        IBookingService bookingService,
        IResourceService resourceService,
        IUserService userService, BookingJobQueue jobs, JobStatusStore jobStates)
    {
        _bookingService = bookingService;
        _resourceService = resourceService;
        _userService = userService;
        _jobs = jobs;
        _jobStates = jobStates;
    }

    /// <summary>Get a filtered, sorted and paginated list of bookings.</summary>
    /// <param name="parameters">Query filters, sorting and pagination.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200">Page of results.</response>
    /// <response code="400">Invalid query parameters.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<BookingResponseDto>), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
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

        if (string.IsNullOrWhiteSpace(parameters.SortBy) || string.IsNullOrWhiteSpace(parameters.Order) ||
            !allowedSortFields.Contains(parameters.SortBy, StringComparer.OrdinalIgnoreCase) ||
            (parameters.Order.ToLowerInvariant() != "asc" &&
             parameters.Order.ToLowerInvariant() != "desc"))
        {
            return Problem(
                title: "Invalid sorting parameters",
                detail: "SortBy must be startTime, endTime or status. Order must be asc or desc.",
                statusCode: 400);
        }

        parameters.ManagedOwnerId = null;
        if (User.IsInRole(AccessRules.Client))
        {
            if (parameters.UserId.HasValue && parameters.UserId != User.UserId()) return Forbid();
            parameters.UserId = User.UserId();
        }
        else if (User.IsInRole(AccessRules.Manager))
            parameters.ManagedOwnerId = User.UserId();

        var page = await _bookingService.GetPagedAsync(
            parameters,
            cancellationToken);

        return Ok(page);
    }


    /// <summary>Get a booking by identifier.</summary>
    /// <param name="id">Entity identifier.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200">Entity found.</response>
    /// <response code="404">Entity not found.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(BookingResponseDto), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public async Task<ActionResult<BookingResponseDto>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var booking = await _bookingService.GetByIdAsync(
            id, cancellationToken);

        if (booking is null)
            return NotFound();

        if (!User.CanRead(booking)) return Forbid();
        return Ok(MapToDto(booking));
    }

    /// <summary>Create a booking and queue a simulated confirmation without waiting.</summary>
    /// <param name="request">Creation data.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="201">Entity created.</response>
    /// <response code="400">Invalid input or missing referenced entity.</response>
    /// <response code="409">Duplicate booking.</response>
    /// <response code="422">Time slot unavailable.</response>
    /// <response code="500">Unexpected server error.</response>
    [Authorize(Roles = AccessRules.Client + "," + AccessRules.Admin)]
    [HttpPost]
    [ProducesResponseType(typeof(CreateBookingResponse), 201)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    [ProducesResponseType(typeof(ProblemDetails), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 422)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<ActionResult<CreateBookingResponse>> Create(
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (request.StartTime == default || request.EndTime <= request.StartTime)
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

        if (!User.IsAdmin() && request.UserId != User.UserId()) return Forbid();

        var user = await _userService.GetByIdAsync(
            request.UserId, cancellationToken);

        if (user is null)
            return Problem(
            title: "User not found",
            detail: "The specified user does not exist.",
            statusCode: 400);

        var conflict = CheckAvailability(resource, request.UserId, request.StartTime, request.EndTime);
        if (conflict is not null) return conflict;

        var booking = new Booking
        {
            ResourceId = request.ResourceId,
            UserId = User.IsAdmin() ? request.UserId : User.UserId(),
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

        var jobId = Guid.NewGuid();
        _jobStates.Create(jobId, created.UserId, User.UserId());
        // A full queue must not block HTTP or undo an already saved booking.
        if (!_jobs.TryEnqueue(new BookingConfirmationJob(jobId, created.Id)))
            _jobStates.Set(jobId, "failed");

        return CreatedAtAction(
            nameof(GetById),
            new { id = created.Id },
            new CreateBookingResponse(MapToDto(created), jobId));
    }

    /// <summary>Update a booking.</summary>
    /// <param name="id">Entity identifier.</param>
    /// <param name="request">Updated entity data.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="204">Entity updated.</response>
    /// <response code="400">Invalid data.</response>
    /// <response code="404">Entity not found.</response>
    /// <response code="409">Duplicate booking.</response>
    /// <response code="422">Time slot unavailable.</response>
    [HttpPut("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    [ProducesResponseType(typeof(ProblemDetails), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 422)]
    public async Task<IActionResult> Update(
        int id,
        UpdateBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (request.StartTime == default || request.EndTime <= request.StartTime)
            return Problem(title: "Invalid booking period", detail: "EndTime must be later than StartTime.", statusCode: 400);

        var booking = await _bookingService.GetByIdAsync(
            id, cancellationToken);

        if (booking is null)
            return NotFound();

        if (!User.CanRead(booking)) return Forbid();
        if (!User.IsAdmin())
        {
            if (request.UserId != booking.UserId || request.ResourceId != booking.ResourceId) return Forbid();
            if (User.IsInRole(AccessRules.Manager) &&
                (request.StartTime != booking.StartTime || request.EndTime != booking.EndTime)) return Forbid();
            if (User.IsInRole(AccessRules.Client) &&
                (request.Status != "Cancelled" || request.StartTime != booking.StartTime || request.EndTime != booking.EndTime)) return Forbid();
        }

        var resource = await _resourceService.GetByIdAsync(
            request.ResourceId, cancellationToken);

        if (resource is null)
            return Problem(title: "Resource not found", detail: "Resource does not exist.", statusCode: 400);

        var user = await _userService.GetByIdAsync(
            request.UserId, cancellationToken);

        if (user is null)
            return Problem(title: "User not found", detail: "User does not exist.", statusCode: 400);

        if (request.Status is not ("Pending" or "Confirmed" or "Cancelled"))
            return Problem(
            title: "Invalid booking status",
            detail: "Status must be Pending, Confirmed or Cancelled.",
            statusCode: 400);

        if (request.Status != "Cancelled")
        {
            var conflict = CheckAvailability(resource, request.UserId, request.StartTime, request.EndTime, id);
            if (conflict is not null) return conflict;
        }

        booking.ResourceId = request.ResourceId;
        booking.UserId = request.UserId;
        booking.StartTime = request.StartTime;
        booking.EndTime = request.EndTime;
        booking.Status = request.Status;

        await _bookingService.UpdateAsync(booking, cancellationToken);

        return NoContent();
    }

    /// <summary>Delete a booking.</summary>
    /// <param name="id">Entity identifier.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="204">Entity deleted.</response>
    /// <response code="404">Entity not found.</response>
    [Authorize(Policy = AccessRules.ManageUsers)]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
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

    private ObjectResult? CheckAvailability(Resource resource, int userId, DateTimeOffset start, DateTimeOffset end, int? excludeId = null)
    {
        var overlaps = resource.Bookings.Where(b => b.Id != excludeId && b.Status != "Cancelled" && b.StartTime < end && b.EndTime > start);
        if (overlaps.Any(b => b.UserId == userId && b.StartTime == start && b.EndTime == end))
            return Problem(title: "Duplicate booking", statusCode: 409);
        if (overlaps.Any()) return Problem(title: "Resource is already booked for this period", statusCode: 422);
        return null;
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
