
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UCDG.Domain.Entities
{
    public class AwardLetters
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int ApplicationId { get; set; }

        [Required]
        public int FundingCallId { get; set; }

        [Required]
        public int ProjectId { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal ApprovedAmount { get; set; }

        [Required]
        public DateTime SentDate { get; set; }

        public DateTime? AcceptedDate { get; set; }

        [Required]
        public bool IsAccepted { get; set; } = false;

        [Required]
        public bool IsReallocated { get; set; } = false;

        public DateTime? ReallocationDate { get; set; }

        [Required]
        [StringLength(50)]
        public string Status { get; set; } = "Pending";

        [Required]
        public DateTime CreatedDate { get; set; } = DateTime.Now;

        public DateTime? ModifiedDate { get; set; }
    }
}
