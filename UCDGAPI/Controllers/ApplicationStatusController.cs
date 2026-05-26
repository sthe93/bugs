using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UDCG.Application.Feature.Application.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ApplicationStatusController : ControllerBase
    {
        private readonly IApplicationStatusRepository _applicationStatusRepository;

        public ApplicationStatusController(IApplicationStatusRepository applicationStatusRepository)
        {
            _applicationStatusRepository = applicationStatusRepository;
        }

        [HttpGet]
        public async Task<ActionResult<List<ApplicationStatus>>> GetAllApplicationStatus()
        {
            try
            {
                List<ApplicationStatus> applicationStatuses = new List<ApplicationStatus>();

                applicationStatuses = await _applicationStatusRepository.GetAllApplicationStatus();

                return applicationStatuses;
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }
        }
    }
}
