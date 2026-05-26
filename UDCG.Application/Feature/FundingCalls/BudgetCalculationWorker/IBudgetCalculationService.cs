using System.Threading.Tasks;

namespace UDCG.Application.Feature.FundingCalls.BudgetCalculationWorker
{
    public interface IBudgetCalculationService
    {
        Task CalculateBudgetAsync();
    }
}
