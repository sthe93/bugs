using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Linq;
using System.Threading.Tasks;
using UCDG.Infrastructure.Helpers;
using UCDG.Persistence;

namespace UDCG.Application.Feature.FundingCalls.BudgetCalculationWorker
{
    public class BudgetCalculationService : IBudgetCalculationService
    {
        private readonly ILogger<BudgetCalculationService> _logger;
        private readonly UCDGDbContext _context;

        public BudgetCalculationService(
            IConfiguration configuration,
            ILogger<BudgetCalculationService> logger,
            UCDGDbContext context)
        {
            _logger = logger;
            _context = context;
        }
        public async Task CalculateBudgetAsync()
        {
            // Step 1: Get funding calls
            var fundingCalls = await _context.FundingCalls.Include(fc => fc.FundingCallStatus)
                .Where(fc => fc.FundingCallStatus.FundingCallStatusId == 2)
                .Select(fc => new
                {
                    fc.Id,
                    fc.FundingBudget,
                    fc.FundingBudgetAvailable
                })
                .ToListAsync();

            foreach (var call in fundingCalls)
            {
                var totalTransactionAmount = await _context.FundingBudgetLedger
                    .Where(x => x.FundingCallId == call.Id)
                    .SumAsync(x => (decimal?)x.TransactionAmount) ?? 0;

                decimal fundingBudget = ServiceHelpers.SafeToDecimal(call.FundingBudget);

                decimal fundingBudgetAvailable = fundingBudget + totalTransactionAmount;

                _logger.LogInformation("Funding Call ID: {FundingCallId}, Total Transaction Amount: {TotalTransactionAmount}, Funding Budget: {FundingBudget}, Funding Budget Available: {FundingBudgetAvailable}",
                    call.Id, totalTransactionAmount, fundingBudget, fundingBudgetAvailable);

                await _context.FundingCalls
                    .Where(x => x.Id == call.Id)
                    .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.FundingBudgetAvailable, fundingBudgetAvailable));
            }

        }
    }
}
