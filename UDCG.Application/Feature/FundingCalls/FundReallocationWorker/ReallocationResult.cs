using System;

namespace UDCG.Application.Feature.FundingCalls.FundReallocationWorker
{
    public class ReallocationResult
    {
        public int FundingCallId { get; set; }
        public string FundingCallName { get; set; }
        public int ApplicationId { get; set; }
        public int ProjectId { get; set; }
        public string ProjectName { get; set; }
        public decimal ReallocatedAmount { get; set; }
        public decimal NewFundingBudget { get; set; }
        public DateTime ReallocationDate { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }
    }
}
