using System.Threading.Tasks;

namespace UDCG.Application.Common
{
    public interface IIntegrationCircleService
    {
        Task<StaffBioResponse> GetStaffInformationWithStaffNum(string staffNum);
    }

    public class StaffBioResponse
    {
        public string EMPLOYEE_NUMBER { get; set; }
        public string FIRST_NAME { get; set; }
        public string LAST_NAME { get; set; }
        public string EMAIL_ADDRESS { get; set; }
        public string POSITION_NAME { get; set; }
        public string CAMPUS { get; set; }
        public string FACULTY_DIVISION { get; set; }
        public string DEPARTMENT_NAME { get; set; }
    }
}