namespace BatchPrint.Web.Worker;

/// <summary>
/// The worker loop. Runs a pass when woken; keeps running one every StatusCheckIntervalMs while the
/// run is Running or jobs are outstanding; otherwise sleeps until woken (no DB, no HTTP).
/// </summary>
public sealed class PrintRunBackgroundService(
    ActiveRunState state,
    PrintWorkerWakeUp wakeUp,
    IServiceScopeFactory scopes,
    ILogger<PrintRunBackgroundService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var run = state.Current;
            var busy = false;

            if (run is not null)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    busy = await scope.ServiceProvider.GetRequiredService<PrintRunProcessor>().RunPassAsync(run, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    log.LogError(ex, "Worker pass failed for run {RunId}; trying again next interval.", run.RunId);
                    busy = true;
                }
            }

            try
            {
                if (busy)
                    await wakeUp.WaitAsync(TimeSpan.FromMilliseconds(run!.Settings.StatusCheckIntervalMs), stoppingToken);
                else
                    await wakeUp.WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
