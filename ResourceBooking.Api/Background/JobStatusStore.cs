using System.Collections.Concurrent;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Api.Background;

public sealed class JobStatusStore
{
    private readonly ConcurrentDictionary<Guid, JobStatusDto> _jobs = new();

    public JobStatusDto? Get(Guid id) => _jobs.TryGetValue(id, out var state) ? state : null;
    public void Set(Guid id, string status) => _jobs[id] = new JobStatusDto(id, status);
}
