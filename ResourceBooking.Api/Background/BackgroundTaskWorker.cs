namespace ResourceBooking.Api.Background;

public sealed class BackgroundTaskWorker(BookingJobQueue queue, JobStatusStore states,
    IBookingConfirmationSender sender, ILogger<BackgroundTaskWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in queue.ReadAllAsync(stoppingToken))
            {
                states.Set(job.Id, "processing");
                try
                {
                    await sender.SendAsync(job.BookingId, stoppingToken);
                    states.Set(job.Id, "done");
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    states.Set(job.Id, "failed");
                    break;
                }
                catch (Exception ex)
                {
                    states.Set(job.Id, "failed");
                    logger.LogError(ex, "Confirmation job {JobId} failed.", job.Id);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
