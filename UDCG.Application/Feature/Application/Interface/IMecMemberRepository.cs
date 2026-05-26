using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace UDCG.Application.Feature.Application.Interface
{
    
   public interface IMecMemberRepository
    {
    bool UserExistsInMec(string employeeNo);
    }

}
