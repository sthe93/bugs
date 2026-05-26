using System;

namespace UCDG.Domain.Entities
{
    public class FundingBudgetLedger
    {
        public int Id { get; set; }

        public int FundingCallId { get; set; }
        public int ProjectId { get; set; }
        public int ApplicationId { get; set; }
        public int? UserId { get; set; }
        public decimal TransactionAmount { get; set; }
        public DateTime TransactionDate { get; set; }
        public string? Description { get; set; }

        // Navigation properties
        public FundingCalls FundingCall { get; set; }
        public Projects Project { get; set; }
        public Applications Application { get; set; }

    }
}
