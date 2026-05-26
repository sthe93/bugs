
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UCDG.Domain.Entities
{
    public  class FundingCallStatusLog
    {
        [Key]
        public int LogId { get; set; }
        public int FundingCallId { get; set; }
        public int OldFundingCallStatusId { get; set; }
        public int NewFundingCallStatusId { get; set; }
        public string ChangeReason { get; set; }
        public string ChangedBy { get; set; }
        public DateTime ChangedDate { get; set; }
    }
}
