using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.ApplicationProject.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ApplicationsProjectsController : ControllerBase
    {
        private readonly IApplicationProjectRepository _applicationProjectRepository;

        public ApplicationsProjectsController(IApplicationProjectRepository applicationProjectRepository)
        {
            _applicationProjectRepository = applicationProjectRepository;
        }

        [HttpGet("{applicationId}")]
        public async Task<ActionResult<List<ApplicationsProjectsViewModel>>> GetApplicationsProjectsById(int applicationId)
        {
            List<ApplicationsProjects> applicationsProjects = new List<ApplicationsProjects>();
            List<ApplicationsProjectsViewModel> applicationsProjectsViewModel = new List<ApplicationsProjectsViewModel>();

            applicationsProjects = await _applicationProjectRepository.GetApplicationsProjectsById(applicationId);

            if (applicationsProjects != null)
            {
                foreach (var model in applicationsProjects)
                {

                    ApplicationsProjectsViewModel viewModel = new ApplicationsProjectsViewModel
                    {
                        ApplicationId = model.ApplicationsId,
                        ProjectId     = model.ProjectsId                      
                    };

                    applicationsProjectsViewModel.Add(viewModel);
                }
            }
            return applicationsProjectsViewModel;

        }
    }
}
