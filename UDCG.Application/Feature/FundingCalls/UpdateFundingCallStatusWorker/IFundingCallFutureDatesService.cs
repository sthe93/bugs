using System.Threading;
using System.Threading.Tasks;

namespace UDCG.Application.Feature.FundingCalls.UpdateFundingCallStatusWorker
{
    public interface IFundingCallFutureDatesService
    {
        Task UpdateFundingCallStatusesAsync(CancellationToken cancellationToken = default);
    }
}
