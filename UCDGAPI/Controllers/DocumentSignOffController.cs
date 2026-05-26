using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UDCG.Application.Common;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.Application.Interface;
using UDCG.Application.Feature.DocumentSignOff.Resources;
using UDCG.Application.Feature.PersistentSetting.Interface;
using UDCG.Application.Feature.Project;
using UDCG.Application.Feature.Roles.Resources;
using UDCG.Application.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DocumentSignOffController : ControllerBase
    {
        private readonly IDocumentSignOffRepository _documetSignOffRepository;
        private readonly IApplicationRepository _applicationRepository;
        private readonly IPersistentSettingsRepository _persistentSettingsRepository;
        private readonly IMapper _mapper;
        private readonly IDocumentRepository _docsRepo;
        private readonly IWorkFlowIntegration _workFlowIntegration;
        private readonly ApiWorkflowAPIModel _options;

        public DocumentSignOffController(IDocumentSignOffRepository documentSignOffRepository, IApplicationRepository applicationRepository, IPersistentSettingsRepository persistentSettingsRepository, IMapper mapper,
            IDocumentRepository docsRepo, IOptions<ApiWorkflowAPIModel> options, IWorkFlowIntegration workFlowIntegration)
        {
            _documetSignOffRepository = documentSignOffRepository;
            _applicationRepository = applicationRepository;
            _persistentSettingsRepository = persistentSettingsRepository;
            _mapper = mapper;
            _docsRepo = docsRepo;
            _workFlowIntegration = workFlowIntegration;
            _options = options.Value;
        }

        [HttpGet("GetMyApplicationsByReff/{reff}")]
        public async Task<ActionResult<ApplicationDetailsViewModel>> GetMyApplicationsByReff(string reff)
        {
            ReadUserViewModelResource readUserViewModel = new ReadUserViewModelResource();
            ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel();
            ReadDocumentSignOffViewModel readDocumentViewModel = new ReadDocumentSignOffViewModel();
            SearchProjectViewModel project = new SearchProjectViewModel();
            var calltoappliation = _documetSignOffRepository.GetMyApplicationsByReff(reff).GetAwaiter().GetResult();
            Applications application = calltoappliation.applications;
            UserStoreUser sia = calltoappliation.user;

            int applicantUserId = application.ApplicantUserStoreUserId != null ? (int)application.ApplicantUserStoreUserId : (int)application.Applicant.UserId;

            var isSigned = _documetSignOffRepository.IsSigned(reff, application.Id, applicantUserId);

            if (application != null)
            {
                ReadUserViewModelResource userViewModel = new ReadUserViewModelResource()
                {
                    FirstName = application.Applicant.FirstName,
                    Surname = application.Applicant.Surname,
                    Nationality = application.Applicant.Nationality,
                    IdPassportNumber = application.Applicant.IdPassportNumber,
                    DateOfBirth = application.Applicant.DateOfBirth,
                    EmailAddress = application.Applicant.EmailAddress,
                    AlternativeEmailAddress = application.Applicant.AlternativeEmailAddress,
                    CellPhoneNumber = application.Applicant.CellPhoneNumber,
                    TelephoneNumber = application.Applicant.TelephoneNumber,
                    IsProfileCompleted = application.Applicant.IsProfileCompleted,
                    Campus = application.Applicant.Campus,
                    Title = application.Applicant.Title,
                    StaffNumber = application.Applicant.StaffNumber,
                    Position = application.Applicant.Position,
                    IsAcademic = application.Applicant.IsAcademic,
                    Gender = application.Applicant.Gender,
                    Department = application.Applicant.Department,
                    Race = application.Applicant.Race,
                    Faculty = application.Applicant.Faculty,
                    HOD = application.Applicant.HOD,
                    HODStaffNUmber = application.Applicant.HODStaffNUmber,
                    UserId = application.Applicant.UserId,
                    Username = application.Applicant.Username,
                    OtherProgramme = application.Applicant.OtherProgramme,
                    OtherProgrammeName = application.Applicant.OtherProgrammeName,
                    OtherFundSource = application.Applicant.OtherFundSource,
                    OtherFundSourceName = application.Applicant.OtherFundSourceName,
                    ViceDean = application.Applicant.ViceDean,
                    ViceDeanStaffNUmber = application.Applicant.ViceDeanStaffNUmber,
                    ReferenceId = application.ReferenceId,
                    SiaUser = sia?.Title + "" + sia?.Name + " " + sia?.Surname

                };

                viewModel.ProjectName = project.Name;
                viewModel.Id = application.Id;
                viewModel.UserId = application.Applicant.UserId;
                viewModel.FundingCallDetailName = application.FundingCalls.FundingCallName;
                viewModel.FundingCallDetailsId = application.FundingCalls.Id;
                viewModel.ApplicationStatusId = application.ApplicationStatus.ApplicationStatusId;
                viewModel.FundingStartDate = application.FundingStartDate;
                viewModel.FundingEndDate = application.FundingEndDate;
                viewModel.StartDate = application.ApplicationStartDate;
                viewModel.EndDate = application.ApplicationEndDate;
                viewModel.ApplicantCategory = application.ApplicantCategory;
                viewModel.AppointmentCategory = application.AppointmentCategory;
                viewModel.LastSavedStep = application.LastSavedStep;
                viewModel.StudyingTowards = application.StudyingTowards;
                viewModel.FirstYearRegistration = application.FirstYearRegistration;
                viewModel.PlannedGraduationYear = application.PlannedGraduationYear;
                viewModel.Describe = application.Describe;
                viewModel.AppointmentDescribe = application.AppointmentDescribe;
                viewModel.FinancialMotivation = application.FinancialMotivation;
                //viewModel.ApplicantProgress         = application.ApplicantProgress;
                viewModel.OutputMeasure = application.OutputMeasure;
                viewModel.FacultyContibution = application.FacultyContibution;
                viewModel.DepartmentContribution = application.DepartmentContribution;
                viewModel.OtherFunding = application.OtherFunding;
                viewModel.ResearchFundsContribution = application.ResearchFundsContribution;
                viewModel.DHETFundsRequested = application.DHETFundsRequested;
                viewModel.TotalCost = application.TotalCost;
                viewModel.ReferenceNumber = application.ReferenceNumber;
                viewModel.UserDetails = userViewModel;
                viewModel.IsAcknowledge = isSigned;
                viewModel.ApprovedAmount = application.ApprovedAmount;
                viewModel.FundAdminApprovedAmount = application.FundAdminApprovedAmount;
                viewModel.FundAdminComment = application.FundAdminComment;
                viewModel.SIAComment = application.SIAComment;
                viewModel.LastModifiedDate = application.LastModifiedDate;
                viewModel.ReferenceId = application.ReferenceId;
                return viewModel;
            }
            return null;
        }

        [HttpPost("AddDocuymentSignOff")]
        public async Task<ActionResult<ReadDocumentSignOffViewModel>> AddDocuymentSignOff(DocumentSignOffsVM model)
        {
            DocumentSignOffs application = await _documetSignOffRepository.GetConfirmationSignature(model.ReferenceNumber, model.UserRoleName, model.UserId, model.ApplicationId);
            if (application == null)
            {
                var res = await _documetSignOffRepository.AddDocumentSignOff(model.ToReadDocumentSignOff());
                var applicattions = _mapper.Map<ReadDocumentSignOffViewModel>(res);

                return applicattions;
            }
            else
            {
                return null;
            }
        }

        [HttpGet("GetConfirmationSignature")]
        public async Task<ActionResult<DocumentSignOffs>> GetConfirmationSignature(string reff, string Role, int UserId, int Id)
        {
            DocumentSignOffs application = await _documetSignOffRepository.GetConfirmationSignature(reff, Role, UserId, Id);
            return application;
        }
    }
}