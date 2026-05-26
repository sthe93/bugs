using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.Application.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PaymentsController : ControllerBase
    {
        private readonly IPaymentsRepository _paymentsRepository;
        readonly CultureInfo culture = new CultureInfo("en-ZA");

        public PaymentsController(IPaymentsRepository paymentsRepository)
        {
            _paymentsRepository = paymentsRepository;
        }

        [HttpPost]
        public async Task<ActionResult<List<PaymentsViewModel>>> PostPayments(List<PaymentsViewModel> payments)
        {
            if (payments != null)
            {
                List<Payments> paymentList = new List<Payments>();

                if (payments.FirstOrDefault().Id == 0)
                {
                    paymentList = await _paymentsRepository.Add(payments);
                }
                else
                {
                    paymentList = await _paymentsRepository.UpdateSearchCareerDevelopment(payments);
                }

                if (paymentList != null)
                {
                    payments.Clear();
                    foreach (var item in paymentList)
                    {
                        var model = new PaymentsViewModel
                        {
                            Id = item.Id,
                            Type = item.Type,
                            NumberOfWeeks = item.NumberOfWeeks,
                            HoursPerWeek = item.HoursPerWeek,
                            TotalNumberOfHours = item.TotalNumberOfHours,
                            RatePerHour = item.RatePerHour,
                            StartDate = item.StartDate,
                            EndDate = item.EndDate,
                            MonthTotal = item.MonthTotal,
                            ApplicationsId = item.Applications.Id,
                            Step = item.Step
                        };

                        payments.Add(model);
                    }
                }
            }

            return payments;

        }

        [HttpGet("{applicationsId}")]
        public async Task<ActionResult<List<PaymentsViewModel>>> GetPayments(int applicationsId)
        {
            List<PaymentsViewModel> paymentslist = new List<PaymentsViewModel>();
            if (applicationsId != 0)
            {
                paymentslist = await _paymentsRepository.GetPaymentsByApplicationId(applicationsId);
            }

            return paymentslist;
        }

        [HttpGet("GetCareerDevelopmentPayments/{applicationsId}")]
        public async Task<ActionResult<List<PaymentsViewModel>>> GetCareerDevelopmentPayments(int applicationsId)
        {
            List<PaymentsViewModel> paymentslist = new List<PaymentsViewModel>();
            if (applicationsId != 0)
            {
                paymentslist = await _paymentsRepository.GetCareerDevelopmentPaymentsByApplicationId(applicationsId);
            }

            return paymentslist;
        }

        [HttpGet("UpdateCareerDevelopmentPayments/{applicationsId}")]
        public async Task<ActionResult<List<PaymentsViewModel>>> UpdateCareerDevelopmentPayments(int applicationsId)
        {

            if (applicationsId != 0)
            {
                await _paymentsRepository.UpdateCareerDevelopmentPayments(applicationsId);
            }

            return Ok();
        }

        [HttpPost("UpdateImprovementOfStaffQualificationsPayments/{applicationsId}")]
        public async Task<ActionResult<List<PaymentsViewModel>>> UpdateImprovementOfStaffQualificationsPayments(int applicationsId)
        {

            if (applicationsId != 0)
            {
                await _paymentsRepository.UpdateImprovementOfStaffQualificationsPayments(applicationsId);
            }

            return Ok();
        }


        [HttpGet("DeletePayment/{PaymentId}")]
        public async Task<ActionResult> DeletePayment(int PaymentId)
        {
            if (PaymentId != 0)
            {
                var result = await _paymentsRepository.DeletePayment(PaymentId);
                return Ok(result);
            }

            return BadRequest();
        }

        [HttpPost("SaveImprovementOfStaffQualificationsPayment")]
        public async Task<IActionResult> SaveImprovementOfStaffQualificationsPayment([FromBody] PaymentsViewModel model)
        {
            if (model == null || model.ApplicationsId <= 0)
            {
                return BadRequest(new
                {
                    status = "Error",
                    message = "Invalid application id."
                });
            }

            var result = await _paymentsRepository.SaveImprovementOfStaffQualificationsPayment(model);

            if (result == null)
            {
                return BadRequest(new
                {
                    status = "Error",
                    message = "Could not save payment."
                });
            }

            return Ok(new
            {
                status = "Success",
                message = model.Id > 0
                    ? "Payment updated successfully."
                    : "Payment added successfully.",
                data = result
            });
        }

    }
}
