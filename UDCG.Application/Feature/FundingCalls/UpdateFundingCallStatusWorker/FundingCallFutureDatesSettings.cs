
namespace UDCG.Application.Feature.FundingCalls.UpdateFundingCallStatusWorker
{
    public class FundingCallFutureDatesSettings
    {
        public int DaysToAccept { get; set; }
        public int CheckIntervalHours { get; set; }
        public bool RunImmediately { get; set; }
        public bool EnableLogging { get; set; }
    }
}
