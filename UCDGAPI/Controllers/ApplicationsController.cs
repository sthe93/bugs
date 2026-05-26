using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UCDG.Persistence;
using UCDG.Persistence.Enums;
using UDCG.Application.Common;
using UDCG.Application.Common.Constants;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.Application.Interface;
using UDCG.Application.Feature.Application.Resources;
using UDCG.Application.Feature.ApplicationsAdmin.Interface;
using UDCG.Application.Feature.Emails.Interface;
using UDCG.Application.Feature.PersistentSetting.Interface;
using UDCG.Application.Feature.ProgressReport.Interface;
using UDCG.Application.Feature.Roles.Resources;
using UDCG.Application.Feature.WorkFlow.Resources;
using UDCG.Application.Interface;
using static System.Net.Mime.MediaTypeNames;

namespace UCDGAPI.Controllers
{
    //[Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ApplicationsController : ControllerBase
    {

        private readonly IApplicationRepository _applicationRepository;
        private readonly IPersistentSettingsRepository _persistentSettingsRepository;
        private readonly IMapper _mapper;
        private readonly IDocumentRepository _docsRepo;
        private readonly IWorkFlowIntegration _workFlowIntegration;
        private readonly IWorkFlowIntegrationService _workFlowIntegrationService;
        private readonly IDocumentSignOffRepository _documentSignOffRepository;
        private readonly IProgressReportRepository _progressReportRepository;
        private readonly IUserService _userService;
        private readonly ApiWorkflowAPIModel _options;
        private readonly IUserStoreUserRepository _userStoreUserRepository;
        private readonly IEmailSentRepository _emailSentRepository;
        private readonly INotificationService _notificationService;
        private readonly ApiInfoModel _apiInfo;
        private readonly UCDGDbContext _context;
        private readonly UserStoreDbContext _userStore;
        private readonly IApproverRefreshService _refresh;


        public ApplicationsController(IApplicationRepository applicationRepository, IPersistentSettingsRepository persistentSettingsRepository,
            IMapper mapper, IProgressReportRepository progressReportRepository, IDocumentRepository docsRepo, IOptions<ApiWorkflowAPIModel> options,
            IWorkFlowIntegration workFlowIntegration, IWorkFlowIntegrationService workFlowIntegrationService, IDocumentSignOffRepository documentSignOffRepository,
            IUserService userService, IUserStoreUserRepository userStoreUserRepository, IEmailSentRepository emailSentRepository,
    INotificationService notificationService, IOptions<ApiInfoModel> apiInfo, UCDGDbContext context, UserStoreDbContext userStore,
    IApproverRefreshService refreshService)
        {
            _applicationRepository = applicationRepository;
            _persistentSettingsRepository = persistentSettingsRepository;
            _mapper = mapper;
            _docsRepo = docsRepo;
            _workFlowIntegration = workFlowIntegration;
            _workFlowIntegrationService = workFlowIntegrationService;
            _documentSignOffRepository = documentSignOffRepository;
            _options = options.Value;
            _progressReportRepository = progressReportRepository;
            _userService = userService;
            _userStoreUserRepository = userStoreUserRepository;
            _emailSentRepository = emailSentRepository;
            _notificationService = notificationService;
            _apiInfo = apiInfo.Value;
            _context = context;           // Add this
            _userStore = userStore;
            _refresh = refreshService;
        }


        //[HttpGet("UpdateWorkflowRefId")]

        //public async Task UpdateWorkflowRefId()
        //{
        //    _applicationRepository.UpdateWorkFlowRefId();
        //}

        [HttpGet("GetMyApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetMyApplications(int userId)
        {
            var myApplications = new List<ReadApplicationResource>();
            try
            {

                var results = await _applicationRepository.GetMyApplications(userId);
                myApplications = _mapper.Map<List<ReadApplicationResource>>(results);
                foreach (var appliction in myApplications)
                {
                    appliction.NumberOfDocuments = _docsRepo.GetApplicationsDocumentsCountById(appliction.Id).Result;
                    appliction.IsAcknowledge = _documentSignOffRepository.IsSigned(appliction.ReferenceNumber, appliction.Id, userId);
                    appliction.ProgressReportComplete = _progressReportRepository.GetReportStatus(appliction.Id).Result;
                    appliction.ViewProgressReportComment = _progressReportRepository.GetViewReportStatus(appliction.Id).Result;
                    appliction.DHETFundsRequested = appliction.DHETFundsRequested == null ? "0.00" : appliction.DHETFundsRequested;
                    appliction.OtherFunding ??= "0.00";

                    var reportDetailsViewModel = _progressReportRepository.GetProgressReportByApplicationId(appliction.Id).Result;

                    if (reportDetailsViewModel != null)
                    {
                        appliction.ReportId = reportDetailsViewModel.Id;
                    }


                }
            }
            catch (Exception)
            {

                return myApplications;
            }
            return myApplications;
        }


        [HttpGet("GetMyPreviousApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetMyPreviousApplications(int userId)
        {
            var myApplications = new List<ReadApplicationResource>();
            try
            {
                var results = await _applicationRepository.GetMyPreviousApplications(userId);
                myApplications = _mapper.Map<List<ReadApplicationResource>>(results);
                foreach (var appliction in myApplications)
                {
                    appliction.NumberOfDocuments = _docsRepo.GetApplicationsDocumentsCountById(appliction.Id).Result;
                    appliction.IsAcknowledge = _documentSignOffRepository.IsSigned(appliction.ReferenceNumber, appliction.Id, userId);
                    appliction.ProgressReportComplete = _progressReportRepository.GetReportStatus(appliction.Id).Result;
                    appliction.ViewProgressReportComment = _progressReportRepository.GetViewReportStatus(appliction.Id).Result;
                    appliction.DHETFundsRequested = appliction.DHETFundsRequested == null ? "0.00" : appliction.DHETFundsRequested;
                    appliction.OtherFunding ??= "0.00";

                    var reportDetailsViewModel = _progressReportRepository.GetProgressReportByApplicationId(appliction.Id).Result;

                    if (reportDetailsViewModel != null)
                    {
                        appliction.ReportId = reportDetailsViewModel.Id;
                    }
                }
            }
            catch (Exception)
            {

                return myApplications;
            }
            return myApplications;
        }






        [HttpGet("GetTemporaryApproverApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetTemporaryApproverApplications(int userId)
        {
            var myApplications = new List<ReadApplicationResource>();
            try
            {
                var roleApprovedAs = await _applicationRepository.GetApprovedAs(userId);
                var results = await _applicationRepository.GetTemporaryApproverApplications(userId);
                myApplications = _mapper.Map<List<ReadApplicationResource>>(results);
                foreach (var application in myApplications)
                {
                    application.NumberOfDocuments = _docsRepo.GetApplicationsDocumentsCountById(application.Id).Result;
                    application.IsAcknowledge = _documentSignOffRepository.IsSigned(application.ReferenceNumber, application.Id, userId);
                    application.ApprovedAs = roleApprovedAs;
                }
            }
            catch (Exception)
            {
                return myApplications;
            }
            return myApplications;
        }

        [HttpGet("GetInProgressApplications")]
        public async Task<List<TemporaryApproverViewModel>> GetInProgressApplications()
        {
            List<TemporaryApproverViewModel> model = new List<TemporaryApproverViewModel>();

            try
            {

                List<Applications> results = await _applicationRepository.GetInProgressApplications();

                foreach (var item in results)
                {
                    TemporaryApproverViewModel viewModel = new TemporaryApproverViewModel
                    {
                        ApplicationId = item.Id,
                        ReferenceNumber = item.ReferenceNumber
                    };

                    model.Add(viewModel);
                }

                return model;


            }
            catch (Exception)
            {
                return model;
            }

        }

        [HttpGet("GetHODApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetHODApplications(int userId)
        {
            var HODApplications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetHodApplications(userId);
                HODApplications = _mapper.Map<List<ReadApplicationResource>>(results);
                foreach (var application in HODApplications)
                {
                    application.NumberOfDocuments = _docsRepo.GetApplicationsDocumentsCountById(application.Id).Result;
                }
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return HODApplications;
        }

        [HttpGet("GetHODProcessedApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetHODProcessedApplications(int userId)
        {
            var HODApplications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetHodProcessedApplications(userId);
                HODApplications = _mapper.Map<List<ReadApplicationResource>>(results);
                foreach (var application in HODApplications)
                {
                    application.NumberOfDocuments = _docsRepo.GetApplicationsDocumentsCountById(application.Id).Result;
                }
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return HODApplications;
        }

        [HttpGet("GetViceDeanMyApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetViceDeanMyApplications(int userId)
        {
            var HODApplications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetViceDeanMyApplications(userId);
                HODApplications = _mapper.Map<List<ReadApplicationResource>>(results);
                foreach (var application in HODApplications)
                {
                    application.NumberOfDocuments = _docsRepo.GetApplicationsDocumentsCountById(application.Id).Result;
                }
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return HODApplications;
        }

        [HttpGet("GetViceDeanProcessedApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetViceDeanProcessedApplications(int userId)
        {
            var HODApplications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetViceDeanProcessedApplications(userId);
                HODApplications = _mapper.Map<List<ReadApplicationResource>>(results);
                foreach (var application in HODApplications)
                {
                    application.NumberOfDocuments = _docsRepo.GetApplicationsDocumentsCountById(application.Id).Result;
                }
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return HODApplications;
        }


        private int GetNumberOfApplicationDocuments(int applicationId)
        {
            var res = _docsRepo.GetDocumentsByApplicationId(applicationId).Result;
            if (res == null)
                return 0;

            return res.Count;
        }
        [HttpPost]
        public async Task<ActionResult<ApplicationDetailsViewModel>> PostApplications(ApplicationDetailsViewModel application)
        {


            try
            {


                var viewModel = new ApplicationDetailsViewModel();

                //Assign Ref Number here
                if (application.LastSavedStep.ToLower().Trim() == ApplicationStepsEnum.FinalStep.GetDescription().ToLower().Trim() && string.IsNullOrEmpty(application.ReferenceNumber))
                {
                    var applicationDetails = await _applicationRepository.GetApplicationsById(application.Id);

                    if (string.IsNullOrEmpty(applicationDetails.ReferenceNumber))
                    {
                        application.ReferenceNumber = await _persistentSettingsRepository.GetReferenceNumber();
                    }
                    else
                    {
                        application.ReferenceNumber = applicationDetails.ReferenceNumber.Trim();

                    }

                }

                if (application.Id != 0)
                {
                    Applications applicationDetails = await _applicationRepository.Update(application);

                    if (applicationDetails != null)
                    {
                        var supportRequiredlist = new List<string>();
                        supportRequiredlist.Add(applicationDetails.SupportRequired);
                        var supportRequiredItems = supportRequiredlist.ToArray();

                        var appointmentOptionlist = new List<string>();
                        appointmentOptionlist.Add(applicationDetails.AppointmentOption);
                        var appointmentOptionItems = appointmentOptionlist.ToArray();

                        var financialSupportlist = new List<string>();
                        financialSupportlist.Add(applicationDetails.FinancialSupport);
                        var financialSupportItems = financialSupportlist.ToArray();

                        var careerfinancialSupportlist = new List<string>();
                        careerfinancialSupportlist.Add(applicationDetails.CareerFinancialSupport);
                        var careerfinancialSupportItems = careerfinancialSupportlist.ToArray();

                        var careerTeachingRelieflist = new List<string>();
                        careerTeachingRelieflist.Add(applicationDetails.CareerTeachingRelief);
                        var careerTeachingRelieflistItems = careerTeachingRelieflist.ToArray();

                        viewModel.Id = application.Id;
                        viewModel.UserId = applicationDetails.Applicant.UserId;
                        viewModel.FundingCallDetailsId = applicationDetails.FundingCalls.Id;
                        viewModel.ApplicationStatusId = applicationDetails.ApplicationStatus.ApplicationStatusId;
                        viewModel.FundingStartDate = applicationDetails.FundingStartDate;
                        viewModel.FundingEndDate = applicationDetails.FundingEndDate;
                        viewModel.CostCentreName = applicationDetails.CostCentreName;
                        viewModel.CostCentreNumber = applicationDetails.CostCentreNumber;
                        viewModel.PreviousFundingYear = applicationDetails.PreviousFundingYear;
                        viewModel.PreviousFundingAmount = applicationDetails.PreviousFundingAmount;
                        viewModel.PreviousFundingOutcome = applicationDetails.PreviousFundingOutcome;
                        viewModel.StartDate = applicationDetails.ApplicationStartDate;
                        viewModel.EndDate = applicationDetails.ApplicationEndDate;
                        viewModel.ApplicantCategory = applicationDetails.ApplicantCategory;
                        viewModel.AppointmentCategory = applicationDetails.AppointmentCategory;
                        viewModel.LastSavedStep = applicationDetails.LastSavedStep;
                        viewModel.StudyingTowards = applicationDetails.StudyingTowards;
                        viewModel.FirstYearRegistration = applicationDetails.FirstYearRegistration;
                        viewModel.PlannedGraduationYear = applicationDetails.PlannedGraduationYear;
                        viewModel.Describe = applicationDetails.Describe;
                        viewModel.AppointmentDescribe = applicationDetails.AppointmentDescribe;
                        viewModel.SupportRequired = supportRequiredItems;
                        viewModel.AppointmentOption = appointmentOptionItems;
                        viewModel.FinancialSupport = financialSupportItems;
                        viewModel.FinancialMotivation = applicationDetails.FinancialMotivation;
                        viewModel.ApplicantProgress = applicationDetails.ApplicantProgress;
                        viewModel.OutputMeasure = applicationDetails.OutputMeasure;
                        viewModel.FacultyContibution = applicationDetails.FacultyContibution;
                        viewModel.DepartmentContribution = applicationDetails.DepartmentContribution;
                        viewModel.ResearchFundsContribution = applicationDetails.ResearchFundsContribution;
                        viewModel.DHETFundsRequested = applicationDetails.DHETFundsRequested;
                        viewModel.OtherFunding = applicationDetails.OtherFunding;
                        viewModel.TotalCost = applicationDetails.TotalCost;
                        viewModel.CareerTeachingRelief = careerTeachingRelieflistItems;
                        viewModel.CareerFinancialSupport = careerfinancialSupportItems;
                        viewModel.ReferenceNumber = applicationDetails.ReferenceNumber;

                    }
                }
                else
                {
                    Applications result = await _applicationRepository.Add(application);

                    // Applications result = await _applicationRepository.AddNewApplicationV2(application);
                    viewModel.Id = result.Id;
                    viewModel.UserId = result.Applicant.UserId;
                    viewModel.FundingCallDetailsId = result.FundingCalls.Id;
                    viewModel.ApplicationStatusId = result.ApplicationStatus.ApplicationStatusId;
                    viewModel.LastSavedStep = result.LastSavedStep;
                    viewModel.FundingStartDate = result.FundingStartDate;
                    viewModel.ApplicantCategory = result.ApplicantCategory;
                    viewModel.AppointmentCategory = result.AppointmentCategory;
                    viewModel.FundingEndDate = result.FundingEndDate;
                    viewModel.CostCentreName = result.CostCentreName;
                    viewModel.CostCentreNumber = result.CostCentreNumber;
                    viewModel.PreviousFundingYear = result.PreviousFundingYear;
                    viewModel.PreviousFundingAmount = result.PreviousFundingAmount;
                    viewModel.PreviousFundingOutcome = result.PreviousFundingOutcome;

                }

                if (viewModel.ApplicationStatusId == (int)ApplicationStatusEnum.PendingApproval)
                {

                }

                return viewModel;
            }
            catch (Exception ex)
            {
                throw new NotImplementedException(ex.ToString());
            }
        }

        [HttpPost("SearchApplications")]
        public async Task<ActionResult<ApplicationDetailsViewModel>> GetIncompleteApplicationByFundingIdUserId(SearchApplicationViewModel search)
        {
            ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel();

            //Applications application = await _applicationRepository.GetIncompleteApplicationByFundingIdUserId(search.FundingCallId, search.UserId);
            var staffNumber = User.FindFirst("staffNumber")?.Value?.Trim();
            var username = User.Identity?.Name;
            Applications application = await _applicationRepository.GetIncompleteApplicationByFundingIdUserAsync(search.FundingCallId, search.UserId, username, staffNumber);


            if (application != null)
            {
                List<string> supportRequiredlist = new List<string>();
                supportRequiredlist.Add(application.SupportRequired);
                string[] supportRequiredItems = supportRequiredlist.ToArray();

                List<string> appointmentOptionlist = new List<string>();
                appointmentOptionlist.Add(application.AppointmentOption);
                string[] appointmentOptionItems = appointmentOptionlist.ToArray();

                List<string> financialSupportList = new List<string>();
                financialSupportList.Add(application.FinancialSupport);
                string[] financialSupportItems = financialSupportList.ToArray();

                var careerFinancialSupportList = new List<string>();
                careerFinancialSupportList.Add(application.CareerFinancialSupport);
                string[] careerFinancialSupportItems = careerFinancialSupportList.ToArray();

                List<string> careerTeachingRelieflist = new List<string>();
                careerTeachingRelieflist.Add(application.CareerTeachingRelief);
                string[] careerTeachingRelieflistItems = careerTeachingRelieflist.ToArray();

                viewModel.Id = application.Id;
                viewModel.UserId = application.UserId ?? 0;
                viewModel.FundingCallDetailsId = application.FundingCalls.Id;
                viewModel.ApplicationStatusId = application.ApplicationStatus.ApplicationStatusId;
                viewModel.FundingStartDate = application.FundingStartDate;
                viewModel.FundingEndDate = application.FundingEndDate;
                viewModel.CostCentreName = application.CostCentreName;
                viewModel.CostCentreNumber = application.CostCentreNumber;
                viewModel.PreviousFundingYear = application.PreviousFundingYear;
                viewModel.PreviousFundingAmount = application.PreviousFundingAmount;
                viewModel.PreviousFundingOutcome = application.PreviousFundingOutcome;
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
                viewModel.SupportRequired = supportRequiredItems;
                viewModel.AppointmentOption = appointmentOptionItems;
                viewModel.FinancialSupport = financialSupportItems;
                viewModel.CareerFinancialSupport = careerFinancialSupportItems;
                viewModel.CareerTeachingRelief = careerTeachingRelieflistItems;
                viewModel.FinancialMotivation = application.FinancialMotivation;
                viewModel.ApplicantProgress = application.ApplicantProgress;
                viewModel.OutputMeasure = application.OutputMeasure;
                viewModel.FacultyContibution = application.FacultyContibution;
                viewModel.DepartmentContribution = application.DepartmentContribution;
                viewModel.OtherFunding = application.OtherFunding;
                viewModel.ResearchFundsContribution = application.ResearchFundsContribution;
                viewModel.DHETFundsRequested = application.DHETFundsRequested;
                viewModel.TotalCost = application.TotalCost;
                viewModel.ReferenceNumber = application.ReferenceNumber;
                viewModel.FieldOfStudy = application.FieldOfStudy;
                viewModel.TitleOfThesis = application.TitleOfThesis;
                viewModel.AccomCheapestExplanation = application.AccomCheapestExplanation;
                viewModel.AccomChooseCheapest = application.AccomChooseCheapest;
                viewModel.FlightsCheapestExplanation = application.FlightsCheapestExplanation;
                viewModel.FlightsChooseCheapest = application.FlightsChooseCheapest;
                viewModel.OtherFundingSource = application.OtherFundingSource;

                return viewModel;
            }

            return null;
        }

        [HttpGet("SearchIncompleteApplications/{userId}")]
        public async Task<ActionResult<IEnumerable<ApplicationDetailsViewModel>>> GetIncompleteApplicationByUserName(int userId)
        {
            List<Applications> application = await _applicationRepository.GetIncompleteApplicationsByUserName(userId);

            List<ApplicationDetailsViewModel> applicationsViewModel = new List<ApplicationDetailsViewModel>();

            foreach (var model in application)
            {
                ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel
                {
                    Id = model.Id,
                    UserId = model.Applicant.UserId,
                    FundingCallDetailsId = model.FundingCalls.Id,
                    ApplicationStatusId = model.ApplicationStatus.ApplicationStatusId,
                    FundingStartDate = model.FundingStartDate,
                    FundingEndDate = model.FundingEndDate,
                    CostCentreName = model.CostCentreName,
                    CostCentreNumber = model.CostCentreNumber,
                    PreviousFundingYear = model.PreviousFundingYear,
                    PreviousFundingAmount = model.PreviousFundingAmount,
                    PreviousFundingOutcome = model.PreviousFundingOutcome,
                    StartDate = model.ApplicationStartDate,
                    EndDate = model.ApplicationEndDate,
                    ApplicantCategory = model.ApplicantCategory,
                    AppointmentCategory = model.AppointmentCategory,
                    LastSavedStep = model.LastSavedStep
                };

                applicationsViewModel.Add(viewModel);
            }

            return applicationsViewModel;
        }

        [HttpGet("GetAllApplicationsByUserId/{userId}")]
        public async Task<ActionResult<IEnumerable<ApplicationDetailsViewModel>>> GetAllApplicationsByUserId(int userId)
        {
            List<Applications> application = await _applicationRepository.GetAllApplicationsByUserId(userId);

            List<ApplicationDetailsViewModel> applicationsViewModel = new List<ApplicationDetailsViewModel>();

            foreach (var model in application)
            {
                ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel
                {
                    Id = model.Id,
                    UserId = model.Applicant.UserId,
                    FundingCallDetailsId = model.FundingCalls.Id,
                    ApplicationStatusId = model.ApplicationStatus.ApplicationStatusId,
                    FundingStartDate = model.FundingStartDate,
                    FundingEndDate = model.FundingEndDate,
                    CostCentreName = model.CostCentreName,
                    CostCentreNumber = model.CostCentreNumber,
                    PreviousFundingYear = model.PreviousFundingYear,
                    PreviousFundingAmount = model.PreviousFundingAmount,
                    PreviousFundingOutcome = model.PreviousFundingOutcome,
                    StartDate = model.ApplicationStartDate,
                    EndDate = model.ApplicationEndDate,
                    ApplicantCategory = model.ApplicantCategory,
                    AppointmentCategory = model.AppointmentCategory,
                    LastSavedStep = model.LastSavedStep
                };

                applicationsViewModel.Add(viewModel);
            }
            return applicationsViewModel;
        }

        [HttpPost("SearchCompleteApplications")]
        public async Task<ActionResult<ApplicationDetailsViewModel>> GetCompleteApplicationByFundingIdUserId(SearchApplicationViewModel search)
        {
            ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel();

            Applications application = await _applicationRepository.GetCompleteApplicationByFundingIdUserId(search.FundingCallId, search.UserId);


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
                    ReferenceId = application.ReferenceId

                };

                List<string> supportRequiredlist = new List<string>();
                supportRequiredlist.Add(application.SupportRequired);
                string[] supportRequiredItems = supportRequiredlist.ToArray();

                List<string> appointmentOptionlist = new List<string>();
                appointmentOptionlist.Add(application.AppointmentOption);
                string[] appointmentOptionItems = appointmentOptionlist.ToArray();

                List<string> financialSupportlist = new List<string>();
                financialSupportlist.Add(application.FinancialSupport);
                string[] financialSupportItems = financialSupportlist.ToArray();

                List<string> careerfinancialSupportlist = new List<string>();
                careerfinancialSupportlist.Add(application.CareerFinancialSupport);
                string[] careerfinancialSupportItems = careerfinancialSupportlist.ToArray();

                List<string> careerTeachingRelieflist = new List<string>();
                careerTeachingRelieflist.Add(application.CareerTeachingRelief);
                string[] careerTeachingRelieflistItems = careerTeachingRelieflist.ToArray();

                viewModel.Id = application.Id;
                viewModel.UserId = application.Applicant.UserId;
                viewModel.FundingCallDetailsId = application.FundingCalls.Id;
                viewModel.ApplicationStatusId = application.ApplicationStatus.ApplicationStatusId;
                viewModel.FundingStartDate = application.FundingStartDate;
                viewModel.FundingEndDate = application.FundingEndDate;
                viewModel.CostCentreName = application.CostCentreName;
                viewModel.CostCentreNumber = application.CostCentreNumber;
                viewModel.PreviousFundingYear = application.PreviousFundingYear;
                viewModel.PreviousFundingAmount = application.PreviousFundingAmount;
                viewModel.PreviousFundingOutcome = application.PreviousFundingOutcome;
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
                viewModel.SupportRequired = supportRequiredItems;
                viewModel.AppointmentOption = appointmentOptionItems;
                viewModel.FinancialSupport = financialSupportItems;
                viewModel.CareerFinancialSupport = careerfinancialSupportItems;
                viewModel.CareerTeachingRelief = careerTeachingRelieflistItems;
                viewModel.FinancialMotivation = application.FinancialMotivation;
                viewModel.ApplicantProgress = application.ApplicantProgress;
                viewModel.OutputMeasure = application.OutputMeasure;
                viewModel.FacultyContibution = application.FacultyContibution;
                viewModel.DepartmentContribution = application.DepartmentContribution;
                viewModel.OtherFunding = application.OtherFunding;
                viewModel.ResearchFundsContribution = application.ResearchFundsContribution;
                viewModel.DHETFundsRequested = application.DHETFundsRequested;
                viewModel.TotalCost = application.TotalCost;
                viewModel.ReferenceNumber = application.ReferenceNumber;
                viewModel.ApprovedAmount = application.ApprovedAmount;
                viewModel.FundAdminApprovedAmount = application.FundAdminApprovedAmount;
                viewModel.FundAdminComment = application.FundAdminComment;
                viewModel.SIAComment = application.SIAComment;
                viewModel.UserDetails = userViewModel;

                return viewModel;
            }

            return null;
        }


        [HttpPost("SearchCompleteApplicationsV2")]
        public async Task<ActionResult<ApplicationDetailsViewModel>> GetCompleteApplicationByFundingIdUsername(SearchApplicationViewModel search)
        {
            ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel();

            Applications application = await _applicationRepository.GetCompleteApplicationByFundingIdUsername(search.FundingCallId, search.Username);
            var user = _userService.GetUserByUsername(search.Username);

            if (application != null)
            {
                ReadUserViewModelResource userViewModel = new ReadUserViewModelResource()
                {
                    FirstName = user.Name,
                    Surname = user.Surname,
                    Nationality = user.Nationality,
                    IdPassportNumber = user.IdNumber,
                    DateOfBirth = user.DateOfBirth ?? new DateTime(),
                    EmailAddress = user.Email,
                    AlternativeEmailAddress = user.AlternativeEmailAddress,
                    CellPhoneNumber = user.CellPhone,
                    TelephoneNumber = user.OfficeContact,
                    IsProfileCompleted = user.IsProfileCompleted ?? false,
                    Campus = user.Campus,
                    Title = user.Title,
                    StaffNumber = user.HrpostNumber,
                    Position = user.Position,
                    IsAcademic = user.IsAcademic ?? false,
                    Gender = user.Gender,
                    Department = user.Department,
                    Race = user.Race,
                    Faculty = user.FacultyDivision,
                    HOD = user.LineManagerName + " " + user.LineManagerSurname,
                    HODStaffNUmber = user.LineManagerStaffNumber,
                    UserId = application.ApplicantUserStoreUserId ?? application.UserId ?? user.UserId,
                    Username = user.Username,
                    //OtherProgramme = application.User.OtherProgramme, // missing
                    //OtherProgrammeName = application.User.OtherProgrammeName, // missing
                    //OtherFundSource = application.User.OtherFundSource,  // missing
                    //OtherFundSourceName = application.User.OtherFundSourceName, // missing
                    ViceDean = user.ViceDean,
                    ViceDeanStaffNUmber = user.ViceDeanStaffNumber,
                    ReferenceId = application.ReferenceId

                };

                List<string> supportRequiredlist = new List<string>();
                supportRequiredlist.Add(application.SupportRequired);
                string[] supportRequiredItems = supportRequiredlist.ToArray();

                List<string> appointmentOptionlist = new List<string>();
                appointmentOptionlist.Add(application.AppointmentOption);
                string[] appointmentOptionItems = appointmentOptionlist.ToArray();

                List<string> financialSupportlist = new List<string>();
                financialSupportlist.Add(application.FinancialSupport);
                string[] financialSupportItems = financialSupportlist.ToArray();

                List<string> careerfinancialSupportlist = new List<string>();
                careerfinancialSupportlist.Add(application.CareerFinancialSupport);
                string[] careerfinancialSupportItems = careerfinancialSupportlist.ToArray();

                List<string> careerTeachingRelieflist = new List<string>();
                careerTeachingRelieflist.Add(application.CareerTeachingRelief);
                string[] careerTeachingRelieflistItems = careerTeachingRelieflist.ToArray();

                viewModel.Id = application.Id;
                viewModel.UserId = user.UserId;
                viewModel.FundingCallDetailsId = application.FundingCalls.Id;
                viewModel.ApplicationStatusId = application.ApplicationStatus.ApplicationStatusId;
                viewModel.FundingStartDate = application.FundingStartDate;
                viewModel.FundingEndDate = application.FundingEndDate;
                viewModel.CostCentreName = application.CostCentreName;
                viewModel.CostCentreNumber = application.CostCentreNumber;
                viewModel.PreviousFundingYear = application.PreviousFundingYear;
                viewModel.PreviousFundingAmount = application.PreviousFundingAmount;
                viewModel.PreviousFundingOutcome = application.PreviousFundingOutcome;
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
                viewModel.SupportRequired = supportRequiredItems;
                viewModel.AppointmentOption = appointmentOptionItems;
                viewModel.FinancialSupport = financialSupportItems;
                viewModel.CareerFinancialSupport = careerfinancialSupportItems;
                viewModel.CareerTeachingRelief = careerTeachingRelieflistItems;
                viewModel.FinancialMotivation = application.FinancialMotivation;
                viewModel.ApplicantProgress = application.ApplicantProgress;
                viewModel.OutputMeasure = application.OutputMeasure;
                viewModel.FacultyContibution = application.FacultyContibution;
                viewModel.DepartmentContribution = application.DepartmentContribution;
                viewModel.OtherFunding = application.OtherFunding;
                viewModel.ResearchFundsContribution = application.ResearchFundsContribution;
                viewModel.DHETFundsRequested = application.DHETFundsRequested;
                viewModel.TotalCost = application.TotalCost;
                viewModel.ReferenceNumber = application.ReferenceNumber;
                viewModel.ApprovedAmount = application.ApprovedAmount;
                viewModel.FundAdminApprovedAmount = application.FundAdminApprovedAmount;
                viewModel.FundAdminComment = application.FundAdminComment;
                viewModel.SIAComment = application.SIAComment;
                viewModel.UserDetails = userViewModel;

                return viewModel;
            }

            return null;
        }

        [HttpGet("DownloadCompleteApplications/{applicationId}")]
        public async Task<ActionResult<ApplicationDetailsViewModel>> DownloadCompleteApplications(int ApplicationId)
        {
            ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel();

            var application = await _applicationRepository.DownloadCompleteApplications(ApplicationId);

            if (application == null)
                return NotFound();

            ReadUserViewModelResource userViewModel;

            if (application.ApplicantUserStoreUserId.HasValue)
            {
                var user = await _userStore.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.UserId == application.ApplicantUserStoreUserId.Value);

                if (user == null)
                    return NotFound("Applicant not found in UserStore.");

                userViewModel = new ReadUserViewModelResource
                {
                    FirstName = user.Name,
                    Surname = user.Surname,
                    Nationality = user.Nationality,
                    IdPassportNumber = user.IdNumber,
                    DateOfBirth = user.DateOfBirth.HasValue ? user.DateOfBirth.Value : default,
                    EmailAddress = user.Email,
                    AlternativeEmailAddress = user.AlternativeEmailAddress,
                    CellPhoneNumber = user.CellPhone,
                    TelephoneNumber = user.OfficeContact,
                    IsProfileCompleted = user.IsProfileCompleted.HasValue ? user.IsProfileCompleted.Value : false,
                    Campus = user.Campus,
                    Title = user.Title,
                    StaffNumber = user.HRPostNumber,
                    Position = user.Position,
                    IsAcademic = user.IsAcademic.HasValue ? user.IsAcademic.Value : false,
                    Gender = user.Gender,
                    Department = user.Department,
                    Race = user.Race,
                    Faculty = user.FacultyDivision,
                    HOD = string.Join(" ", new[] { user.LineManagerName, user.LineManagerSurname }.Where(x => !string.IsNullOrWhiteSpace(x))).Trim(),
                    HODStaffNUmber = user.LineManagerStaffNumber,
                    UserId = user.UserId,
                    Username = user.Username,
                    OtherProgramme = false,
                    OtherProgrammeName = null,
                    OtherFundSource = false,
                    OtherFundSourceName = null,
                    ViceDean = user.ViceDean,
                    ViceDeanStaffNUmber = user.ViceDeanStaffNumber,
                    ReferenceId = application.ReferenceId
                };
            }
            else
            {
                var user = await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.UserId == application.UserId);

                if (user == null)
                    return NotFound("Applicant not found in UCDG Users.");
                userViewModel = new ReadUserViewModelResource
                {

                    FirstName = application.UserStoreUser != null ? application.UserStoreUser.Name : application.Applicant.FirstName,
                    Surname = application.UserStoreUser != null ? application.UserStoreUser.Surname : application.Applicant.Surname,
                    Nationality = application.UserStoreUser != null ? application.UserStoreUser.Nationality : application.Applicant.Nationality,
                    IdPassportNumber = application.UserStoreUser != null ? application.UserStoreUser.IdNumber : application.Applicant.IdPassportNumber,
                    DateOfBirth = application.UserStoreUser != null ? (DateTime)application.UserStoreUser.DateOfBirth : application.Applicant.DateOfBirth,
                    EmailAddress = application.UserStoreUser != null ? application.UserStoreUser.Email : application.Applicant.EmailAddress,
                    AlternativeEmailAddress = application.UserStoreUser != null ? application.UserStoreUser.AlternativeEmailAddress : application.Applicant.AlternativeEmailAddress,
                    CellPhoneNumber = application.UserStoreUser != null ? application.UserStoreUser.CellPhone : application.Applicant.CellPhoneNumber,
                    TelephoneNumber = application.UserStoreUser != null ? application.UserStoreUser.OfficeContact : application.Applicant.TelephoneNumber,
                    IsProfileCompleted = application.UserStoreUser != null ? (bool)application.UserStoreUser.IsProfileCompleted : application.Applicant.IsProfileCompleted,
                    Campus = application.UserStoreUser != null ? application.UserStoreUser.Campus : application.Applicant.Campus,
                    Title = application.UserStoreUser != null ? application.UserStoreUser.Title : application.Applicant.Title,
                    StaffNumber = application.UserStoreUser != null ? application.UserStoreUser.HRPostNumber : application.Applicant.StaffNumber,
                    Position = application.UserStoreUser != null ? application.UserStoreUser.Position : application.Applicant.Position,
                    IsAcademic = application.UserStoreUser != null ? (bool)application.UserStoreUser.IsAcademic : application.Applicant.IsAcademic,
                    Gender = application.UserStoreUser != null ? application.UserStoreUser.Gender : application.Applicant.Gender,
                    Department = application.UserStoreUser != null ? application.UserStoreUser.Department : application.Applicant.Department,
                    Race = application.UserStoreUser != null ? application.UserStoreUser.Race : application.Applicant.Race,
                    Faculty = application.UserStoreUser != null ? application.UserStoreUser.FacultyDivision : application.Applicant.Faculty,
                    HOD = application.UserStoreUser != null ? application.UserStoreUser.LineManagerName : application.Applicant.HOD,
                    HODStaffNUmber = application.UserStoreUser != null ? application.UserStoreUser.LineManagerStaffNumber : application.Applicant.HODStaffNUmber,
                    UserId = application.UserStoreUser != null ? application.UserStoreUser.UserId : application.Applicant.UserId,
                    Username = application.UserStoreUser != null ? application.UserStoreUser.Username : application.Applicant.Username,
                    OtherProgramme = application.UserStoreUser != null ? false : application.Applicant.OtherProgramme,
                    OtherProgrammeName = application.UserStoreUser != null ? "" : application.Applicant.OtherProgrammeName,
                    OtherFundSource = application.UserStoreUser != null ? false : application.Applicant.OtherFundSource,
                    OtherFundSourceName = application.UserStoreUser != null ? "" : application.Applicant.OtherFundSourceName,
                    ViceDean = application.UserStoreUser != null ? application.UserStoreUser.ViceDean : application.Applicant.ViceDean,
                    ViceDeanStaffNUmber = application.UserStoreUser != null ? application.UserStoreUser.ViceDeanStaffNumber : application.Applicant.ViceDeanStaffNUmber,
                    ReferenceId = application.ReferenceId
                };


            }


            List<string> supportRequiredlist = new List<string>();
            supportRequiredlist.Add(application.SupportRequired);
            string[] supportRequiredItems = supportRequiredlist.ToArray();

            List<string> appointmentOptionlist = new List<string>();
            appointmentOptionlist.Add(application.AppointmentOption);
            string[] appointmentOptionItems = appointmentOptionlist.ToArray();

            List<string> financialSupportlist = new List<string>();
            financialSupportlist.Add(application.FinancialSupport);
            string[] financialSupportItems = financialSupportlist.ToArray();

            List<string> careerfinancialSupportlist = new List<string>();
            careerfinancialSupportlist.Add(application.CareerFinancialSupport);
            string[] careerfinancialSupportItems = careerfinancialSupportlist.ToArray();

            List<string> careerTeachingRelieflist = new List<string>();
            careerTeachingRelieflist.Add(application.CareerTeachingRelief);
            string[] careerTeachingRelieflistItems = careerTeachingRelieflist.ToArray();

                viewModel.Id = application.Id;
                viewModel.UserId = application.UserStoreUser != null ? application.UserStoreUser.UserId : application.Applicant.UserId;
                viewModel.FundingCallDetailsId = application.FundingCalls.Id;
                viewModel.ApplicationStatusId = application.ApplicationStatus.ApplicationStatusId;
                viewModel.FundingStartDate = application.FundingStartDate;
                viewModel.FundingEndDate = application.FundingEndDate;
                viewModel.CostCentreName = application.CostCentreName;
                viewModel.CostCentreNumber = application.CostCentreNumber;
                viewModel.PreviousFundingYear = application.PreviousFundingYear;
                viewModel.PreviousFundingAmount = application.PreviousFundingAmount;
                viewModel.PreviousFundingOutcome = application.PreviousFundingOutcome;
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
                viewModel.SupportRequired = supportRequiredItems;
                viewModel.AppointmentOption = appointmentOptionItems;
                viewModel.FinancialSupport = financialSupportItems;
                viewModel.CareerFinancialSupport = careerfinancialSupportItems;
                viewModel.CareerTeachingRelief = careerTeachingRelieflistItems;
                viewModel.FinancialMotivation = application.FinancialMotivation;
                viewModel.ApplicantProgress = application.ApplicantProgress;
                viewModel.OutputMeasure = application.OutputMeasure;
                viewModel.FacultyContibution = application.FacultyContibution;
                viewModel.DepartmentContribution = application.DepartmentContribution;
                viewModel.OtherFunding = application.OtherFunding;
                viewModel.ResearchFundsContribution = application.ResearchFundsContribution;
                viewModel.DHETFundsRequested = application.DHETFundsRequested;
                viewModel.TotalCost = application.TotalCost;
                viewModel.ReferenceNumber = application.ReferenceNumber;
                viewModel.UserDetails = userViewModel;
                viewModel.ApprovedAmount = application.ApprovedAmount;
                viewModel.FundAdminApprovedAmount = application.FundAdminApprovedAmount;
                viewModel.FundAdminComment = application.FundAdminComment;
                viewModel.SIAComment = application.SIAComment;
                viewModel.LastModifierUsername = application.LastModifierUsername;


            return viewModel;

        }


        [HttpGet("{id}")]
        public async Task<ActionResult<ApplicationDetailsViewModel>> GetApplications(int id)
        {
            try
            {
                ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel();

                Applications application = await _applicationRepository.GetApplicationsById(id);
                var tempApprovers = await _userStore.TemporaryUserRoles.AsNoTracking().Include(t => t.Role)
                        .Where(t => t.IsActive && t.ApplicationId == id && t.IsActive)
                        .ToListAsync();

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
                        UserId = application.ApplicantUserStoreUserId ?? application.UserId ?? application.Applicant?.UserId ?? 0,
                        Username = application.Applicant.Username,
                        OtherProgramme = application.Applicant.OtherProgramme,
                        OtherProgrammeName = application.Applicant.OtherProgrammeName,
                        OtherFundSource = application.Applicant.OtherFundSource,
                        OtherFundSourceName = application.Applicant.OtherFundSourceName,
                        ViceDean = application.Applicant.ViceDean,
                        ViceDeanStaffNUmber = application.Applicant.ViceDeanStaffNUmber,
                        ReferenceId = application.ReferenceId

                    };

                    List<string> supportRequiredlist = new List<string>();
                    supportRequiredlist.Add(application.SupportRequired);
                    string[] supportRequiredItems = supportRequiredlist.ToArray();

                    List<string> appointmentOptionlist = new List<string>();
                    appointmentOptionlist.Add(application.AppointmentOption);
                    string[] appointmentOptionItems = appointmentOptionlist.ToArray();

                    List<string> financialSupportlist = new List<string>();
                    financialSupportlist.Add(application.FinancialSupport);
                    string[] financialSupportItems = financialSupportlist.ToArray();

                    List<string> careerfinancialSupportlist = new List<string>();
                    careerfinancialSupportlist.Add(application.CareerFinancialSupport);
                    string[] careerfinancialSupportItems = careerfinancialSupportlist.ToArray();

                    List<string> careerTeachingRelieflist = new List<string>();
                    careerTeachingRelieflist.Add(application.CareerTeachingRelief);
                    string[] careerTeachingRelieflistItems = careerTeachingRelieflist.ToArray();

                    viewModel.Id = application.Id;
                    viewModel.UserId = application.ApplicantUserStoreUserId ?? application.UserId ?? application.Applicant?.UserId ?? 0;
                    viewModel.FundingCallDetailsId = application.FundingCalls.Id;
                    viewModel.ApplicationStatusId = application.ApplicationStatus.ApplicationStatusId;
                    viewModel.FundingStartDate = application.FundingStartDate;
                    viewModel.FundingEndDate = application.FundingEndDate;
                    viewModel.FundingBudgetAvailable = application.FundingCalls.FundingBudgetAvailable;
                    viewModel.CostCentreName = application.CostCentreName;
                    viewModel.CostCentreNumber = application.CostCentreNumber;
                    viewModel.PreviousFundingYear = application.PreviousFundingYear;
                    viewModel.PreviousFundingAmount = application.PreviousFundingAmount;
                    viewModel.PreviousFundingOutcome = application.PreviousFundingOutcome;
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
                    viewModel.SupportRequired = supportRequiredItems;
                    viewModel.AppointmentOption = appointmentOptionItems;
                    viewModel.FinancialSupport = financialSupportItems;
                    viewModel.CareerFinancialSupport = careerfinancialSupportItems;
                    viewModel.CareerTeachingRelief = careerTeachingRelieflistItems;
                    viewModel.FinancialMotivation = application.FinancialMotivation;
                    viewModel.ApplicantProgress = application.ApplicantProgress;
                    viewModel.OutputMeasure = application.OutputMeasure;
                    viewModel.FacultyContibution = application.FacultyContibution;
                    viewModel.OtherFunding = application.OtherFunding;
                    viewModel.DepartmentContribution = application.DepartmentContribution;
                    viewModel.ResearchFundsContribution = application.ResearchFundsContribution;
                    viewModel.DHETFundsRequested = application.DHETFundsRequested;
                    viewModel.TotalCost = application.TotalCost;
                    viewModel.ReferenceNumber = application.ReferenceNumber;
                    viewModel.ReferenceId = application.ReferenceId;
                    viewModel.UserDetails = userViewModel;
                    viewModel.ApprovedAmount = application.ApprovedAmount;
                    viewModel.FundAdminApprovedAmount = application.FundAdminApprovedAmount;
                    viewModel.FundAdminComment = application.FundAdminComment;
                    viewModel.SIAComment = application.SIAComment;
                    viewModel.LastModifierUsername = application.LastModifierUsername;
                    viewModel.FlightsChooseCheapest = application.FlightsChooseCheapest;
                    viewModel.FlightsCheapestExplanation = application.FlightsCheapestExplanation;
                    viewModel.AccomChooseCheapest = application.AccomChooseCheapest;
                    viewModel.AccomCheapestExplanation = application.AccomCheapestExplanation;
                    viewModel.OtherFundingSource = application.OtherFundingSource;
                    viewModel.CurrentApproverStaffNumber = application.CurrentApproverStaffNumber;
                    viewModel.FieldOfStudy = application.FieldOfStudy;
                    viewModel.TitleOfThesis = application.TitleOfThesis;
                    viewModel.TemporaryApproverViewModel = [.. tempApprovers.Select(ta =>
                new TempApproverViewModel()
                {
                    TemporaryUserRoleId = ta.TemporaryUserRoleId,
                    UserId = ta.UserId,
                    RoleId = ta.RoleId,
                    ApplicationId = ta.ApplicationId,
                    CreatedDate = ta.CreatedDate,
                    CreatedBy = ta.CreatedBy ?? default(int),
                    ModifiedBy = ta.ModifiedBy ?? default(int),
                    ModifiedDate = ta.ModifiedDate ?? default(DateTime),
                    IsActive = ta.IsActive,
                    RoleName = ta.Role.RoleType
                })];

                    return viewModel;
                }

                return null;
            }
            catch (Exception ex)
            {
                _applicationRepository.SaveErrorLog("GetApplication by Id", "Error:" + ex.Message, "");
                return null;
            }
        }

        [HttpGet("SearchCompleteApplications/{userId}")]
        public async Task<ActionResult<IEnumerable<ApplicationDetailsViewModel>>> GetCompleteApplicationByUserName(int userId)
        {
            List<Applications> application = await _applicationRepository.GetCompleteApplicationsByUserName(userId);

            List<ApplicationDetailsViewModel> applicationsViewModel = new List<ApplicationDetailsViewModel>();

            foreach (var model in application)
            {
                ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel
                {
                    Id = model.Id,
                    UserId = model.Applicant.UserId,
                    FundingCallDetailsId = model.FundingCalls.Id,
                    ApplicationStatusId = model.ApplicationStatus.ApplicationStatusId,
                    FundingStartDate = model.FundingStartDate,
                    FundingEndDate = model.FundingEndDate,
                    CostCentreName = model.CostCentreName,
                    CostCentreNumber = model.CostCentreNumber,
                    PreviousFundingYear = model.PreviousFundingYear,
                    PreviousFundingAmount = model.PreviousFundingAmount,
                    PreviousFundingOutcome = model.PreviousFundingOutcome,
                    StartDate = model.ApplicationStartDate,
                    EndDate = model.ApplicationEndDate,
                    ApplicantCategory = model.ApplicantCategory,
                    AppointmentCategory = model.AppointmentCategory,
                    LastSavedStep = model.LastSavedStep
                };

                applicationsViewModel.Add(viewModel);
            }

            return applicationsViewModel;
        }


        [HttpPost("FilterGetMyApplications")]
        public async Task<ActionResult<IEnumerable<ReadApplicationResource>>> FilterGetMyApplications(SearchApplicationViewModel model)
        {
            var res = await _applicationRepository.FilterGetMyApplications(model);
            var applications = _mapper.Map<List<ReadApplicationResource>>(res);

            return applications;
        }

        [HttpGet("GetNewApplications")]
        public async Task<List<ReadApplicationResource>> GetNewApplications()
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetNewApplications();
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetNewFundingAdminApplications")]
        public async Task<List<ReadApplicationResource>> GetNewFundingAdminApplications()
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetNewFundingAdminApplications();
                applications = _mapper.Map<List<ReadApplicationResource>>(results);




            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetFundingAdminApplications/{applicationStatusId}")]
        public async Task<List<ReadApplicationResource>> GetNewFundingAdminApplications(int applicationStatusId)
        {
            try
            {
                var results = await _applicationRepository.GetFundingAdminApplications(applicationStatusId);
                var applications = _mapper.Map<List<ReadApplicationResource>>(results);
                return applications;
            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }


        }


        [HttpGet("GetNewSIADirectorApplications")]
        public async Task<List<ReadApplicationResource>> GetNewSIADirectorApplications()
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetNewSiaDirectorApplications();
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetFBPProcessedApplications")]
        public async Task<List<ReadApplicationResource>> GetFBPProcessedApplications()
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                List<Applications> results = await _applicationRepository.GetFbpProcessedApplications();
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetNewViceDeanApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetNewViceDeanApplications(int userId)
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetNewViceDeanApplications(userId);
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetSIADirectorProcessedApplications")]
        public async Task<List<ReadApplicationResource>> GetSIADirectorProcessedApplications()
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetSiaDirectorProcessedApplications();
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetNewFBPApplications")]
        public async Task<List<ReadApplicationResource>> GetNewFBPApplications()
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetNewFbpApplications();
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetFundAdminProcessedApplications")]
        public async Task<List<ReadApplicationResource>> GetFundAdminProcessedApplications()
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetFundAdminProcessedApplications();
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetProcessedApplications")]
        public async Task<List<ReadApplicationResource>> GetProcessedApplications()
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetProcessedApplications();
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetDVCNewApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetDVCNewApplications(int userId)
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetDvcNewApplications(userId);
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetDVCProcessedApplications/{userId}")]
        public async Task<List<ReadApplicationResource>> GetDcvProcessedApplications(int userId)
        {
            var applications = new List<ReadApplicationResource>();

            try
            {
                var results = await _applicationRepository.GetDvcProcessedApplications(userId);
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }

            return applications;
        }

        [HttpGet("GetApplicationCommentByUserId")]
        public async Task<List<Comments>> GetAllComment()
        {
            var comments = new List<Comments>();

            try
            {
                var results = await _applicationRepository.GetAllComment();
                return results;
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }
        }

        [HttpGet("GetCommentsByApplicationId/{applicationId}")]
        public async Task<List<Comments>> GetCommentsByApplicationId(int applicationId)
        {

            try
            {
                var results = await _applicationRepository.GetCommentsByApplicationId(applicationId);
                _mapper.Map<List<AppplicationCommentVeiwModel>>(results);
                return results;
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }
        }

        [HttpGet("GetFACommentsByApplicationId/{applicationId}")]
        public async Task<List<Applications>> GetFACommentsByApplicationId(int applicationId)
        {

            try
            {
                var results = await _applicationRepository.GetFaCommentsByApplicationId(applicationId);
                _mapper.Map<List<ReadApplicationResource>>(results);
                return results;
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }
        }

        [HttpPost("AddComments")]
        public async Task<ActionResult<AppplicationCommentVeiwModel>> AddComments(AppplicationCommentVeiwModel model)
        {
            var res = await _applicationRepository.AddComments(model);
            var applications = _mapper.Map<AppplicationCommentVeiwModel>(res);

            return applications;
        }

        [HttpGet("getApprovalLetter/{userId}")]
        public async Task<List<ReadApplicationResource>> GetApprovalLetter(int userId)
        {
            var myApplications = new List<ReadApplicationResource>();
            try
            {
                var results = await _applicationRepository.GetMyApplications(userId);
                myApplications = _mapper.Map<List<ReadApplicationResource>>(results);
                foreach (var application in myApplications)
                {
                    application.NumberOfDocuments = _docsRepo.GetApplicationsDocumentsCountById(application.Id).Result;
                }
            }
            catch (Exception e)
            {

                return myApplications;
            }
            return myApplications;
        }

        [HttpPost("UpdateApplicationStatus")]
        public async Task<ActionResult<String>> UpdateApplicationStatus(UpdateApplicationStatusResource statusUpdateModel)
        {

            //_applicationRepository.SaveErrorLog("UpdateApplicationStatus", "Start UpdateApplicationStatus", statusUpdateModel.ApplicationId.ToString() + " - "+statusUpdateModel.StatusName + " -" +statusUpdateModel.ReferenceId.ToString());

            try
            {

                if (statusUpdateModel.RoleName.ToLower().Trim() == UserRolesConstants.SIADirector.ToLower().Trim())
                {
                    var application = await _applicationRepository.UpdateSiaAmountApproved(statusUpdateModel);
                }

                if (statusUpdateModel.RoleName.ToLower().Trim() == UserRolesConstants.FundAdministrator.ToLower().Trim())
                {
                    var application = await _applicationRepository.UpdateAmountApproved(statusUpdateModel);
                }

                var results = "";
                _workFlowIntegration.Options = _options;
                _workFlowIntegration.WorkflowDefinitionName = _options.WorkflowDefinitionName;
                var workflowInfo = _workFlowIntegration.IsWorkFlowSetUp();

                var refId = Guid.Empty;

                refId = statusUpdateModel.ReferenceId;

                if (refId.ToString() == "00000000-0000-0000-0000-000000000000")
                {

                    var returnedGuid = _applicationRepository.UpdateWorkflowReferenceId(statusUpdateModel.ApplicationId).GetAwaiter().GetResult();

                    if (returnedGuid != null)
                        refId = Guid.Parse(returnedGuid);

                }

                var model = new WorkflowEgineUpdateStatusResource()
                {
                    ReferenceId = refId,
                    Username = statusUpdateModel.CurrentUsername,
                    WorkflowStatusId = statusUpdateModel.UpdateStatus
                };
                //TODO: Do proper workflow integration

                var resu = _workFlowIntegration.WorkflowEgineUpdateStatus(model);
                if (!string.IsNullOrEmpty(resu.Message)) //if (resu.Message == "Actioned successfully") //TODO: Do proper workflow integration
                {

                    var newStatus = _workFlowIntegrationService.GetApplicationStatusByRoleName(statusUpdateModel.RoleName, statusUpdateModel.StatusName, model.Username).Result;

                    results = _workFlowIntegrationService.UpdateStatus(newStatus, refId, statusUpdateModel.CurrentUsername, statusUpdateModel.RoleName);
                }

                //TODO: Do proper workflow integration
                return Ok(results);
            }
            catch (Exception Ex)
            {
                // _applicationRepository.SaveErrorLog("UpdateApplicationStatus", "Error:" + Ex.Message,"");
                return null;
            }
        }
        private async Task<bool> IsNextApproverMecForHodAsync(UserStoreUser userDetails)
        {
            var nextApproverEmpNo = userDetails?.LineManagerStaffNumber?.Trim();

            if (string.IsNullOrWhiteSpace(nextApproverEmpNo))
                return false;

            return await _applicationRepository.CheckIfPersonIsMEC(nextApproverEmpNo);
        }
        [HttpPost("UpdateApplicationStatusV2")]
        public async Task<ActionResult<bool>> UpdateApplicationStatusV2(UpdateApplicationStatusResource statusUpdateModel)
        {
            try
            {
                bool isApproved = statusUpdateModel.StatusName?.Equals("approved", StringComparison.CurrentCultureIgnoreCase) == true;
                bool isDeclined = statusUpdateModel.StatusName?.Equals("declined", StringComparison.CurrentCultureIgnoreCase) == true;
                bool isRFI = statusUpdateModel.StatusName?.Equals("returned for info", StringComparison.CurrentCultureIgnoreCase) == true;

                Applications updatedApplication = null;

                // ============================================================
                // ONLY UPDATE AMOUNTS WHEN STATUS IS APPROVED
                // ============================================================
                if (isApproved)
                {
                    if (string.Equals(statusUpdateModel.RoleName, UserRolesConstants.SIADirector, StringComparison.CurrentCultureIgnoreCase))
                    {
                        updatedApplication = await _applicationRepository.UpdateSiaAmountApproved(statusUpdateModel);
                    }
                    else if (string.Equals(statusUpdateModel.RoleName, UserRolesConstants.FundAdministrator, StringComparison.CurrentCultureIgnoreCase))
                    {
                        updatedApplication = await _applicationRepository.UpdateAmountApproved(statusUpdateModel);
                    }
                }

                var results = false;
                _workFlowIntegration.Options = _options;
                _workFlowIntegration.WorkflowDefinitionName = _options.WorkflowDefinitionName;
                var workflowInfo = _workFlowIntegration.IsWorkFlowSetUp();

                var refId = statusUpdateModel.ReferenceId;

                if (refId == Guid.Empty)
                {
                    var returnedGuid = _applicationRepository.UpdateWorkflowReferenceId(statusUpdateModel.ApplicationId).GetAwaiter().GetResult();

                    if (!string.IsNullOrWhiteSpace(returnedGuid))
                        refId = Guid.Parse(returnedGuid);
                }

                var model = new WorkflowEgineUpdateStatusResource
                {
                    ReferenceId = refId,
                    Username = statusUpdateModel.CurrentUsername,
                    WorkflowStatusId = statusUpdateModel.UpdateStatus
                };

                var resu = _workFlowIntegration.WorkflowEgineUpdateStatus(model);

                UserStoreUser user = null;

                if (!string.IsNullOrEmpty(resu.Message))
                {
                    var application = await _applicationRepository.GetApplicationsById(statusUpdateModel.ApplicationId);

                    user = await _userStoreUserRepository.GetUserStoreUserByUsername(statusUpdateModel.CurrentUsername);

                    var newStatus = await _workFlowIntegrationService.GetApplicationStatusByRoleNameV2(statusUpdateModel.RoleName,
                        statusUpdateModel.StatusName, user);

                    results = _workFlowIntegrationService.UpdateStatusV2(newStatus, refId, user, statusUpdateModel.RoleName);

                    // ============================================================
                    // SET IsResubmission FLAG FOR RFI
                    // ============================================================
                    if (results && isRFI)
                    {
                        var appToUpdate = await _context.Applications
                            .FirstOrDefaultAsync(a => a.Id == statusUpdateModel.ApplicationId);

                        if (appToUpdate != null)
                        {
                            appToUpdate.IsResubmission = true;

                            await _context.SaveChangesAsync();

                            _applicationRepository.SaveErrorLog(
                                "UpdateApplicationStatusV2",
                                $"IsResubmission set to true for AppId: {statusUpdateModel.ApplicationId} by Role: {statusUpdateModel.RoleName}",
                                appToUpdate.ReferenceNumber);
                        }
                    }

                    if (results && (isDeclined || isRFI))
                    {
                        var commentsModel = new AppplicationCommentVeiwModel
                        {
                            UserId = statusUpdateModel.UserId,
                            ApplicationsId = statusUpdateModel.ApplicationId,
                            Comment = statusUpdateModel.DeclineComment
                        };

                        await _applicationRepository.AddComments(commentsModel);
                    }

                    if (results && (isApproved || isRFI))
                    {
                        try
                        {
                            await _refresh.RefreshSingleCurrentApproverFromStatusAsync(statusUpdateModel.ApplicationId, 0);
                        }
                        catch (Exception emailEx)
                        {
                            var errorDetails = new ErrorLogs
                            {
                                Functionality = "Update application status",
                                ApplicationError = $"Update application failed: {emailEx.Message}, {application.ReferenceNumber}",
                                DateCreated = DateTime.Now
                            };

                            _context.ErrorLogs.Add(errorDetails);
                            await _context.SaveChangesAsync();
                        }
                    }

                    if (updatedApplication == null)
                    {
                        updatedApplication = await _applicationRepository.GetApplicationsById(
                            statusUpdateModel.ApplicationId);
                    }
                }

                // ============================================================
                // SEND EMAILS
                // ============================================================
                if (results && updatedApplication != null)
                {
                    _notificationService.ApiInfo = _apiInfo;

                    var emailModel = _mapper.Map<ApplicationDetailsViewModel>(updatedApplication);

                    emailModel.LastModifierUsername = statusUpdateModel.CurrentUsername;
                    emailModel.FundAdminApprovedAmount = updatedApplication.FundAdminApprovedAmount;

                    user ??= await _userStoreUserRepository
                        .GetUserStoreUserByUsername(statusUpdateModel.CurrentUsername);

                    var approverFullName = $"{user?.Name} {user?.Surname}".Trim();

                    if (string.IsNullOrWhiteSpace(approverFullName))
                    {
                        approverFullName = statusUpdateModel.CurrentUsername;
                    }

                    await SendEmailsBasedOnRoleAndAction(
                        statusUpdateModel.RoleName,
                        statusUpdateModel.StatusName,
                        emailModel,
                        approverFullName,
                        statusUpdateModel.DeclineComment);
                }

                return Ok(results);
            }
            catch (Exception ex)
            {
                var errorDetails = new ErrorLogs
                {
                    Functionality = "Update Application Status",
                    ApplicationError = $"Error: {ex.Message}, Application Id: {statusUpdateModel.ApplicationId}",
                    DateCreated = DateTime.Now
                };

                _context.ErrorLogs.Add(errorDetails);

                await _context.SaveChangesAsync();

                return null;
            }
        }


        private async Task SendEmailsBasedOnRoleAndAction(string roleName, string statusName, ApplicationDetailsViewModel model, string approverName, string declineComment)
        {
            try
            {
                var role = roleName.ToLower();
                var status = statusName.ToLower();

                // Log that we're about to send emails
                var errorLog = new ErrorLogs
                {
                    Functionality = "SendEmailsFromController",
                    ApplicationError = $"Sending emails - Role: {roleName}, Status: {statusName}, AppId: {model.Id}, Ref: {model.ReferenceNumber}",
                    DateCreated = DateTime.Now
                };
                _context.ErrorLogs.Add(errorLog);
                await _context.SaveChangesAsync();

                // Get the user to check if they are MEC
                var user = await _userStoreUserRepository.GetUserStoreUserByUsername(approverName);
                bool isMecMember = user != null && await _applicationRepository.CheckIfPersonIsMEC(user.HRPostNumber);

                // Also check if the NEXT approver (if applicable) is MEC
                // For HOD, check if Vice Dean is MEC
                bool isViceDeanMec = false;
                if (role == UserRolesConstants.HOD.ToLower())
                {
                    // Get the Vice Dean's staff number from the application
                    var application = await _applicationRepository.GetApplicationsById(model.Id);
                    if (application != null && application.ApplicantUserStoreUserId.HasValue)
                    {
                        var applicantDetails = await _userStore.Users
                            .FirstOrDefaultAsync(u => u.UserId == application.ApplicantUserStoreUserId.Value);

                        if (applicantDetails != null && !string.IsNullOrEmpty(applicantDetails.ViceDeanStaffNumber))
                        {
                            isViceDeanMec = await _applicationRepository.CheckIfPersonIsMEC(applicantDetails.ViceDeanStaffNumber);
                        }
                    }
                }

                var mecLog = new ErrorLogs
                {
                    Functionality = "SendEmailsFromController",
                    ApplicationError = $"MEC Check - User: {approverName}, Role: {roleName}, IsCurrentMEC: {isMecMember}, IsViceDeanMEC: {isViceDeanMec}",
                    DateCreated = DateTime.Now
                };
                _context.ErrorLogs.Add(mecLog);
                await _context.SaveChangesAsync();

                // HOD Actions
                if (role == UserRolesConstants.HOD.ToLower())
                {
                    if (status == "approved")
                    {
                        // Send to Applicant
                        await _emailSentRepository.SendNewApplicationHodApprovedEmail(model, approverName);

                        // Determine where to send the notification
                        // If HOD is MEC OR Vice Dean is MEC, skip to Fund Admin
                        if (isMecMember || isViceDeanMec)
                        {
                            // Send directly to Fund Admin (skip Vice Dean)
                            await _emailSentRepository.SendNewApplicationFundingAdminReceivedEmail(model);

                            var skipLog = new ErrorLogs
                            {
                                Functionality = "SendEmailsFromController",
                                ApplicationError = $"HOD Approved: HOD MEC={isMecMember}, Vice Dean MEC={isViceDeanMec} - Sent to Applicant and Fund Admin (skipped Vice Dean) for App {model.Id}",
                                DateCreated = DateTime.Now
                            };
                            _context.ErrorLogs.Add(skipLog);
                        }
                        else
                        {
                            // Normal flow - send to Vice Dean
                            // await _emailSentRepository.SendNewApplicationViceDeanReceivedEmail(model);

                            var successLog = new ErrorLogs
                            {
                                Functionality = "SendEmailsFromController",
                                ApplicationError = $"HOD Approved: Sent to Applicant and Vice Dean for App {model.Id}",
                                DateCreated = DateTime.Now
                            };
                            _context.ErrorLogs.Add(successLog);
                        }
                        await _context.SaveChangesAsync();
                    }
                    else if (status == "declined")
                    {
                        await _emailSentRepository.SendApplicationHodDeclinedEmail(model, approverName);
                    }
                    else if (status == "returned for info")
                    {
                        await _emailSentRepository.SendApplicationHodRfiEmail(model, approverName);
                    }
                }
                // Vice Dean Actions
                else if (role == UserRolesConstants.ViceDean.ToLower())
                {
                    if (status == "approved")
                    {
                        // Send to Applicant
                        await _emailSentRepository.SendApplicationViceDeanApprovedEmail(model, approverName);

                        // If Vice Dean is MEC, log it (still sends to Fund Admin)
                        if (isMecMember)
                        {
                            var mecViceDeanLog = new ErrorLogs
                            {
                                Functionality = "SendEmailsFromController",
                                ApplicationError = $"Vice Dean (MEC Member) Approved: Sent to Applicant and Fund Admin for App {model.Id}",
                                DateCreated = DateTime.Now
                            };
                            _context.ErrorLogs.Add(mecViceDeanLog);
                        }
                        else
                        {
                            var successLog = new ErrorLogs
                            {
                                Functionality = "SendEmailsFromController",
                                ApplicationError = $"Vice Dean Approved: Sent to Applicant and Fund Admin for App {model.Id}",
                                DateCreated = DateTime.Now
                            };
                            _context.ErrorLogs.Add(successLog);
                        }

                        // Send to Fund Admin (normal flow - always goes to Fund Admin)
                        // await _emailSentRepository.SendNewApplicationFundingAdminReceivedEmail(model);
                        await _context.SaveChangesAsync();
                    }
                    else if (status == "declined")
                    {
                        await _emailSentRepository.SendApplicationViceDeanDeclinedEmail(model, approverName);
                    }
                    else if (status == "returned for info")
                    {
                        await _emailSentRepository.SendApplicationViceDeanRfiEmail(model, approverName);
                    }
                }
                // Fund Administrator Actions
                else if (role == UserRolesConstants.FundAdministrator.ToLower())
                {
                    if (status == "approved")
                    {
                        await _emailSentRepository.SendApplicationFundAdminApprovedEmail(model, approverName);

                        // If Fund Admin is MEC member, log it (still sends to SIA Director)
                        if (isMecMember)
                        {
                            var mecFundAdminLog = new ErrorLogs
                            {
                                Functionality = "SendEmailsFromController",
                                ApplicationError = $"Fund Admin (MEC Member) Approved: Sent to Applicant, HOD, Vice Dean, and SIA Director for App {model.Id}",
                                DateCreated = DateTime.Now
                            };
                            _context.ErrorLogs.Add(mecFundAdminLog);
                        }

                        // Send to SIA Director (normal flow)
                        //  await _emailSentRepository.SendNewApplicationDirectorReceivedEmail(model);
                        await _context.SaveChangesAsync();
                    }
                    else if (status == "declined")
                    {
                        await _emailSentRepository.SendNewApplicationFundingAdminDeclinedEmail(model, approverName);
                    }
                    else if (status == "returned for info")
                    {
                        await _emailSentRepository.SendApplicationFundAdminRfiEmail(model, approverName);
                    }
                }
                // SIA Director Actions
                else if (role == UserRolesConstants.SIADirector.ToLower())
                {
                    if (status == "approved")
                    {
                        var siaLog = new ErrorLogs
                        {
                            Functionality = "SendEmailsFromController",
                            ApplicationError = $"SIA Director Approved - Processing approval for App {model.Id}, Reference: {model.ReferenceNumber}",
                            DateCreated = DateTime.Now
                        };
                        _context.ErrorLogs.Add(siaLog);
                        await _context.SaveChangesAsync();

                        // If SIA Director is MEC member, log it
                        if (isMecMember)
                        {
                            var mecSiaLog = new ErrorLogs
                            {
                                Functionality = "SendEmailsFromController",
                                ApplicationError = $"SIA Director (MEC Member) Approved: Award Letter email sent for App {model.Id}",
                                DateCreated = DateTime.Now
                            };
                            _context.ErrorLogs.Add(mecSiaLog);
                        }

                        // Send Award Letter Ready email (award letter notification)
                        var freshApplication = await _applicationRepository.GetApplicationsById(model.Id);
                        if (freshApplication != null)
                        {
                            var emailModel = new ApplicationDetailsViewModel
                            {
                                Id = freshApplication.Id,
                                ReferenceNumber = freshApplication.ReferenceNumber,
                                UserId = freshApplication.Applicant?.UserId ?? 0,
                                FundingCallDetailsId = freshApplication.FundingCalls?.Id ?? 0,
                                ApprovedAmount = freshApplication.ApprovedAmount,
                                FundAdminApprovedAmount = freshApplication.FundAdminApprovedAmount
                            };

                            await _emailSentRepository.SendAwardLetterReadyEmail(emailModel);
                        }

                        var successLog = new ErrorLogs
                        {
                            Functionality = "SendEmailsFromController",
                            ApplicationError = $"SIA Director Approved: Award Letter email sent for App {model.Id}",
                            DateCreated = DateTime.Now
                        };
                        _context.ErrorLogs.Add(successLog);
                        await _context.SaveChangesAsync();
                    }
                    else if (status == "declined")
                    {
                        var declineLog = new ErrorLogs
                        {
                            Functionality = "SendEmailsFromController",
                            ApplicationError = $"SIA Director Declined - Processing decline for App {model.Id}",
                            DateCreated = DateTime.Now
                        };
                        _context.ErrorLogs.Add(declineLog);
                        await _context.SaveChangesAsync();

                        await _emailSentRepository.SendNewApplicationDirectorDeclinedEmail(model, approverName);
                    }
                    else if (status == "returned for info")
                    {
                        var rfiLog = new ErrorLogs
                        {
                            Functionality = "SendEmailsFromController",
                            ApplicationError = $"SIA Director RFI - Processing RFI for App {model.Id}",
                            DateCreated = DateTime.Now
                        };
                        _context.ErrorLogs.Add(rfiLog);
                        await _context.SaveChangesAsync();

                        await _emailSentRepository.SendApplicationDirectorRfiEmail(model, approverName);
                    }
                }
            }
            catch (Exception ex)
            {
                var errorLog = new ErrorLogs
                {
                    Functionality = "SendEmailsFromController",
                    ApplicationError = $"Error sending emails: {ex.Message}, StackTrace: {ex.StackTrace}",
                    DateCreated = DateTime.Now
                };
                _context.ErrorLogs.Add(errorLog);
                await _context.SaveChangesAsync();
            }
        }
        //private string GetUserStoreUserRole(UserStoreUser user, Applications application)
        //{
        //    if (user.HRPostNumber == application.CurrentApproverStaffNumber) {
        //        if (application.ApplicationStatusId == (int)ApplicationStatusConstants.PendingApprovalByHOD) {
        //            return UserRolesConstants.HOD;
        //        } else if (application.ApplicationStatusId == (int)ApplicationStatusConstants.PendingApprovalbyViceDean) { 
        //            return UserRolesConstants.ViceDean;
        //        }
        //    }
        //    throw new Exception("User role not found for the current approver");
        //}


        //[HttpPost("ActivateEmailRemindersBulkProcess")]
        //public async Task<ActionResult<string>> ActivateEmailRemindersBulkProcess()
        //{

        //    try
        //    {
        //        var applications = await _applicationRepository.GetSIADirectorProcessedApplications();

        //        if (applications.Count > 0)
        //        {

        //            var sendMails = _workFlowIntegrationService.ActivateEmailRemindersBulkProcess(applications);
        //        }

        //        return Ok(applications);
        //    }
        //    catch (exception ex)
        //    {

        //        return null;
        //    }
        //}

        [HttpPost("UpdateApplicantDecline")]
        public IActionResult UpdateApplicantDecline(UpdateApplicationStatusResource statusUpdateModel)
        {
            if (statusUpdateModel.RoleName.ToLower().Trim() == UserRolesConstants.Applicant.ToLower().Trim())
            {
                var application = _applicationRepository.UpdateAwardDeclinedByApplicant(statusUpdateModel);
            }

            var results = "";
            _workFlowIntegration.Options = _options;
            _workFlowIntegration.WorkflowDefinitionName = _options.WorkflowDefinitionName;
            var workflowInfo = _workFlowIntegration.IsWorkFlowSetUp();

            var model = new WorkflowEgineUpdateStatusResource()
            {
                ReferenceId = statusUpdateModel.ReferenceId,
                Username = statusUpdateModel.CurrentUsername,
                WorkflowStatusId = statusUpdateModel.UpdateStatus
            };
            //TODO: Do proper workflow integration

            var resu = _workFlowIntegration.WorkflowEgineUpdateStatus(model);
            if (!string.IsNullOrEmpty(resu.Message)) //if (resu.Message == "Actioned successfully") //TODO: Do proper workflow integration
            {
                _workFlowIntegration.WorkflowEgineGetSurrentState(statusUpdateModel.ReferenceId);
                var newStatus = _workFlowIntegrationService.GetApplicationStatusByRoleName(statusUpdateModel.RoleName, statusUpdateModel.StatusName, model.Username).Result;
                results = _workFlowIntegrationService.UpdateStatus(newStatus, statusUpdateModel.ReferenceId, statusUpdateModel.CurrentUsername, statusUpdateModel.RoleName);
            }

            //TODO: Do proper workflow integration

            return Ok(results);

        }



        [HttpPost("UpdateAwardAcceptingByApplicant")]
        public IActionResult UpdateAwardAcceptingByApplicant(UpdateApplicationStatusResource statusUpdateModel)
        {

            var cacheKey = $"AwardAcceptance_{statusUpdateModel.ApplicationId}";

            // Check if already processing this request
            if (HttpContext.Items.ContainsKey(cacheKey))
            {
                SaveErrorLog("UpdateAwardAcceptingByApplicant",
                    $"Duplicate API call prevented for AppId: {statusUpdateModel.ApplicationId}",
                    statusUpdateModel.ApplicationId.ToString());
                return Ok("Already processed");
            }

            // Mark as processing
            HttpContext.Items[cacheKey] = true;


            var existingApp = _context.Applications
                .Include(a => a.ApplicationStatus)
                .FirstOrDefault(a => a.Id == statusUpdateModel.ApplicationId);

            if (existingApp != null &&
                existingApp.ApplicationStatus != null &&
                existingApp.ApplicationStatus.StatusName != null &&
                existingApp.ApplicationStatus.StatusName.Trim().ToLower() ==
                    ApplicationStatusEnum.AwawrdLetterAccepted.GetDescription().Trim().ToLower())
            {
                SaveErrorLog("UpdateAwardAcceptingByApplicant",
                    $"Application already accepted in DB - preventing duplicate API call: {statusUpdateModel.ApplicationId}",
                    existingApp.ReferenceNumber);
                return Ok("Already accepted");
            }


            if (statusUpdateModel.RoleName.ToLower().Trim() == UserRolesConstants.Applicant.ToLower().Trim())
            {
                _applicationRepository.UpdateAwardAcceptingByApplicant(statusUpdateModel);
            }

            var results = "";
            _workFlowIntegration.Options = _options;
            _workFlowIntegration.WorkflowDefinitionName = _options.WorkflowDefinitionName;
            var workflowInfo = _workFlowIntegration.IsWorkFlowSetUp();

            var model = new WorkflowEgineUpdateStatusResource()
            {
                ReferenceId = statusUpdateModel.ReferenceId,
                Username = statusUpdateModel.CurrentUsername,
                WorkflowStatusId = statusUpdateModel.UpdateStatus
            };

            var resu = _workFlowIntegration.WorkflowEgineUpdateStatus(model);
            if (!string.IsNullOrEmpty(resu.Message))
            {
                var dd = _workFlowIntegration.WorkflowEgineGetSurrentState(statusUpdateModel.ReferenceId);
                var newStatus = _workFlowIntegrationService.GetApplicationStatusByRoleName(statusUpdateModel.RoleName, statusUpdateModel.StatusName, model.Username).Result;
                results = _workFlowIntegrationService.UpdateStatus(newStatus, statusUpdateModel.ReferenceId, statusUpdateModel.CurrentUsername, statusUpdateModel.RoleName);
            }

            return Ok(results);
        }


        private void SaveErrorLog(string functionality, string applicationError, string parameterValue)
        {
            try
            {
                var errorDetails = new ErrorLogs
                {
                    Functionality = functionality,
                    ApplicationError = applicationError,
                    DateCreated = DateTime.Now
                };

                _context.ErrorLogs.Add(errorDetails);
                _context.SaveChanges();
            }
            catch (Exception ex)
            {
                // Fallback logging if database save fails
                System.Diagnostics.Debug.WriteLine($"Failed to save error log: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Original error - Functionality: {functionality}, Error: {applicationError}");
            }
        }

        [HttpPost("SendAwardLetterAcceptingByApplicant")] //UpdateAwardAcceptingByApplicant
        public IActionResult SendAwardLetterAcceptingByApplicant(UpdateApplicationStatusResource statusUpdateModel)
        {
            var results = "Successfully updated";

            if (statusUpdateModel.RoleName.ToLower().Trim() == UserRolesConstants.Applicant.ToLower().Trim())
            {
                _applicationRepository.SendAwardLetterAcceptingByApplicant(statusUpdateModel);
            }

            return Ok(results);

        }


        [AllowAnonymous]
        [HttpPost("SendAwardLetterAcceptingByApplicantTemp")] //UpdateAwardAcceptingByApplicant
        public IActionResult SendAwardLetterAcceptingByApplicantTemp()
        {
            _applicationRepository.SendAwardLetterAcceptingByApplicantTemp();
            return Ok();

        }


        [HttpPost("CreateLinkUserMotivationLetter")]
        public async Task<ActionResult<List<MotivationLetterResponse>>> CreateLinkUserMotivationLetter(
           List<MotivationLetterReadModel> model)
        {
            var res = await _applicationRepository.CreateLinkUserMotivationLetter(
                  model);


            return Ok(res);
        }


        [HttpGet("GetLinkUserMotivationLetter/{userId}")]
        public async Task<ActionResult<MotivationLetterReadModel>> GetLinkUserMotivationLetter(
   int userId)
        {
            var res = await _applicationRepository.GetLinkUserMotivationLetter(
                  userId);

            return Ok(res);
        }


        [HttpGet("ViewMotivationLetterById/{documentId}")]
        public async Task<ActionResult<MotivationLetterReadModel>> ViewMotivationLetterById(
           int documentId)
        {
            var res = await _applicationRepository.ViewMotivationLetterById(
                  documentId);

            return Ok(res);
        }

        [HttpPost("DeleteMotivationLetterById/{documentId}")]
        public async Task<ActionResult<bool>> DeleteMotivationLetterById(int documentId)
        {
            var res = await _applicationRepository.DeleteMotivationLetterById(documentId);

            return Ok(res);
        }

        [HttpPost("SubmitApplication")]
        public async Task<ActionResult<bool>> SubmitApplication(ApplicationSubmissionModel statusUpdateModel)
        {
            try
            {
                var res = await _applicationRepository.SubmitApplication(statusUpdateModel);
                return res;
            }
            catch (Exception ex)
            {
                _applicationRepository.SaveErrorLog("Applications/SubmitApplication", "Error:" + ex.Message, "");
                return null;
            }
        }


        [HttpPost("post/v2")]
        public async Task<ActionResult<ApplicationDetailsViewModel>> PostApplicationsV2([FromBody] ApplicationRequestDto request)
        {
            try
            {
                var application = request.Application;
                var user = request.User;

                var viewModel = new ApplicationDetailsViewModel();

                //Assign Ref Number here
                if (application.LastSavedStep.ToLower().Trim() == ApplicationStepsEnum.FinalStep.GetDescription().ToLower().Trim() && string.IsNullOrEmpty(application.ReferenceNumber))
                {
                    var applicationDetails = await _applicationRepository.GetApplicationsById(application.Id);

                    if (string.IsNullOrEmpty(applicationDetails.ReferenceNumber))
                    {
                        application.ReferenceNumber = await _persistentSettingsRepository.GetReferenceNumber();
                    }
                    else
                    {
                        application.ReferenceNumber = applicationDetails.ReferenceNumber.Trim();
                    }
                }

                if (application.Id != 0)
                {
                    Applications applicationDetails = await _applicationRepository.UpdateApplicantDetails(application);

                    if (applicationDetails != null)
                    {
                        viewModel.Id = applicationDetails.Id;
                        viewModel.UserId = applicationDetails.Applicant?.UserId ?? user.UserId;
                        viewModel.FundingCallDetailsId = applicationDetails.FundingCalls?.Id ?? 0;
                        viewModel.ApplicationStatusId = applicationDetails.ApplicationStatus?.ApplicationStatusId ?? 0;
                        viewModel.LastSavedStep = applicationDetails.LastSavedStep;
                        viewModel.FundingStartDate = applicationDetails.FundingStartDate;
                        viewModel.ApplicantCategory = applicationDetails.ApplicantCategory;
                        viewModel.AppointmentCategory = applicationDetails.AppointmentCategory;
                        viewModel.FundingEndDate = applicationDetails.FundingEndDate;
                        viewModel.CostCentreName = applicationDetails.CostCentreName;
                        viewModel.CostCentreNumber = applicationDetails.CostCentreNumber;
                        viewModel.PreviousFundingYear = applicationDetails.PreviousFundingYear;
                        viewModel.PreviousFundingAmount = applicationDetails.PreviousFundingAmount;
                        viewModel.PreviousFundingOutcome = applicationDetails.PreviousFundingOutcome;
                    }
                }
                else
                {
                    // Create new application
                    Applications result = await _applicationRepository.AddNewApplicationV2(application, user);

                    // CRITICAL FIX: Reload the application with all navigation properties using _context
                    result = await _context.Applications
                        .Include(a => a.Applicant)
                        .Include(a => a.FundingCalls)
                        .Include(a => a.ApplicationStatus)
                        .FirstOrDefaultAsync(a => a.Id == result.Id);

                    // If Applicant is still null, try to load from UserStore and create
                    if (result != null && result.Applicant == null && result.ApplicantUserStoreUserId.HasValue)
                    {
                        var userStoreUser = await _userStore.Users
                            .FirstOrDefaultAsync(u => u.UserId == result.ApplicantUserStoreUserId.Value);

                        if (userStoreUser != null)
                        {
                            // Check if user exists in legacy Users table
                            var existingUser = await _context.Users
                                .FirstOrDefaultAsync(u => u.Username == userStoreUser.Username);

                            if (existingUser == null)
                            {
                                // Create new User
                                var newUser = new User
                                {
                                    FirstName = userStoreUser.Name,
                                    Surname = userStoreUser.Surname,
                                    EmailAddress = userStoreUser.Email,
                                    Username = userStoreUser.Username,
                                    StaffNumber = userStoreUser.HRPostNumber,
                                    Title = userStoreUser.Title,
                                    IsActive = true,
                                    IsProfileCompleted = true,
                                    CellPhoneNumber = userStoreUser.CellPhone,
                                    Department = userStoreUser.Department,
                                    Faculty = userStoreUser.FacultyDivision
                                };
                                _context.Users.Add(newUser);
                                await _context.SaveChangesAsync();

                                result.Applicant = newUser;
                            }
                            else
                            {
                                result.Applicant = existingUser;
                            }

                            await _context.SaveChangesAsync();
                        }
                    }

                    viewModel.Id = result.Id;
                    viewModel.UserId = user.UserId;
                    viewModel.FundingCallDetailsId = result.FundingCalls?.Id ?? 0;
                    viewModel.ApplicationStatusId = result.ApplicationStatus?.ApplicationStatusId ?? 0;
                    viewModel.LastSavedStep = result.LastSavedStep;
                    viewModel.FundingStartDate = result.FundingStartDate;
                    viewModel.ApplicantCategory = result.ApplicantCategory;
                    viewModel.AppointmentCategory = result.AppointmentCategory;
                    viewModel.FundingEndDate = result.FundingEndDate;
                    viewModel.CostCentreName = result.CostCentreName;
                    viewModel.CostCentreNumber = result.CostCentreNumber;
                    viewModel.PreviousFundingYear = result.PreviousFundingYear;
                    viewModel.PreviousFundingAmount = result.PreviousFundingAmount;
                    viewModel.PreviousFundingOutcome = result.PreviousFundingOutcome;
                }
                return viewModel;
            }
            catch (Exception ex)
            {
                throw new NotImplementedException(ex.ToString());
            }
        }

        [HttpPost("ApplicationImprovementStaffQualifications")]
        public async Task<ActionResult<ApplicationDetailsViewModel>> ApplicationImprovementStaffQualifications(ApplicationDetailsViewModel details)
        {
            try
            {
                if (details == null)
                    return BadRequest("No data submitted.");

                var application = await _applicationRepository.SaveImprovementStaffQualifications(details);

                if (application == null)
                    return BadRequest("Unable to save Project 1 details.");

                var viewModel = new ApplicationDetailsViewModel
                {
                    Id = application.Id,
                    LastSavedStep = application.LastSavedStep,
                    StudyingTowards = application.StudyingTowards,
                    FirstYearRegistration = application.FirstYearRegistration,
                    PlannedGraduationYear = application.PlannedGraduationYear,
                    FieldOfStudy = application.FieldOfStudy,
                    TitleOfThesis = application.TitleOfThesis,
                    Describe = application.Describe,
                    AppointmentDescribe = application.AppointmentDescribe,
                    SupportRequired = string.IsNullOrWhiteSpace(application.SupportRequired)
                        ? Array.Empty<string>()
                        : application.SupportRequired.Split(',', StringSplitOptions.RemoveEmptyEntries),
                    AppointmentOption = string.IsNullOrWhiteSpace(application.AppointmentOption)
                        ? Array.Empty<string>()
                        : application.AppointmentOption.Split(',', StringSplitOptions.RemoveEmptyEntries)
                };

                return Ok(viewModel);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("GetAllIncompleteApplicationsByUserId/{userId}")]
        public async Task<ActionResult<IEnumerable<ApplicationDetailsViewModel>>> GetAllIncompleteApplicationsByUserId(int userId)
        {
            List<Applications> application = await _applicationRepository.GetAllIncompleteApplicationsByUserId(userId);

            List<ApplicationDetailsViewModel> applicationsViewModel = new List<ApplicationDetailsViewModel>();

            foreach (var model in application)
            {
                ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel
                {
                    Id = model.Id,
                    // UserId = model.Applicant.UserId,
                    FundingCallDetailsId = model.FundingCalls.Id,
                    ApplicationStatusId = model.ApplicationStatus.ApplicationStatusId,
                    FundingStartDate = model.FundingStartDate,
                    FundingEndDate = model.FundingEndDate,
                    CostCentreName = model.CostCentreName,
                    CostCentreNumber = model.CostCentreNumber,
                    PreviousFundingYear = model.PreviousFundingYear,
                    PreviousFundingAmount = model.PreviousFundingAmount,
                    PreviousFundingOutcome = model.PreviousFundingOutcome,
                    StartDate = model.ApplicationStartDate,
                    EndDate = model.ApplicationEndDate,
                    ApplicantCategory = model.ApplicantCategory,
                    AppointmentCategory = model.AppointmentCategory,
                    LastSavedStep = model.LastSavedStep
                };

                applicationsViewModel.Add(viewModel);
            }

            return applicationsViewModel;
        }

        [HttpGet("SearchCompleteApplicationsByUserId/{userId}")]
        public async Task<ActionResult<IEnumerable<ApplicationDetailsViewModel>>> SearchCompleteApplicationsByUserId(int userId)
        {
            List<Applications> application = await _applicationRepository.SearchCompleteApplicationsByUserId(userId);

            List<ApplicationDetailsViewModel> applicationsViewModel = new List<ApplicationDetailsViewModel>();

            foreach (var model in application)
            {
                ApplicationDetailsViewModel viewModel = new ApplicationDetailsViewModel
                {
                    Id = model.Id,
                    //UserId = model.Applicant.UserId,
                    FundingCallDetailsId = model.FundingCalls.Id,
                    ApplicationStatusId = model.ApplicationStatus.ApplicationStatusId,
                    FundingStartDate = model.FundingStartDate,
                    FundingEndDate = model.FundingEndDate,
                    CostCentreName = model.CostCentreName,
                    CostCentreNumber = model.CostCentreNumber,
                    PreviousFundingYear = model.PreviousFundingYear,
                    PreviousFundingAmount = model.PreviousFundingAmount,
                    PreviousFundingOutcome = model.PreviousFundingOutcome,
                    StartDate = model.ApplicationStartDate,
                    EndDate = model.ApplicationEndDate,
                    ApplicantCategory = model.ApplicantCategory,
                    AppointmentCategory = model.AppointmentCategory,
                    LastSavedStep = model.LastSavedStep
                };

                applicationsViewModel.Add(viewModel);
            }

            return applicationsViewModel;
        }
    }


    public class ApplicationRequestDto
    {
        [JsonPropertyName("application")]
        public ApplicationDetailsViewModel Application { get; set; }
        [JsonPropertyName("user")]
        public User User { get; set; }
    }

}