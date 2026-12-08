using Microsoft.Extensions.Logging.Abstractions;
using ResourceBooking.Api.Background;

namespace ResourceBooking.Tests.Unit;

public sealed class BackgroundJobTests
{
    [Fact]
    public void Queue_HasCapacity100_AndDoesNotBlockWhenFull()
    {
        var queue = new BookingJobQueue();
        for (int n = 0; n < 100; n++) Assert.True(queue.TryEnqueue(new(Guid.NewGuid(), n)));
        Assert.False(queue.TryEnqueue(new(Guid.NewGuid(), 101)));
    }

    [Fact]
    public async Task Worker_ContinuesAfterOneFailedJob()
    {
        var queue = new BookingJobQueue();
        var states = new JobStatusStore();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        states.Set(first, "pending");
        states.Set(second, "pending");
        Assert.True(queue.TryEnqueue(new(first, 1)));
        Assert.True(queue.TryEnqueue(new(second, 2)));
        using var worker = new BackgroundTaskWorker(queue, states, new FailFirstSender(), NullLogger<BackgroundTaskWorker>.Instance);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await worker.StartAsync(deadline.Token);
        try
        {
            while (states.Get(second)?.Status != "done")
                await Task.Delay(10, deadline.Token);
            Assert.Equal("failed", states.Get(first)?.Status);
            Assert.Equal("done", states.Get(second)?.Status);
            Assert.Null(states.Get(Guid.NewGuid()));
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }

    private sealed class FailFirstSender : IBookingConfirmationSender
    {
        public Task SendAsync(int bookingId, CancellationToken token) => bookingId == 1
            ? Task.FromException(new InvalidOperationException("Test failure")) : Task.CompletedTask;
    }
}
