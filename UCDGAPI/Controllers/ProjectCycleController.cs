using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using UCDG.Domain.Entities;
using UDCG.Application.Feature.ProjectCycle.Interfaces;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProjectCycleController : ControllerBase
    {
        private readonly IProjectCycleRepository _projectCycleRepository;

        public ProjectCycleController(IProjectCycleRepository projectCycleRepository)
        {
            _projectCycleRepository = projectCycleRepository;
        }

        [HttpGet("ActiveProjectCycle")]
        public async Task<ActionResult<ProjectCycles>> GetActiveProjectCycle()
        {
            try
            {
                ProjectCycles projectCycle = new ProjectCycles();

                projectCycle = await _projectCycleRepository.GetActiveProjectCycle();

                return projectCycle;
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }
        }

        [HttpGet()]
        public async Task<ActionResult<List<ProjectCycles>>> GetAllProjectCycles()
        {
            try
            {
              
                List<ProjectCycles> projectCycles = new List<ProjectCycles>();

                projectCycles = await _projectCycleRepository.GetAllProjectCycles();

                return projectCycles;
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ProjectCycles>> GetProjectCycle(int Id)
        {  

            ProjectCycles project = await _projectCycleRepository.GetProjectCycleById(Id);

            return project;

        }

        [HttpPost]
        public async Task<ActionResult<ProjectCycles>> PostProjectCycle(ProjectCycles model)
        {
            if (model.Id != 0)
            {
                await _projectCycleRepository.Update(model);
            }
            else
            {
                await _projectCycleRepository.Add(model);
            }


            return CreatedAtAction("GetAllProjectCycles", model);
        }

        [HttpGet("SearchProjectCycle/{period}")]
        public async Task<ActionResult<ProjectCycles>> SearchProjectCycle(string period)
        {
            ProjectCycles projectCycles = await _projectCycleRepository.GetProjectCycleByPeriod(period);

            return projectCycles;
        }
    }
}
