using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.Internal;
using UCDG.Domain.Entities;
using UCDG.Persistence;
using UCDG.Persistence.Enums;
using UDCG.Application.Feature.FundingCalls;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class FundingCallsController : ControllerBase
    {
        private readonly UCDGDbContext _context;

        public FundingCallsController(UCDGDbContext context)
        {
            _context = context;
        }

        [HttpPost("FilterFundingCalls")]
        public async Task<ActionResult<IEnumerable<FundingCalls>>> FilterFundingCalls(SearchFundingViewModel fundingViewModel)
        {
            var query = _context.FundingCalls
                .AsNoTracking()
                .Include(c => c.FundingCallStatus)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(fundingViewModel.SearchCallName))
            {
                var search = fundingViewModel.SearchCallName.Trim();
                query = query.Where(c => c.FundingCallName.Contains(search));
            }

            if (fundingViewModel.FundingCallStatusId != 0)
            {
                query = query.Where(c => c.FundingCallStatus.FundingCallStatusId == fundingViewModel.FundingCallStatusId);
            }

            if (fundingViewModel.OpeningDateFilter.HasValue)
            {
                var openingDate = fundingViewModel.OpeningDateFilter.Value.Date;
                var nextOpeningDate = openingDate.AddDays(1);

                query = query.Where(c => c.OpeningDate >= openingDate && c.OpeningDate < nextOpeningDate);
            }

            if (fundingViewModel.ClosingDateFilter.HasValue)
            {
                var closingDate = fundingViewModel.ClosingDateFilter.Value.Date;
                var nextClosingDate = closingDate.AddDays(1);

                query = query.Where(c => c.ClosingDate >= closingDate && c.ClosingDate < nextClosingDate);
            }

            if (fundingViewModel.ProjectId != 0)
            {
                var projectId = fundingViewModel.ProjectId;

                query = query.Where(fc =>
                    _context.FundingCallsProjects.Any(fcp =>
                        fcp.FundingCallsId == fc.Id &&
                        fcp.ProjectsId == projectId));
            }

            var result = await query
                .OrderByDescending(c => c.CreatedDate)
                .ToListAsync();

            if (!result.Any())
                return result;

            var fundingCallIds = result.Select(x => x.Id).ToList();

            var projectLinks = await (
                from fcp in _context.FundingCallsProjects.AsNoTracking()
                join p in _context.Projects.AsNoTracking()
                    on fcp.ProjectsId equals p.Id
                where fundingCallIds.Contains(fcp.FundingCallsId)
                select new
                {
                    fcp.FundingCallsId,
                    ProjectId = p.Id,
                    p.ProjectName
                })
                .ToListAsync();

            var groupedProjects = projectLinks
                .GroupBy(x => x.FundingCallsId)
                .ToDictionary(
                    g => g.Key,
                    g => new
                    {
                        ProjectIds = g.Select(x => x.ProjectId.ToString()).ToArray(),
                        Projects = g.Select(x => new Projects
                        {
                            Id = x.ProjectId,
                            ProjectName = x.ProjectName
                        }).ToList()
                    });

            foreach (var item in result)
            {
                if (groupedProjects.TryGetValue(item.Id, out var projectData))
                {
                    item.ProjectId = projectData.ProjectIds;
                    item.FundingCallProjects = projectData.Projects;
                }
                else
                {
                    item.ProjectId = Array.Empty<string>();
                    item.FundingCallProjects = new List<Projects>();
                }
            }

            return result;
        }
        private async Task ExpiryCallsWithPassedDate()
        {
            var status = await _context.FundingCallStatus.FirstOrDefaultAsync(c => c.Status == FundingCallStatusEnum.Expired.GetDescription());

            var today = DateTime.Today;

            var updateExpired = await _context.FundingCalls.Include(c => c.FundingCallStatus).Where(c => c.ClosingDate.Date < today).ToListAsync();

            updateExpired.ForEach(o => { o.FundingCallStatus = status; });

            await _context.SaveChangesAsync();
        }

        // GET: api/FundingCalls
        [HttpGet]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<FundingCalls>>> GetFundingCalls()
        {
            await ExpiryCallsWithPassedDate();

            var result = await _context.FundingCalls
                .AsNoTracking()
                .Include(c => c.FundingCallStatus)
                .OrderByDescending(c => c.CreatedDate)
                .ToListAsync();

            if (!result.Any())
                return result;

            foreach (var item in result)
            {
                if (item.AmendedClosingDate.HasValue)
                    item.ClosingDate = item.AmendedClosingDate.Value;
            }

            var fundingCallIds = result.Select(x => x.Id).ToList();

            var fundingCallProjects = await (
                from fcp in _context.FundingCallsProjects.AsNoTracking()
                join p in _context.Projects.AsNoTracking()
                    on fcp.ProjectsId equals p.Id
                where fundingCallIds.Contains(fcp.FundingCallsId)
                select new
                {
                    fcp.FundingCallsId,
                    ProjectId = p.Id,
                    p.ProjectName
                })
                .ToListAsync();

            var groupedProjects = fundingCallProjects
                .GroupBy(x => x.FundingCallsId)
                .ToDictionary(
                    g => g.Key,
                    g => new
                    {
                        ProjectIds = g.Select(x => x.ProjectId.ToString()).ToArray(),
                        Projects = g.Select(x => new Projects
                        {
                            Id = x.ProjectId,
                            ProjectName = x.ProjectName
                        }).ToList()
                    });

            foreach (var item in result)
            {
                if (groupedProjects.TryGetValue(item.Id, out var projectData))
                {
                    item.ProjectId = projectData.ProjectIds;
                    item.FundingCallProjects = projectData.Projects;
                }
                else
                {
                    item.ProjectId = Array.Empty<string>();
                    item.FundingCallProjects = new List<Projects>();
                }
            }

            return result;
        }

        [HttpGet("SearchFundingCalls/{name}")]
        public async Task<ActionResult<FundingCalls>> SearchFundingCalls(string name)
        {
            FundingCalls fundingCalls = await _context.FundingCalls.Include(c => c.FundingCallStatus).Where(c => c.FundingCallName.ToLower().Trim() == name.ToLower().Trim()).FirstOrDefaultAsync();

            return fundingCalls;

        }

        // GET: api/FundingCalls/5
        [HttpGet("{id}")]
        public async Task<ActionResult<FundingCalls>> GetFundingCalls(int id)
        {


            FundingCalls fundingCalls = await _context.FundingCalls.Include(c => c.FundingCallStatus).Where(c => c.Id == id).FirstOrDefaultAsync();

            List<Projects> projectList = _context.Projects.ToList();

            if (fundingCalls != null)
            {
                List<string> projectIds = _context.FundingCallsProjects.Where(c => c.FundingCallsId == id).Select(c => c.ProjectsId.ToString()).ToList();
                fundingCalls.ProjectId = projectIds.ToArray();

                if (fundingCalls.ProjectId != null)
                {
                    List<Projects> projectListDetails = new List<Projects>();

                    for (int i = 0; i < fundingCalls.ProjectId.Count(); i++)
                    {
                        foreach (var project in projectList)
                        {
                            if (project.Id == Convert.ToInt32(fundingCalls.ProjectId[i]))
                            {
                                Projects details = new Projects
                                {
                                    Id = project.Id,
                                    ProjectName = project.ProjectName
                                };

                                projectListDetails.Add(details);
                                fundingCalls.FundingCallProjects = projectListDetails;
                            }
                        }

                    }
                }

                return fundingCalls;

            }
            else
            {
                return NotFound();
            }

        }

        // PUT: api/FundingCalls/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for
        // more details, see https://go.microsoft.com/fwlink/?linkid=2123754.
        [HttpPut]
        public async Task<ActionResult<FundingCalls>> PutFundingCalls(int id, FundingCalls fundingCalls)
        {

            try
            {
                _context.Entry(fundingCalls).State = EntityState.Modified;

                if (id != 0 && fundingCalls.ProjectId != null)
                {
                    List<FundingCallsProjects> fundingCallsProjects = _context.FundingCallsProjects.Where(c => c.FundingCallsId == id).ToList();

                    foreach (var items in fundingCallsProjects)
                    {


                        _context.FundingCallsProjects.Remove(items);
                        _context.SaveChanges();
                    }


                    if (fundingCalls.ProjectId.Any())
                    {
                        foreach (var projectId in fundingCalls.ProjectId)
                        {
                            _context.FundingCallsProjects.Add(new FundingCallsProjects { ProjectsId = Convert.ToInt32(projectId), FundingCallsId = id });
                            _context.SaveChanges();
                        }
                    }

                }
                await _context.SaveChangesAsync();

            }
            catch (DbUpdateConcurrencyException)
            {
                if (!FundingCallsExists(fundingCalls.Id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }

            return CreatedAtAction("GetFundingCalls", new { id = fundingCalls.Id }, fundingCalls);

        }

        // POST: api/FundingCalls
        // To protect from overposting attacks, enable the specific properties you want to bind to, for
        // more details, see https://go.microsoft.com/fwlink/?linkid=2123754.
        [HttpPost]
        public async Task<ActionResult<FundingCalls>> PostFundingCalls(FundingCalls fundingCalls)
        {


            if (fundingCalls.Id != 0)
            {
                fundingCalls.ModifiedDate = DateTime.Now;

                if (fundingCalls.ClosingDate >= DateTime.Now && fundingCalls.OpeningDate <= DateTime.Now)
                {
                    //In progress
                    FundingCallStatus status = _context.FundingCallStatus.Where(c => c.Status == FundingCallStatusEnum.InProgress.GetDescription()).FirstOrDefault();
                    fundingCalls.FundingCallStatus = status;
                }

                if (fundingCalls.ClosingDate < DateTime.Now)
                {
                    //Expired
                    FundingCallStatus status = _context.FundingCallStatus.Where(c => c.Status == FundingCallStatusEnum.Expired.GetDescription()).FirstOrDefault();
                    fundingCalls.FundingCallStatus = status;
                }

                if (fundingCalls.ClosingDate >= DateTime.Now && fundingCalls.OpeningDate >= DateTime.Now)
                {
                    FundingCallStatus status = _context.FundingCallStatus.Where(c => c.Status == FundingCallStatusEnum.New.GetDescription()).FirstOrDefault();
                    fundingCalls.FundingCallStatus = status;
                }

                _context.FundingCalls.Update(fundingCalls);
                _context.SaveChanges();

                List<FundingCallsProjects> fundingCallsProjects = _context.FundingCallsProjects.Where(c => c.FundingCallsId == fundingCalls.Id).ToList();

                foreach (var items in fundingCallsProjects)
                {
                    _context.FundingCallsProjects.Remove(items);
                    _context.SaveChanges();
                }
            }
            else
            {
                if (fundingCalls.OpeningDate < DateTime.Now)
                {
                    FundingCallStatus status = _context.FundingCallStatus.Where(c => c.Status == FundingCallStatusEnum.InProgress.GetDescription()).FirstOrDefault();
                    fundingCalls.CreatedDate = DateTime.Now;
                    fundingCalls.FundingCallStatus = status;
                }
                else
                {
                    FundingCallStatus status = _context.FundingCallStatus.Where(c => c.Status == FundingCallStatusEnum.New.GetDescription()).FirstOrDefault();
                    fundingCalls.CreatedDate = DateTime.Now;
                    fundingCalls.FundingCallStatus = status;
                }

                _context.FundingCalls.Add(fundingCalls);
                _context.SaveChanges();
            }

            if (fundingCalls.ProjectId.Any())
            {
                foreach (var projectId in fundingCalls.ProjectId)
                {
                    _context.AddRange(new FundingCallsProjects { ProjectsId = Convert.ToInt32(projectId), FundingCallsId = fundingCalls.Id });
                }
            }

            await _context.SaveChangesAsync();

            return CreatedAtAction("GetFundingCalls", new { id = fundingCalls.Id }, fundingCalls);
        }

        // DELETE: api/FundingCalls/5
        [HttpDelete("{id}")]
        public async Task<ActionResult<FundingCalls>> DeleteFundingCalls(int id)
        {
            var fundingCalls = await _context.FundingCalls.FindAsync(id);
            if (fundingCalls == null)
            {
                return NotFound();
            }

            _context.FundingCalls.Remove(fundingCalls);
            await _context.SaveChangesAsync();

            return fundingCalls;
        }


        // DELETE: api/FundingCalls/5
        [HttpPost("CloseFundingCalls")]
        public async Task<ActionResult<FundingCalls>> CloseFundingCalls(UpdateFundingCallClosingDate updateFundingCallClosingDate)
        {
            var fundingCalls = await _context.FundingCalls.FindAsync(updateFundingCallClosingDate.FundingCallId);
            if (fundingCalls == null)
            {
                return NotFound();
            }

            // var status = new FundingCallStatus();
            if (updateFundingCallClosingDate.ClosingDate <= DateTime.Now)
                fundingCalls.FundingCallStatus = _context.FundingCallStatus.Where(c => c.Status == FundingCallStatusEnum.Expired.GetDescription()).FirstOrDefault();

            fundingCalls.ClosingDate = updateFundingCallClosingDate.ClosingDate;
            fundingCalls.ModifiedDate = DateTime.Now;
            fundingCalls.ModifiedBy = updateFundingCallClosingDate.UserId;
            //  fundingCalls.FundingCallStatus = status;


            await _context.SaveChangesAsync();

            return Ok(fundingCalls);
        }

        private bool FundingCallsExists(int id)
        {
            return _context.FundingCalls.Any(e => e.Id == id);
        }
    }
}
