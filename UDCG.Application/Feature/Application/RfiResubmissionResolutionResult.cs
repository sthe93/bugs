using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UCDG.Domain.Entities;

namespace UDCG.Application.Feature.Application
{
    public class RfiResubmissionResolutionResult
    {
        public ApplicationStatus PendingStatus { get; set; }
        public bool IsTemporaryApprover { get; set; }
        public int? TemporaryUserId { get; set; }
        public string TemporaryUserEmail { get; set; }
        public string TemporaryRoleType { get; set; }
    }
}
