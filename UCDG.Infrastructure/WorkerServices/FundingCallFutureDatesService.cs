using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UCDG.Persistence;
using UDCG.Application.Feature.FundingCalls.BudgetCalculationWorker;
using UDCG.Application.Feature.FundingCalls.UpdateFundingCallStatusWorker;

namespace UCDG.Infrastructure.WorkerServices
{
    public class FundingCallFutureDatesService : IFundingCallFutureDatesService
    {
        private readonly ILogger<FundingCallFutureDatesService> _logger;
        private readonly UCDGDbContext _context;

        public FundingCallFutureDatesService(
            ILogger<FundingCallFutureDatesService> logger,
            UCDGDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        public async Task UpdateFundingCallStatusesAsync(CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow.Date;
            var newStatus = 2; 
            var currentStatus = 1;
            var changeReason = "Automatically opened based on opening date.";
            var changedBy = "FundingCallFutureDatesWorker";


            var fundingCalls = await _context.FundingCalls
                .Where(fc =>
                    fc.FundingCallStatusId == currentStatus &&
                    fc.OpeningDate.Date <= now)
                .ToListAsync(cancellationToken);

            var logs = new List<FundingCallStatusLog>();

            foreach (var fc in fundingCalls)
            {
                logs.Add(new FundingCallStatusLog
                {
                    FundingCallId = fc.Id,
                    OldFundingCallStatusId = fc.FundingCallStatusId,
                    NewFundingCallStatusId = newStatus,
                    ChangeReason = changeReason,
                    ChangedBy = changedBy,
                    ChangedDate = DateTime.UtcNow
                });

                fc.FundingCallStatusId = newStatus;
                fc.ModifiedDate = DateTime.UtcNow;
            }

            if (logs.Count > 0) {
                _context.FundingCallStatusLog.AddRange(logs);
                var rowsAffected = await _context.SaveChangesAsync(cancellationToken);
                _logger.LogInformation(
                       "Successfully updated {RowsAffected} Funding Calls and logged status changes",
                       rowsAffected);
            }
        }
    }
}
