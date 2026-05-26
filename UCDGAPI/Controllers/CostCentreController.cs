using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System;
using System.Threading.Tasks;
using UDCG.Application.Common;
using UDCG.Application.Feature.Application.Interface;
using UDCG.Application.Feature.Application.Resources;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CostCentreController : ControllerBase
    {
        private readonly IMapper _mapper;
        private readonly ICostCentreRepository _icostCentreRepository;
        private readonly IOptions<ApiIntegrationCircleAPICostCentreModel> _integrationCircleAPICostCentre;
        public CostCentreController(IMapper mapper, ICostCentreRepository icostCentreRepository, IOptions<ApiIntegrationCircleAPICostCentreModel> integrationCircleAPICostCentre)
        { 
            _mapper = mapper;
            _icostCentreRepository = icostCentreRepository;
            _integrationCircleAPICostCentre = integrationCircleAPICostCentre;
        }

        [HttpPost("/api/costcentre/Verify")]
        public async Task<CostCentreNumberReadModel> Verify(string centreCode)
        {

            try
            {
                var dd = _integrationCircleAPICostCentre.Value;

                CostCentreNumberReadModel costCentreViewModel = new CostCentreNumberReadModel();

                if (string.IsNullOrEmpty(centreCode))
                {
                    return null;
                }

                costCentreViewModel = await _icostCentreRepository.GetCostCentreByCode(new GetCostCentreDataQuery { CostCentreNumber = centreCode, ApiIntegrationCircleAPICostCentreModel = dd });

                return costCentreViewModel; 
               

            }
            catch (Exception msg)
            {
                return null;
            }
        }
    }
}
