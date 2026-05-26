using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Collections.Generic;
using System.Threading.Tasks;
using UDCG.Application.Common;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.Emails.Interface;
using UDCG.Application.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class EmailsController : ControllerBase
    {
        private readonly IEmailSentRepository _emailSentRepository;
        private readonly INotificationService _notificationService;
        private readonly ApiIntegrationCircleModel _options;
        private readonly ApiInfoModel _apiInfo;

        public EmailsController(IEmailSentRepository emailSentRepository, INotificationService notificationService, IOptions<ApiInfoModel> apiInfo, IOptions<ApiIntegrationCircleModel> options)
        {
            _emailSentRepository = emailSentRepository;
            _notificationService = notificationService;
            _options = options.Value;
            _apiInfo = apiInfo.Value;
            _notificationService.ApiInfo = _apiInfo;
        }

        [HttpPost("NewApplicantEmail")]
        public async Task<ActionResult> NewApplicantEmail(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicantEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();

        }

        [HttpPost("NewApplicantDeanEmail")]
        public async Task<ActionResult> NewApplicantDeanEmail(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicantDeanEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }
            return Ok();
        }

        [HttpPost("NewApplicantDeanApprovedEmail")]
        public async Task<ActionResult> NewApplicantDeanApprovedEmail(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicantDeanApprovedEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }
            return Ok();
        }

        [HttpPost("NewApplicantDeanDeclinedEmail")]
        public async Task<ActionResult> NewApplicantDeanDeclinedEmail(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicantDeanDeclinedEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }
            return Ok();
        }

        [HttpPost("NewApplicantDeanRFIEmail")]
        public async Task<ActionResult> NewApplicantDeanRfiEmail(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicantDeanRfiEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }
            return Ok();
        }

        [HttpPost("NewApplicantDVCEmail")]
        public async Task<ActionResult> NewApplicantDvcEmail(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicantDvcEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }
            return Ok();
        }

        [HttpPost("NewApplicantDVCApprovedEmail")]
        public async Task<ActionResult> NewApplicantDvcApprovedEmail(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicantDvcApprovedEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }
            return Ok();
        }

        [HttpPost("NewApplicantDVCDeclinedEmail")]
        public async Task<ActionResult> NewApplicantDvcDeclinedEmail(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicantDvcDeclinedEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }
            return Ok();
        }

        [HttpPost("NewApplicantDVCRFIEmail")]
        public async Task<ActionResult> NewApplicantDvcrfiEmail(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicantDvcrfiEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }
            return Ok();
        }

        [HttpPost("ApplicationRFI")]
        public async Task<ActionResult> ApplicationRfi(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendApplicationRfiEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();

        }

        [HttpPost("NewApplicationHODApproved")]
        public async Task<ActionResult> NewApplicationHodApproved(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicationHodEmailBody(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();

        }

        [HttpPost("NewApplicationHODReceived")]
        public async Task<ActionResult> ApplicationHodApproved(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicationHodApprovedEmail(model, model.LastModifierUsername);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();

        }

        [HttpPost("ApplicationHODDeclined")]
        public async Task<ActionResult> ApplicationHodDeclined(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendApplicationHodDeclinedEmail(model, model.LastModifierUsername);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("ApplicationViceDeanReceived")]
        public async Task<ActionResult> ApplicationViceDeanReceived(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicationViceDeanReceivedEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("ApplicationViceDeanApproved")]
        public async Task<ActionResult> ApplicationViceDeanApproved(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendApplicationViceDeanApprovedEmail(model, model.LastModifierUsername);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("ApplicationViceDeanDeclined")]
        public async Task<ActionResult> ApplicationViceDeanDeclined(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendApplicationViceDeanDeclinedEmail(model, model.LastModifierUsername);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("ApplicationViceDeanRFI")]
        public async Task<ActionResult> ApplicationViceDeanRfi(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendApplicationViceDeanRfiEmail(model, model.LastModifierUsername);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("NewApplicationFundingAdminReceived")]
        public async Task<ActionResult> NewApplicationFundingAdminReceived(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicationFundingAdminReceivedEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("NewApplicationFundingAdminDeclined")]
        public async Task<ActionResult> NewApplicationFundingAdminDeclined(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicationFundingAdminDeclinedEmail(model, model.LastModifierUsername);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("NewApplicationDirectorReceived")]
        public async Task<ActionResult> NewApplicationDirectorReceived(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicationDirectorReceivedEmail(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("NewApplicationDirectorDeclined")]
        public async Task<ActionResult> NewApplicationDirectorDeclined(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicationDirectorDeclinedEmail(model, model.LastModifierUsername);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("ApplicationFBPReceived")]
        public async Task<ActionResult> ApplicationFbpReceived(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendNewApplicationFbpEmailBody(model);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("ApplicationDirectorRFI")]
        public async Task<ActionResult> ApplicationDirectorRfi(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendApplicationDirectorRfiEmail(model, model.LastModifierUsername);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpPost("ApplicationFundAdminRFI")]
        public async Task<ActionResult> ApplicationFundAdminRfi(ApplicationDetailsViewModel model)
        {
            if (model == null) return Ok();
            var value = await _emailSentRepository.SendApplicationFundAdminRfiEmail(model, model.LastModifierUsername);

            if (value != null)
            {
                _notificationService.SendAsync(value);
            }

            return Ok();
        }

        [HttpGet("ReminderDates")]
        public List<string> ReminderDates()
        {
            var dates = _emailSentRepository.LstGenerateReminderDatesQA();
            dates.Sort();
            return dates;
        }

    }
}
