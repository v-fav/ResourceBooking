using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Domain.Entities;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Application.Services;

public class ResourceService : IResourceService
{
    private readonly IResourceRepository _repository;

    public ResourceService(IResourceRepository repository)
    {
        _repository = repository;
    }

    public Task<Resource?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetByIdAsync(id, cancellationToken);
    }

    public Task<IReadOnlyList<Resource>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return _repository.GetAllAsync(cancellationToken);
    }
    public Task<PagedResult<ResourceResponseDto>> GetPagedAsync(
    ResourceQueryParameters parameters,
    CancellationToken cancellationToken = default)
    {
        return _repository.GetPagedAsync(parameters, cancellationToken);
    }

    public Task CreateAsync(
        Resource resource,
        CancellationToken cancellationToken = default)
    {
        return _repository.AddAsync(resource, cancellationToken);
    }

    public Task UpdateAsync(
        Resource resource,
        CancellationToken cancellationToken = default)
    {
        return _repository.UpdateAsync(resource, cancellationToken);
    }

    public Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _repository.DeleteAsync(id, cancellationToken);
    }
}
