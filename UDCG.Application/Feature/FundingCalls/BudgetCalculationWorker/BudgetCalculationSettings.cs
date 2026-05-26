using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace UDCG.Application.Feature.FundingCalls.BudgetCalculationWorker
{
    public class BudgetCalculationSettings
    {
        public int CheckIntervalMinutes { get; set; }
        public bool RunImmediately { get; set; }
        public bool EnableLogging { get; set; }
    }
}
