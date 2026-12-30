using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Advisor.Collector;

public sealed class InertCollectorWorker(ILogger<InertCollectorWorker> logger) : BackgroundService
{
    public const string StatusMessage =
        "Advisor.Collector has no registered targets; no network connections will be attempted.";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("{Message}", StatusMessage);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
