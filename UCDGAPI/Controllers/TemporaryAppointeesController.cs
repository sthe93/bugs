using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using UCDG.Domain.Entities;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.Application.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class TemporaryAppointeesController : ControllerBase
    {
        private readonly ITemporaryAppointeesRepository _temporaryAppointeesRepository;

        public TemporaryAppointeesController(ITemporaryAppointeesRepository temporaryAppointeesRepository)
        {
            _temporaryAppointeesRepository = temporaryAppointeesRepository;
        }

        [HttpPost]
        public async Task<ActionResult<List<TemporaryAppointeeViewModel>>> PostTemporaryAppointee(TemporaryAppointeeViewModel temporaryAppointee)
        {
            if (temporaryAppointee != null)
            {
                return Ok(await _temporaryAppointeesRepository.Add(temporaryAppointee)); 
            }

            return BadRequest("Temporary appointment information required");
        }

        [HttpGet("{applicationsId}")]
        public async Task<ActionResult<List<TemporaryAppointeeViewModel>>> GetTemporaryAppointees(int applicationsId)
        {
            List<TemporaryAppointeeViewModel> tempList = new List<TemporaryAppointeeViewModel>();
            if (applicationsId != 0)
            {
                tempList = await _temporaryAppointeesRepository.GetTemporaryAppointeesByApplicationId(applicationsId);
            }

            return tempList;
        }

        [HttpGet("UpdateTemporaryAppointee/{applicationsId}")]
        public async Task<ActionResult<List<TemporaryAppointeeViewModel>>> UpdateTemporaryAppointee(int applicationsId)
        {

            if (applicationsId != 0)
            {
                await _temporaryAppointeesRepository.UpdateTemporaryAppointee(applicationsId);
            }

            return Ok();
        }

        [HttpGet("DeleteTemporaryAppointee/{TemporaryAppointeeId}")]
        public async Task<ActionResult> DeleteTemporaryAppointee(int TemporaryAppointeeId)
        {

            if (TemporaryAppointeeId != 0)
            {
                return Ok(await _temporaryAppointeesRepository.DeleteTemporaryAppointee(TemporaryAppointeeId));
            }

            return BadRequest();
        }

        [HttpPost("SaveStaffImprovementTemporaryAppointee")]
        public async Task<ActionResult<TemporaryAppointees>> SaveStaffImprovementTemporaryAppointee([FromBody] TemporaryAppointeeViewModel model)
        {
            if (model == null)
            {
                return BadRequest("Invalid request.");
            }

            if (model.ApplicationsId <= 0)
            {
                return BadRequest("Invalid application id.");
            }

            var result = await _temporaryAppointeesRepository.SaveStaffImprovementTemporaryAppointee(model);

            if (result == null)
            {
                return BadRequest("Could not save temporary appointee.");
            }

            return Ok(result);
        }
    }
}
