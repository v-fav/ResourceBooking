using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Application.Interfaces.Services;

public interface IResourceService
{
    Task<Resource?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Resource>> GetAllAsync(CancellationToken cancellationToken = default);

    Task CreateAsync(Resource resource, CancellationToken cancellationToken = default);

    Task UpdateAsync(Resource resource, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
