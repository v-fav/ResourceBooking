using ResourceBooking.Domain.Entities;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Application.Interfaces.Repositories;

public interface IResourceRepository
{
    Task<Resource?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Resource>> GetAllAsync(CancellationToken cancellationToken = default);

    Task AddAsync(Resource resource, CancellationToken cancellationToken = default);

    Task UpdateAsync(Resource resource, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);

    Task<PagedResult<ResourceResponseDto>> GetPagedAsync(ResourceQueryParameters parameters, CancellationToken cancellationToken = default);
}
