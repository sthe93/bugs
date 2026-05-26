using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.SupportRequired.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ApplicationsSupportRequiredController : ControllerBase
    {
        private readonly IApplicationSupportRequiredRepository _applicationSupportRequiredRepository;

        public ApplicationsSupportRequiredController(IApplicationSupportRequiredRepository applicationSupportRequiredRepository)
        {
            _applicationSupportRequiredRepository = applicationSupportRequiredRepository;
        }

        [HttpGet("{applicationId}")]
        public async Task<ActionResult<List<ApplicationSupportRequiredViewModel>>> GetApplicationsSupportRequiredById(int applicationId)
        {
            List<ApplicationSupportRequired> applicationsSupportRequired = new List<ApplicationSupportRequired>();
            List<ApplicationSupportRequiredViewModel> applicationsViewModel = new List<ApplicationSupportRequiredViewModel>();

            applicationsSupportRequired = await _applicationSupportRequiredRepository.GetApplicationsSupportRequiredById(applicationId);

            if (applicationsSupportRequired != null)
            {
                foreach (var model in applicationsSupportRequired)
                {

                    ApplicationSupportRequiredViewModel viewModel = new ApplicationSupportRequiredViewModel
                    {
                        ApplicationId     = model.ApplicationsId,
                        SupportRequiredId = model.SupportRequiredId
                    };

                    applicationsViewModel.Add(viewModel);
                }
            }
            return applicationsViewModel;

        }
    }
}
