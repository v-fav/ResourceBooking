using System.Collections.Concurrent;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Api.Background;

public sealed class JobStatusStore
{
    private sealed record Entry(JobStatusDto State, int OwnerId, int CreatorId);
    private readonly ConcurrentDictionary<Guid, Entry> _jobs = new();

    public JobStatusDto? Get(Guid id) => _jobs.TryGetValue(id, out var entry) ? entry.State : null;
    public bool BelongsTo(Guid id, int userId) => _jobs.TryGetValue(id, out var entry) &&
        (entry.OwnerId == userId || entry.CreatorId == userId);
    public void Create(Guid id, int ownerId, int creatorId) =>
        _jobs.TryAdd(id, new Entry(new JobStatusDto(id, "pending"), ownerId, creatorId));
    public void Set(Guid id, string status) => _jobs.AddOrUpdate(id,
        _ => new Entry(new JobStatusDto(id, status), 0, 0),
        (_, entry) => entry with { State = new JobStatusDto(id, status) });
}
