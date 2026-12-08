using ResourceBooking.Domain.Entities;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Application.Interfaces.Repositories;

public interface IBookingRepository
{
    Task<Booking?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Booking>> GetAllAsync(CancellationToken cancellationToken = default);

    Task AddAsync(Booking booking, CancellationToken cancellationToken = default);

    Task UpdateAsync(Booking booking, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);

    Task<PagedResult<BookingResponseDto>> GetPagedAsync(BookingQueryParameters parameters, CancellationToken cancellationToken = default);
}
