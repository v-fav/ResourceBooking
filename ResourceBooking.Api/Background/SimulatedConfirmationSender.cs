using Microsoft.Extensions.Options;

namespace ResourceBooking.Api.Background;

public sealed class ConfirmationOptions
{
    public int DelayMilliseconds { get; set; } = 2000;
    public bool SimulateFailure { get; set; }
}

public interface IBookingConfirmationSender
{
    Task SendAsync(int bookingId, CancellationToken token);
}

public sealed class SimulatedConfirmationSender(IOptions<ConfirmationOptions> options,
    ILogger<SimulatedConfirmationSender> logger) : IBookingConfirmationSender
{
    public async Task SendAsync(int bookingId, CancellationToken token)
    {
        await Task.Delay(options.Value.DelayMilliseconds, token);
        if (options.Value.SimulateFailure) throw new InvalidOperationException("Simulated confirmation failure.");
        logger.LogInformation("Simulated confirmation sent for booking {BookingId}.", bookingId);
    }
}
