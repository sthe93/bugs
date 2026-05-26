using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace UDCG.Application.Feature.ApplicationsDashboard.Resources
{
    public enum AwaitingStage
    {
        Unknown = 0,
        ApplicantReturnedForInfo = 1,
        ApplicantAwardDecisionOrInfo = 2,
        FirstLineManager = 3,
        SecondLineManager = 4,
        FundAdmin = 5,
        SiaDirector = 6
    }
}
