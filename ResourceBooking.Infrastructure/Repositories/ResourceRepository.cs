
using Microsoft.EntityFrameworkCore;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Domain.Entities;
using ResourceBooking.Infrastructure.Persistence;

namespace ResourceBooking.Infrastructure.Repositories;

public class ResourceRepository : IResourceRepository
{
    private readonly AppDbContext _context;

    public ResourceRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Resource?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Resources
            .AsNoTracking()
            .Include(r => r.Owner)
            .Include(r => r.Bookings)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Resource>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Resources
            .AsNoTracking()
            .Include(r => r.Owner)
            .Include(r => r.Bookings)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<ResourceResponseDto>> GetPagedAsync(
        ResourceQueryParameters parameters,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Resource> query = _context.Resources.AsNoTracking();

        // Фільтр по назві
        if (!string.IsNullOrWhiteSpace(parameters.Search))
        {
            var search = parameters.Search.Trim();
            query = query.Where(r => r.Name.Contains(search));
        }

        // Фільтр по типу ресурса
        if (!string.IsNullOrWhiteSpace(parameters.Type))
        {
            var type = parameters.Type.Trim();
            query = query.Where(r => r.Type == type);
        }

        // Минимальна вартість
        if (parameters.MinRate.HasValue)
        {
            query = query.Where(r => r.HourlyRate >= parameters.MinRate.Value);
        }

        // Максимальна вартість
        if (parameters.MaxRate.HasValue)
        {
            query = query.Where(r => r.HourlyRate <= parameters.MaxRate.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // Сортування
        query = (parameters.SortBy.ToLowerInvariant(),
                 parameters.Order.ToLowerInvariant()) switch
        {
            ("name", "desc") => query
                .OrderByDescending(r => r.Name).ThenBy(r => r.Id),

            ("rate", "asc") => query
                .OrderBy(r => r.HourlyRate).ThenBy(r => r.Id),

            ("rate", "desc") => query
                .OrderByDescending(r => r.HourlyRate).ThenBy(r => r.Id),

            ("type", "asc") => query
                .OrderBy(r => r.Type).ThenBy(r => r.Id),

            ("type", "desc") => query
                .OrderByDescending(r => r.Type).ThenBy(r => r.Id),

            _ => query.OrderBy(r => r.Name).ThenBy(r => r.Id)
        };

        var items = await query
            .Skip((parameters.Page - 1) * parameters.PageSize)
            .Take(parameters.PageSize)
            .Select(r => new ResourceResponseDto(r.Id, r.Name, r.Type, r.Description,
                r.PhotoFileName == null ? r.PhotoUrl : "/api/resources/" + r.Id + "/photo",
                r.HourlyRate, r.OwnerId, r.Owner.Username, r.Bookings.Count))
            .ToListAsync(cancellationToken);

        return new PagedResult<ResourceResponseDto>(
            items,
            totalCount,
            parameters.Page,
            parameters.PageSize);
    }

    public async Task AddAsync(
        Resource resource,
        CancellationToken cancellationToken = default)
    {
        await _context.Resources.AddAsync(resource, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }


    public async Task UpdateAsync(
        Resource resource,
        CancellationToken cancellationToken = default)
    {
        var existing = await _context.Resources.FindAsync(
            [resource.Id],
            cancellationToken);

        if (existing is null)
            return;

        existing.Name = resource.Name;
        existing.Type = resource.Type;
        existing.Description = resource.Description;
        existing.PhotoUrl = resource.PhotoUrl;
        existing.HourlyRate = resource.HourlyRate;
        existing.OwnerId = resource.OwnerId;

        await _context.SaveChangesAsync(cancellationToken);
    }


    public async Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var resource = await _context.Resources.FindAsync(
            [id],
            cancellationToken);

        if (resource is null)
            return false;

        _context.Resources.Remove(resource);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
