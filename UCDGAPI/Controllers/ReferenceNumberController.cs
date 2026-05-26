using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using UDCG.Application.Feature.PersistentSetting.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ReferenceNumberController : ControllerBase
    {
        private readonly IPersistentSettingsRepository _persistentSettingsRepository;

        public ReferenceNumberController(IPersistentSettingsRepository persistentSettingsRepository)
        {
            _persistentSettingsRepository = persistentSettingsRepository;
        }

        // GET: api/<ReferenceNumberController>
        [HttpGet]
        public async Task<IActionResult> GetReferenceNumber()
        {
            string reference = await _persistentSettingsRepository.GetReferenceNumber();
          
            return Ok(reference);
        }

    }
}
