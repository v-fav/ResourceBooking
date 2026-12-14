
using Microsoft.EntityFrameworkCore;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Domain.Entities;
using ResourceBooking.Infrastructure.Persistence;

namespace ResourceBooking.Infrastructure.Repositories;

public class BookingRepository : IBookingRepository
{
    private readonly AppDbContext _context;

    public BookingRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Booking?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Bookings
            .AsNoTracking()
            .Include(b => b.Resource)
            .Include(b => b.User)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Bookings
            .AsNoTracking()
            .Include(b => b.Resource)
            .Include(b => b.User)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<BookingResponseDto>> GetPagedAsync(
        BookingQueryParameters parameters,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Booking> query = _context.Bookings.AsNoTracking();

        if (parameters.ManagedOwnerId.HasValue)
            query = query.Where(b => b.Resource.OwnerId == parameters.ManagedOwnerId.Value);

        // Фільтр по ресурсу
        if (parameters.ResourceId.HasValue)
        {
            query = query.Where(b => b.ResourceId == parameters.ResourceId.Value);
        }

        // Фільтр по користувачу
        if (parameters.UserId.HasValue)
        {
            query = query.Where(b => b.UserId == parameters.UserId.Value);
        }

        // Фільтр по статусу
        if (!string.IsNullOrWhiteSpace(parameters.Status))
        {
            var status = parameters.Status.Trim();
            query = query.Where(b => b.Status == status);
        }

        // Фільтр по початковій даті
        if (parameters.DateFrom.HasValue)
        {
            query = query.Where(b => b.StartTime >= parameters.DateFrom.Value);
        }

        // Фільтр по кінцевій даті
        if (parameters.DateTo.HasValue)
        {
            query = query.Where(b => b.StartTime <= parameters.DateTo.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // Сортування
        query = (parameters.SortBy.ToLowerInvariant(),
                 parameters.Order.ToLowerInvariant()) switch
        {
            ("starttime", "desc") => query
                .OrderByDescending(b => b.StartTime).ThenBy(b => b.Id),

            ("endtime", "asc") => query
                .OrderBy(b => b.EndTime).ThenBy(b => b.Id),

            ("endtime", "desc") => query
                .OrderByDescending(b => b.EndTime).ThenBy(b => b.Id),

            ("status", "asc") => query
                .OrderBy(b => b.Status).ThenBy(b => b.Id),

            ("status", "desc") => query
                .OrderByDescending(b => b.Status).ThenBy(b => b.Id),

            _ => query.OrderBy(b => b.StartTime).ThenBy(b => b.Id)
        };

        var items = await query
            .Skip((parameters.Page - 1) * parameters.PageSize)
            .Take(parameters.PageSize)
            .Select(b => new BookingResponseDto(b.Id, b.ResourceId, b.Resource.Name, b.UserId,
                b.User.Username, b.StartTime, b.EndTime, b.Status, b.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<BookingResponseDto>(
            items,
            totalCount,
            parameters.Page,
            parameters.PageSize);
    }


    public async Task AddAsync(
        Booking booking,
        CancellationToken cancellationToken = default)
    {
        await _context.Bookings.AddAsync(booking, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }


    public async Task UpdateAsync(
        Booking booking,
        CancellationToken cancellationToken = default)
    {
        var existing = await _context.Bookings.FindAsync(
            [booking.Id],
            cancellationToken);

        if (existing is null)
            return;

        existing.ResourceId = booking.ResourceId;
        existing.UserId = booking.UserId;
        existing.StartTime = booking.StartTime;
        existing.EndTime = booking.EndTime;
        existing.Status = booking.Status;

        await _context.SaveChangesAsync(cancellationToken);
    }


    public async Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var booking = await _context.Bookings.FindAsync(
            [id],
            cancellationToken);

        if (booking is null)
            return false;

        _context.Bookings.Remove(booking);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
