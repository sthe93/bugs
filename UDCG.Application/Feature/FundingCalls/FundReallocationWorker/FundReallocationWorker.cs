
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace UDCG.Application.Feature.FundingCalls.FundReallocationWorker
{
    public class FundReallocationWorker : BackgroundService
    {
        private readonly ILogger<FundReallocationWorker> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly FundReallocationSettings _settings;
        private readonly TimeSpan _checkInterval;

        public FundReallocationWorker(
            ILogger<FundReallocationWorker> logger,
            IServiceScopeFactory scopeFactory,
            IOptions<FundReallocationSettings> settings)
        {
            _logger = logger;
            _scopeFactory = scopeFactory;
            _settings = settings.Value;
            _checkInterval = TimeSpan.FromHours(_settings.CheckIntervalHours);
        }
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Fund Reallocation Windows Service started.");
            _logger.LogInformation($"Check interval: {_checkInterval.TotalHours} hours");
            _logger.LogInformation($"Days to accept: {_settings.DaysToAccept} days");

            if (_settings.RunImmediately)
            {
                _logger.LogInformation("Running initial reallocation check...");
                await PerformReallocationCheck();
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    _logger.LogInformation($"Next check in {_checkInterval.TotalHours} hours (at {DateTime.Now.Add(_checkInterval):HH:mm:ss})");

                    await Task.Delay(_checkInterval, stoppingToken);

                    await PerformReallocationCheck();
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in worker loop");

                    try
                    {
                        await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }

            _logger.LogInformation("Fund Reallocation Windows Service stopped.");
        }

        private async Task PerformReallocationCheck()
        {
            _logger.LogInformation("========== STARTING REALLOCATION CHECK ==========");
            _logger.LogInformation($"Current time: {DateTime.Now}");

            try
            {
                using var scope = _scopeFactory.CreateScope();

                var reallocationService = scope.ServiceProvider
                    .GetRequiredService<IFundReallocationService>();

                var totalAwards = await reallocationService.GetAwardLettersCountAsync();
                _logger.LogInformation($"Total award letters: {totalAwards}");

                if (totalAwards == 0)
                {
                    _logger.LogWarning("No award letters found.");
                    return;
                }

                var eligibleCount = await reallocationService.GetEligibleAwardsCountAsync();
                _logger.LogInformation($"Eligible awards: {eligibleCount}");

                if (eligibleCount == 0)
                {
                    _logger.LogInformation("No eligible awards. Debugging...");
                    await reallocationService.DebugAwardLettersAsync();
                    return;
                }

                var reallocatedCount = await reallocationService.ReallocateUnacceptedFundsAsync();

                if (reallocatedCount > 0)
                {
                    _logger.LogInformation($"✓ Reallocated {reallocatedCount} awards.");

                    var results = await reallocationService.GetLastReallocationResultsAsync();

                    foreach (var result in results)
                    {
                        _logger.LogInformation(
                            $"• {result.FundingCallName}: {result.ReallocatedAmount:N2} from {result.ProjectName}");
                    }
                }
                else
                {
                    _logger.LogInformation("No awards reallocated.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during reallocation check");
            }

            _logger.LogInformation("========== REALLOCATION CHECK COMPLETED ==========");
        }

        public override async Task StopAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Fund Reallocation Service is stopping...");
            await base.StopAsync(stoppingToken);
        }
    }
}
