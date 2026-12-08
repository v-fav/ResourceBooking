using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Domain.Entities;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Application.Services;

public class BookingService : IBookingService
{
    private readonly IBookingRepository _repository;

    public BookingService(IBookingRepository repository)
    {
        _repository = repository;
    }

    public Task<Booking?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetByIdAsync(id, cancellationToken);
    }

    public Task<IReadOnlyList<Booking>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return _repository.GetAllAsync(cancellationToken);
    }
    public Task<PagedResult<BookingResponseDto>> GetPagedAsync(
    BookingQueryParameters parameters,
    CancellationToken cancellationToken = default)
    {
        return _repository.GetPagedAsync(parameters, cancellationToken);
    }

    public Task CreateAsync(
        Booking booking,
        CancellationToken cancellationToken = default)
    {
        return _repository.AddAsync(booking, cancellationToken);
    }

    public Task UpdateAsync(
        Booking booking,
        CancellationToken cancellationToken = default)
    {
        return _repository.UpdateAsync(booking, cancellationToken);
    }

    public Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _repository.DeleteAsync(id, cancellationToken);
    }
}
