using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Threading;
using System.Threading.Tasks;
using UDCG.Application.Feature.FundingCalls.BudgetCalculationWorker;

public class BudgetCalculationWorker : BackgroundService
{
    private readonly ILogger<BudgetCalculationWorker> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BudgetCalculationSettings _settings;
    private readonly TimeSpan _checkInterval;

    public BudgetCalculationWorker(
        ILogger<BudgetCalculationWorker> logger,
        IServiceScopeFactory scopeFactory,
        IOptions<BudgetCalculationSettings> settings)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _settings = settings.Value;
        _checkInterval = TimeSpan.FromMinutes(_settings.CheckIntervalMinutes);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Budget calculation worker started.");
        _logger.LogInformation($"Check interval: {_checkInterval.TotalMinutes} minutes");

        if (_settings.RunImmediately)
        {
            _logger.LogInformation("Running initial calculation...");
            await PerformBudgetCalculation();
        }
        else
        {
            _logger.LogInformation("Waiting for first scheduled calculation...");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogInformation(
                    $"Next check scheduled in {_checkInterval.TotalMinutes} minutes (at {DateTime.Now.Add(_checkInterval):HH:mm:ss})");

                await Task.Delay(_checkInterval, stoppingToken);

                await PerformBudgetCalculation();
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
        _logger.LogInformation("Budget calculation worker stopped.");

    }

    private async Task PerformBudgetCalculation()
    {
        _logger.LogInformation("========== STARTING BUDGET CALCULATION ==========");

        using var scope = _scopeFactory.CreateScope();

        var budgetCalculationService = scope.ServiceProvider
            .GetRequiredService<IBudgetCalculationService>();

        _logger.LogInformation("Calculating budget...");

        await budgetCalculationService.CalculateBudgetAsync();

        _logger.LogInformation("Budget calculation completed successfully.");


        _logger.LogInformation("========== BUDGET CALCULATION COMPLETED ==========");
    }
}