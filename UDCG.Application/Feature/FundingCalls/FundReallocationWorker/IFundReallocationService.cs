
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UDCG.Application.Feature.FundingCalls.FundReallocationWorker
{
    public interface IFundReallocationService
    {
        Task<int> ReallocateUnacceptedFundsAsync(CancellationToken cancellationToken = default);
        Task<List<ReallocationResult>> GetLastReallocationResultsAsync();
        Task<int> GetAwardLettersCountAsync();  
        Task<int> GetEligibleAwardsCountAsync();
        Task DebugAwardLettersAsync();
        Task CheckRequiredTablesAsync();
    }
}
