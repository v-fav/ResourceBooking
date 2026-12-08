using System.Threading.Channels;

namespace ResourceBooking.Api.Background;

public sealed record BookingConfirmationJob(Guid Id, int BookingId);

public sealed class BookingJobQueue
{
    private readonly Channel<BookingConfirmationJob> _channel = Channel.CreateBounded<BookingConfirmationJob>(
        new BoundedChannelOptions(100) { SingleReader = true, SingleWriter = false, FullMode = BoundedChannelFullMode.Wait });

    public bool TryEnqueue(BookingConfirmationJob job) => _channel.Writer.TryWrite(job);
    public IAsyncEnumerable<BookingConfirmationJob> ReadAllAsync(CancellationToken token) => _channel.Reader.ReadAllAsync(token);
}
