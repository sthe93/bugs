using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UCDG.Domain.Entities
{
    public class FundReallocationAudit
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int FundingCallId { get; set; }

        [Required]
        public int ProjectId { get; set; }

        [Required]
        public int ApplicationId { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal ReallocatedAmount { get; set; }

        [Required]
        public DateTime ReallocationDate { get; set; }

        [StringLength(500)]
        public string? Reason { get; set; }

        [Required]
        public DateTime CreatedDate { get; set; } = DateTime.Now;
    }
}
