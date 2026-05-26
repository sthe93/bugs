
namespace UDCG.Application.Feature.FundingCalls.FundReallocationWorker
{
    public class FundReallocationSettings
    {
        public int DaysToAccept { get; set; }
        public int CheckIntervalHours { get; set; }
        public bool RunImmediately { get; set; }
        public bool EnableLogging { get; set; }
    }
}
