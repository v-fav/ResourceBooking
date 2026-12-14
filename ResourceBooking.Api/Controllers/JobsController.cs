using Microsoft.AspNetCore.Authorization;
using ResourceBooking.Api.Auth;
using Microsoft.AspNetCore.Mvc;
using ResourceBooking.Api.Background;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Api.Controllers;

[Authorize]
[ApiController]
[Route("jobs")]
public sealed class JobsController(JobStatusStore states) : ControllerBase
{
    /// <summary>Check a background job: pending, processing, done or failed.</summary>
    /// <response code="200">Current job state.</response>
    /// <response code="404">Unknown job or application restarted.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(JobStatusDto), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public ActionResult<JobStatusDto> Get(Guid id)
    {
        var result = states.Get(id);
        if (result is null) return Problem(title: "Job not found", statusCode: 404);
        if (!User.IsAdmin() && !states.BelongsTo(id, User.UserId())) return Forbid();
        return Ok(result);
    }
}
