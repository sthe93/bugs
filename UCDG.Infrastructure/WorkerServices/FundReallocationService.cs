using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UCDG.Persistence;
using UDCG.Application.Feature.Emails.Interface;
using UDCG.Application.Feature.FundingCalls.FundReallocationWorker;
using UDCG.Application.Feature.Notifications.Interfaces;

namespace UCDG.Infrastructure.WorkerServices
{
    public class FundReallocationService : IFundReallocationService
    {
        private readonly ILogger<FundReallocationService> _logger;
        private readonly UCDGDbContext _context;
        private readonly FundReallocationSettings _settings;
        private readonly IEmailSentRepository _emailRepository;

        public FundReallocationService(
            ILogger<FundReallocationService> logger,
            UCDGDbContext context,
            IOptions<FundReallocationSettings> settings,
            IEmailSentRepository emailRepository)
        {
            _logger = logger;
            _context = context;
            _settings = settings.Value;
            _emailRepository = emailRepository;
        }

        public async Task<int> ReallocateUnacceptedFundsAsync(CancellationToken cancellationToken = default)
        {
            int reallocatedCount = 0;
            var cutoffDate = DateTime.Now.AddDays(-_settings.DaysToAccept);

            _logger.LogInformation($"Starting fund reallocation check. Cutoff date: {cutoffDate}");

            List<int> lstAppsToSendEmail = new List<int>();

            try
            {
                var awardsToProcess = await(
                    from al in _context.AwardLetters
                    join fc in _context.FundingCalls on al.FundingCallId equals fc.Id
                    join p in _context.Projects on al.ProjectId equals p.Id
                    where al.SentDate <= cutoffDate
                          && al.IsAccepted == false
                          && al.IsReallocated == false
                          && (al.Status == "Pending" || al.Status == null)
                    select new
                    {
                        al.Id,
                        al.FundingCallId,
                        al.ProjectId,
                        al.ApprovedAmount,
                        al.IsReallocated,
                        al.ApplicationId,
                        fc.FundingBudget,
                        fc.FundingCallName,
                        p.ProjectName
                    }
                ).ToListAsync();

                _logger.LogInformation($"Found {awardsToProcess.Count} unaccepted awards to process");

                if (awardsToProcess.Any())
                {
                    // Group awards by FundingCallId
                    var awardsByFundingCall = awardsToProcess.GroupBy(a => a.FundingCallId);

                    foreach (var fundingCallGroup in awardsByFundingCall)
                    {
                        await using var transaction = await _context.Database.BeginTransactionAsync();

                        try
                        {
                            decimal totalAmountForCall = 0;
                            var fundingCallId = fundingCallGroup.Key;
                            string fundingCallName = fundingCallGroup.First().FundingCallName;

                            _logger.LogInformation($"Processing {fundingCallGroup.Count()} awards for funding call {fundingCallId}");

                            foreach (var award in fundingCallGroup)
                            {

                                lstAppsToSendEmail.Add(award.ApplicationId);

                                totalAmountForCall += award.ApprovedAmount;

                                // Update AwardLetter entity
                                var _award = await _context.AwardLetters.FindAsync(award.Id);
                                _award.IsReallocated = true;
                                _award.ReallocationDate = DateTime.Now;
                                _award.Status = "Reallocated";
                                _award.ModifiedDate = DateTime.Now;

                                _context.AwardLetters.Update(_award);

                                // Insert into FundingBudgetLedger entity
                                var ledgerEntry = new FundingBudgetLedger
                                {
                                    FundingCallId = award.FundingCallId,
                                    ProjectId = award.ProjectId,
                                    ApplicationId = award.ApplicationId,
                                    UserId = -1, // System user
                                    TransactionAmount = award.ApprovedAmount,
                                    TransactionDate = DateTime.Now,
                                    Description = $"Funds reallocated - Award letter not accepted within {_settings.DaysToAccept} days"
                                };

                                await _context.FundingBudgetLedger.AddAsync(ledgerEntry);

                                _logger.LogInformation($"Processed award {award.Id} for amount {award.ApprovedAmount:C} - Added to ledger");
                            }

                            // Save all changes in one batch
                            await _context.SaveChangesAsync();

                            await transaction.CommitAsync();

                            reallocatedCount += fundingCallGroup.Count();

                            _logger.LogInformation(
                                $"Successfully reallocated {fundingCallGroup.Count()} awards for funding call {fundingCallName}. " +
                                $"Total amount: {totalAmountForCall:C}. (Budget will be updated by calculation service)"
                            );

                        }
                        catch (Exception ex)
                        {
                            await transaction.RollbackAsync();
                            _logger.LogError(ex, $"Failed to process funding call {fundingCallGroup.Key}. All awards in this call have been rolled back.");
                        }
                    }
                }


                try
                {
                    if(lstAppsToSendEmail.Count>0)    
                         _logger.LogInformation($"Start send re-allocation emails to. { lstAppsToSendEmail.Count } Applicants.");
                        await _emailRepository.SendReallocationOfFundsApplicantEmail(lstAppsToSendEmail);
                    _logger.LogInformation($"Send re-allocation emails to. SUCCESS to { lstAppsToSendEmail.Count } Applicants.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Failed to process SendReallocationOfFundsApplicantEmail..");
                }

            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during fund reallocation process");
            }

            return reallocatedCount;
        }

        public async Task<List<ReallocationResult>> GetLastReallocationResultsAsync()
        {
            try
            {
                var results = await (
                    from fra in _context.FundReallocationAudit
                    join fc in _context.FundingCalls on fra.FundingCallId equals fc.Id
                    join p in _context.Projects on fra.ProjectId equals p.Id
                    orderby fra.ReallocationDate descending
                    select new ReallocationResult
                    {
                        FundingCallId = fra.FundingCallId,
                        FundingCallName = fc.FundingCallName,
                        ProjectId = fra.ProjectId,
                        ProjectName = p.ProjectName,
                        ApplicationId = fra.ApplicationId,
                        ReallocatedAmount = fra.ReallocatedAmount,
                        ReallocationDate = fra.ReallocationDate,
                        Success = true, // hardcoded like your SQL
                        Message = "Funds reallocated",
                        NewFundingBudget = Convert.ToDecimal(fc.FundingBudgetAvailable)
                    }
                )
                .Take(100)
                .ToListAsync();

                _logger.LogInformation($"Retrieved {results.Count} reallocation results");
                return results;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving reallocation results");
                return new List<ReallocationResult>();
            }
        }

        public async Task<int> GetAwardLettersCountAsync()
        {
            try
            {
                var count = await _context.AwardLetters.CountAsync();
                return count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting award letters count");
                return 0;
            }
        }

        public async Task DebugAwardLettersAsync()
        {
            try
            {
                var awardLetters = await _context.AwardLetters
                    .Select(al => new
                    {
                        al.Id,
                        al.ApplicationId,
                        al.FundingCallId,
                        al.ProjectId,
                        al.ApprovedAmount,
                        al.SentDate,
                        al.IsAccepted,
                        al.IsReallocated,
                        al.Status,
                        DaysSinceSent = EF.Functions.DateDiffDay(al.SentDate, DateTime.Now)
                    })
                    .OrderByDescending(al => al.SentDate)
                    .ToListAsync();

                foreach (var al in awardLetters)
                {
                    _logger.LogInformation("========== AWARD LETTER DETAILS ==========");
                    _logger.LogInformation($"Id: {al.Id}");
                    _logger.LogInformation($"ApplicationId: {al.ApplicationId}");
                    _logger.LogInformation($"FundingCallId: {al.FundingCallId}");
                    _logger.LogInformation($"ProjectId: {al.ProjectId}");
                    _logger.LogInformation($"ApprovedAmount: {al.ApprovedAmount}");
                    _logger.LogInformation($"SentDate: {al.SentDate}");
                    _logger.LogInformation($"IsAccepted: {al.IsAccepted}");
                    _logger.LogInformation($"IsReallocated: {al.IsReallocated}");
                    _logger.LogInformation($"Status: {al.Status}");
                    _logger.LogInformation($"DaysSinceSent: {al.DaysSinceSent}");
                    _logger.LogInformation("==========================================");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error debugging award letters");
            }

        }

        public async Task<int> GetEligibleAwardsCountAsync()
        {
            try
            {
                var cutoffDate = DateTime.Now.AddDays(-_settings.DaysToAccept);

                var eligibleCount = await _context.AwardLetters
                    .Where(al => al.SentDate <= cutoffDate
                                 && !al.IsAccepted
                                 && !al.IsReallocated
                                 && (al.Status == "Pending" || al.Status == null))
                    .CountAsync();

                return eligibleCount;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting eligible awards count");
                return 0;
            }

        }

        public async Task CheckRequiredTablesAsync()
        {
            try
            {
                // Check if tables exist by attempting a simple query
                var tables = new[] { "AwardLetters", "FundingCalls", "Projects", "FundReallocationAudit" };

                foreach (var table in tables)
                {
                    try
                    {
                        // EF doesn’t have a direct “does table exist” API, but you can query dynamically
                        var sql = $"SELECT TOP 1 1 FROM [{table}]";
                        var result = await _context.Database.ExecuteSqlRawAsync(sql);

                        _logger.LogInformation($"✓ Table '{table}' exists and is accessible");
                    }
                    catch (SqlException ex) when (ex.Number == 208)
                    {
                        _logger.LogWarning($"⚠ Table '{table}' does not exist");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"⚠ Table '{table}' check failed: {ex.Message}");
                    }
                }

                // Additional check for FundingCalls NULL budgets
                try
                {
                    var nullCount = await _context.FundingCalls
                        .Where(fc => fc.FundingBudget == null)
                        .CountAsync();

                    if (nullCount > 0)
                    {
                        _logger.LogWarning($"⚠ Found {nullCount} funding calls with NULL budgets. These will be initialized to 0 when reallocating.");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Could not check NULL budgets: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking tables and budgets");
            }

        }
    }
}
