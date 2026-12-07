using Moq;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Application.Services;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Tests.Unit;

public sealed class BookingServiceTests
{
    [Fact]
    public async Task Create_DelegatesToRepository()
    {
        var repository = new Mock<IBookingRepository>();
        var booking = new Booking { ResourceId = 1, UserId = 1 };
        repository.Setup(r => r.AddAsync(booking, CancellationToken.None)).Returns(Task.CompletedTask);
        var service = new BookingService(repository.Object);
        await service.CreateAsync(booking);
        repository.Verify(r => r.AddAsync(booking, CancellationToken.None), Times.Once);
    }
}
