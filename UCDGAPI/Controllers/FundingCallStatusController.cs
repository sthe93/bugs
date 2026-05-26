using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UCDG.Domain.Entities;
using UCDG.Persistence;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class FundingCallStatusController : ControllerBase
    {
        private readonly UCDGDbContext _context;

        public FundingCallStatusController(UCDGDbContext context)
        {
            _context = context;
        }


        // GET: api/FundingCallStatus
        [HttpGet]
        public async Task<ActionResult<IEnumerable<FundingCallStatus>>> GetFundingCallStatus()
        {
            return await _context.FundingCallStatus.ToListAsync();
        }

        // GET: api/FundingCallStatus/5
        [HttpGet("{FundingCallStatusId}")]
        public async Task<ActionResult<FundingCallStatus>> GetFundingCallStatus(int fundingCallStatusId)
        {
            FundingCallStatus fundingCallStatus = await _context.FundingCallStatus.FindAsync(fundingCallStatusId);

            if (fundingCallStatus != null)
            {               
                return fundingCallStatus;
            }
            else
            {
                return NotFound();
            }

        }
    }
}
