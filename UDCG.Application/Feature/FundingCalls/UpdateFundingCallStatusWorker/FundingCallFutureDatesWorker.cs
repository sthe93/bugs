using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace UDCG.Application.Feature.FundingCalls.UpdateFundingCallStatusWorker
{
    public class FundingCallFutureDatesWorker : BackgroundService
    {
        private readonly ILogger<FundingCallFutureDatesWorker> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly FundingCallFutureDatesSettings _settings;
        private readonly TimeSpan _checkInterval;

        public FundingCallFutureDatesWorker(
            ILogger<FundingCallFutureDatesWorker> logger,
            IServiceScopeFactory scopeFactory,
            IOptions<FundingCallFutureDatesSettings> settings)
        {
            _logger = logger;
            _scopeFactory = scopeFactory;
            _settings = settings.Value;
            _checkInterval = TimeSpan.FromHours(_settings.CheckIntervalHours);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Funding Call Update Worker started.");
            _logger.LogInformation($"Check interval: {_checkInterval.TotalHours} hours");

            if (_settings.RunImmediately)
            {
                _logger.LogInformation("Running initial update...");
                await PerformFundingCallUpdate();
            }
            else
            {
                _logger.LogInformation("Waiting for first scheduled update...");
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    _logger.LogInformation(
                        $"Next check scheduled in {_checkInterval.TotalHours} hours (at {DateTime.Now.Add(_checkInterval):HH:mm:ss})");

                    await Task.Delay(_checkInterval, stoppingToken);

                    await PerformFundingCallUpdate();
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

            _logger.LogInformation("Funding Call Update Worker stopped.");
        }

        private async Task PerformFundingCallUpdate()
        {
            _logger.LogInformation("========== STARTING FUNDING CALL UPDATE ==========");

            try
            {
                using var scope = _scopeFactory.CreateScope();

                var fundingCallService = scope.ServiceProvider
                    .GetRequiredService<IFundingCallFutureDatesService>();


                _logger.LogInformation("Updating Funding Calls...");

                await fundingCallService.UpdateFundingCallStatusesAsync(); // ✅ FIXED (missing await)

                _logger.LogInformation("Funding Call update completed successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during Funding Call update");
            }

            _logger.LogInformation("========== FUNDING CALL UPDATE COMPLETED ==========");
        }
    }
}
