using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using UCDG.Domain.Entities;
using UDCG.Application.Feature.Project;
using UDCG.Application.Feature.Project.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProjectsController : Controller
    {

        private readonly IProjectRepository _projectRepository;

        public ProjectsController(IProjectRepository projectRepository)
        {
            _projectRepository = projectRepository;
        }


        // GET: api/Projects
        [HttpPost("FilterProjects")]
        public async Task<ActionResult<List<Projects>>> FilterProjects(SearchProjectViewModel projectViewModel)
        {
            List<Projects> result = new List<Projects>();

            if(projectViewModel.ProjectCycleId != 0 || !string.IsNullOrEmpty(projectViewModel.Name))
            {
                result = await _projectRepository.SearchProjects(projectViewModel.Name, projectViewModel.ProjectCycleId);
            }
            else
            {
                result = await _projectRepository.GetAllProjectAndCycles();
            }
            return result;
        }

        // GET: api/FundingCalls/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Projects>> GetProjects(int Id)
        {
            Projects project = new Projects();

            project = await _projectRepository.GetProjectById(Id);

            return project;

        }

        // GET: api/Projects
        [HttpGet]
        public async Task<ActionResult<List<Projects>>> GetProjects()
        {
             
            List<Projects> projects = await _projectRepository.GetActiveCycleProjects();

            return projects;
        }

        [HttpGet("ProjectsAndCycles")]
        public async Task<ActionResult<IEnumerable<Projects>>> GetProjectsAndCycles()
        {
            List<Projects> projects = await _projectRepository.GetAllProjectAndCycles();

            return projects;
        }

        [HttpPost]
        public async Task<ActionResult<FundingCalls>> PostProjects(Projects projects)
        {
            if (projects.Id != 0)
            {
                await _projectRepository.Update(projects);
            }
            else
            {
                await _projectRepository.Add(projects);
            }


            return CreatedAtAction("GetProjects", projects);
        }
    }
}
