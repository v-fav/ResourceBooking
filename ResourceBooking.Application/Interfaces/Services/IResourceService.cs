using ResourceBooking.Domain.Entities;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Application.Interfaces.Services;

public interface IResourceService
{
    Task<Resource?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Resource>> GetAllAsync(CancellationToken cancellationToken = default);

    Task CreateAsync(Resource resource, CancellationToken cancellationToken = default);

    Task UpdateAsync(Resource resource, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);

    Task<PagedResult<ResourceResponseDto>> GetPagedAsync(ResourceQueryParameters parameters, CancellationToken cancellationToken = default);
}
