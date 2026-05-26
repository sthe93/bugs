using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UCDG.Infrastructure.Interfaces;
using UCDG.Persistence.Enums;
using UDCG.Application.Common;
using UDCG.Application.Common.AppCircle.DocumentStore;
using UDCG.Application.Common.Constants;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.Application.Interface;
using UDCG.Application.Feature.Application.Resources;
using UDCG.Application.Feature.ApplicationsAdmin.Interface;
using UDCG.Application.Feature.Emails.Interface;
using UDCG.Application.Feature.WorkFlow.Resources;
using UDCG.Application.Interface;
using Projects = UCDG.Domain.Entities.Projects;

namespace UCDG.Persistence.Repositories
{
    public class ApplicationsRepository : IApplicationRepository
    {
        private readonly IConfiguration _config;
        private readonly UCDGDbContext _context;
        private readonly UserStoreDbContext _userStoreDbContext;
        private readonly IEmailSentRepository _emailSentRepository;

        private readonly IWorkFlowIntegration _workFlowIntegration;
        private readonly ApiWorkflowAPIModel _options;
        private readonly IUserIdResolver _userIdResolver;
        private readonly IApproverRefreshService _refresh;
        private readonly IDocumentSignOffRepository _documetSignOffRepository;

        private readonly IAppCircleService _appCircleService;
        private readonly IIntegrationCircleService _integrationCircleService;

        public ApplicationsRepository(IConfiguration config, UCDGDbContext context, IEmailSentRepository emailSentRepository, IOptions<ApiWorkflowAPIModel> options, IWorkFlowIntegration workFlowIntegration, IUserIdResolver userIdResolver, UserStoreDbContext userStoreDbContext, IApproverRefreshService refreshService, IDocumentSignOffRepository documetSignOffRepository, IAppCircleService appCircleService, IIntegrationCircleService integrationCircleService)
        {
            _config = config;
            _context = context;
            _emailSentRepository = emailSentRepository;

            _workFlowIntegration = workFlowIntegration;

            _options = options.Value;
            _userIdResolver = userIdResolver;
            _userStoreDbContext = userStoreDbContext;
            _refresh = refreshService;
            _documetSignOffRepository = documetSignOffRepository;
            _appCircleService = appCircleService;
            _integrationCircleService = integrationCircleService;
        }

        private void UpdateWorkFlowRefId()
        {
            var workflowDefinitionIdValue = 4;

            var environ = _config.GetSection("AppSettings:Environment").Value;

            _workFlowIntegration.Options = _options;
            _workFlowIntegration.WorkflowDefinitionName = _options.WorkflowDefinitionName;



            var getApps = _context.Applications.Include(o => o.Applicant).Where(o => o.ReferenceId == Guid.Parse("00000000-0000-0000-0000-000000000000") && o.Username != null).Select(o => new { o.ReferenceId, o.Id, o.Username }).ToList();
            if (environ != EnvironmentConstants.Production)
            {
                workflowDefinitionIdValue = 2;
            }
            getApps.ForEach(o =>
            {

                var workFlowInst = new CreateWorkflowInstanceResource
                {
                    CreatedBy = o.Username,
                    WorkflowDefinitionId = workflowDefinitionIdValue
                };
                var workflowInstanceResource = _workFlowIntegration.CreateWorkflowInstance(workFlowInst).Result;
                var results = _context.Applications.Find(o.Id);
                if (results != null) results.ReferenceId = workflowInstanceResource.Id;

                _context.SaveChanges();
            });
        }




        public async Task<User> GetUserDetailsByUserName(string username)
        {
            try
            {
                var userDetails = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);

                return userDetails;

            }
            catch (Exception msg)
            {
                return null;
            }
        }



        public async Task<bool> CheckIfPersonIsMEC(string empNo)
        {
            bool isMec = false;
            try
            {
                isMec = await _context.MecMembers.AnyAsync(u => u.EmployeeNo == empNo);


                return isMec;

            }
            catch (Exception msg)
            {
                return false;
            }
        }


        public async Task<bool> IsApproverMec(User user, Applications entity)
        {

            try
            {
                var executiveManagementDesc = EmployeePersonTypeEnum.ExecutiveManagement.GetDescription().Trim().ToLower();
                var hodPersonType = entity.Applicant.HodPersonType.Trim().ToLower();
                var viceDeanPersonType = entity.Applicant.ViceDeanPersonType?.Trim().ToLower();

                if (entity.ApplicationStatus.Status == "Incomplete")
                {
                    if (hodPersonType == executiveManagementDesc)
                    {
                        return true;
                    }
                }
                else
                {
                    if (viceDeanPersonType == executiveManagementDesc)
                    {
                        return true;
                    }
                }
                return false;
            }
            catch (Exception msg)
            {
                return false;
            }
        }




        public async Task<bool> IsViceDeanMec(User user, Applications entity)
        {
            bool isViceMec = false;

            try
            {
                var executiveManagementDesc = EmployeePersonTypeEnum.ExecutiveManagement.GetDescription().Trim().ToLower();
                var hodPersonType = entity.Applicant.HodPersonType?.Trim().ToLower();
                var viceDeanPersonType = entity.Applicant.ViceDeanPersonType?.Trim().ToLower();

                var viceDeanEmpNo = entity.Applicant.ViceDeanStaffNUmber?.Trim().ToLower();

                isViceMec = await _context.MecMembers.AnyAsync(u => u.EmployeeNo == viceDeanEmpNo);

                if (isViceMec == true)
                {
                    return true;
                }

                return false;
            }
            catch (Exception msg)
            {
                return false;
            }
        }

        public async Task<bool> IsHodMec(User user, Applications entity)
        {
            bool isHodMec = false;
            try
            {
                var executiveManagementDesc = EmployeePersonTypeEnum.ExecutiveManagement.GetDescription().Trim().ToLower();
                var hodPersonType = entity.Applicant.HodPersonType?.Trim().ToLower();
                var viceDeanPersonType = entity.Applicant.ViceDeanPersonType?.Trim().ToLower();

                var hodEmpNo = entity.Applicant.HODStaffNUmber?.Trim().ToLower();

                isHodMec = await _context.MecMembers.AnyAsync(u => u.EmployeeNo == hodEmpNo);

                if (isHodMec == true)
                {
                    return true;
                }

                return false;

            }
            catch (Exception msg)
            {
                return false;
            }
        }

        public async Task<List<Applications>> GetHodApplications(int userId)
        {
            try
            {
                var applications = new List<Applications>();


                var hodDetails = await _userStoreDbContext.Users.Where(u => u.UserId == userId).FirstOrDefaultAsync();


                if (await (CheckIfPersonIsMEC(hodDetails.HRPostNumber)))
                {
                    return applications;
                }


                if (string.IsNullOrEmpty(hodDetails.HRPostNumber))
                    return applications.OrderBy(c => c.ApplicationEndDate).ToList();
                {
                    var hodUsers = await _userStoreDbContext.Users.Where(u => u.LineManagerStaffNumber.ToLower().Trim() == hodDetails.HRPostNumber.ToLower().Trim()).ToListAsync();

                    foreach (var user in hodUsers)
                    {
                        var res = await _context.Applications
                            .Include(o => o.ApplicationStatus)
                            .Include(o => o.Applicant)
                            .Include(o => o.FundingCalls)
                            .Where(o => o.Applicant.UserId == user.UserId && o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.PendingApprovalByHod.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).OrderBy(c => c.ApplicationEndDate).ToListAsync();

                        applications.AddRange(res);
                    }
                }


                foreach (var application in applications)
                {
                    var fundingCall = application.FundingCalls;


                    if (fundingCall != null)
                    {
                        var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                        .ToListAsync();


                        fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                    }
                }


                return applications.OrderBy(c => c.ApplicationEndDate).ToList();

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }

        }

        public async Task<List<Applications>> GetHodProcessedApplications(int userId)
        {
            try
            {
                var applications = new List<Applications>();

                var hodDetails = await _userStoreDbContext.Users.Where(u => u.UserId == userId).FirstOrDefaultAsync();

                if (await (CheckIfPersonIsMEC(hodDetails.HRPostNumber)))
                {
                    return applications;
                }

                if (string.IsNullOrEmpty(hodDetails.HRPostNumber))
                    return applications.OrderBy(c => c.ApplicationEndDate).ToList();
                {
                    var hodUsers = await _userStoreDbContext.Users.Where(u => u.LineManagerStaffNumber.ToLower().Trim() == hodDetails.HRPostNumber.ToLower().Trim()).ToListAsync();

                    //  foreach (var user in hodUsers)
                    //  {




                    var res = await _context.Applications
                        .Include(o => o.ApplicationStatus)
                        .Include(o => o.Applicant)
                        .Include(o => o.FundingCalls)
                        .Where(o =>
                        //o.User.UserId == user.UserId  && 
                        (
                                         //o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.PendingApprovalByFa.GetDescription().ToLower().Trim()
                                         o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbyHOD.GetDescription().ToLower().Trim()
                                         //|| o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbySIADirector.GetDescription().ToLower().Trim()
                                         //  || o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbyFundAdmin.GetDescription().ToLower().Trim()
                                         // || o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbyViceDean.GetDescription().ToLower().Trim()

                                         || o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.PendingApprovalByFa.GetDescription().ToLower().Trim()
                         ))
                        .Where(o => o.ReferenceNumber != null)
                        //  .Where(o => o.ApplicationStartDate >= DateTime.Now.AddMonths(-24)) // Filter for DateSubmitted within the last 24 months

                        .OrderByDescending(o => o.ReferenceNumber)
                        .ToListAsync();

                    applications.AddRange(res);






                    //  }
                }

                foreach (var application in applications)
                {
                    var fundingCall = application.FundingCalls;


                    if (fundingCall != null)
                    {
                        var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                        .ToListAsync();


                        fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                    }
                }



                return applications.OrderByDescending(o => o.ReferenceNumber).ToList();

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }

        }

        public async Task<List<Applications>> GetFbpProcessedApplications()
        {
            try
            {
                var res = await _context.Applications
                            .Include(o => o.ApplicationStatus)
                            .Include(o => o.Applicant)
                            .Include(o => o.FundingCalls)
                            .Where(o => o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbyFinancialBusinessPartner.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).ToListAsync();
                return res;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }

        }

        public async Task<List<Applications>> GetFundAdminProcessedApplications()
        {
            try
            {
                var res = await _context.Applications
                            .Include(o => o.ApplicationStatus)
                            .Include(o => o.Applicant)
                            .Include(o => o.FundingCalls)
                            .Where(o => o.ApplicationStatus.Status.ToLower().Trim() != ApplicationStatusEnum.ApprovedbyFundAdmin.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).OrderByDescending(c => c.ReferenceNumber).ToListAsync();


                foreach (var application in res)
                {
                    var fundingCall = application.FundingCalls;


                    if (fundingCall != null)
                    {
                        var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                        .ToListAsync();


                        fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                    }
                }

                return res;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }

        }

        public async Task<List<Applications>> GetNewViceDeanApplications(int userId)
        {
            try
            {
                var applications = new List<Applications>();

                var viceDeanDetails = await _userStoreDbContext.Users.Where(u => u.UserId == userId).FirstOrDefaultAsync();


                if (await (CheckIfPersonIsMEC(viceDeanDetails.HRPostNumber)))
                {
                    return applications;
                }


                if (string.IsNullOrEmpty(viceDeanDetails.HRPostNumber)) return applications;
                {
                    var viceDeanUsers = await _userStoreDbContext.Users.Where(u => u.LineManagerStaffNumber.ToLower().Trim() == viceDeanDetails.HRPostNumber.ToLower().Trim()).ToListAsync();

                    foreach (var user in viceDeanUsers)
                    {
                        var res = await _context.Applications
                            .Include(o => o.ApplicationStatus)
                            .Include(o => o.Applicant)
                            .Include(o => o.FundingCalls)
                            .Where(o => o.Applicant.UserId == user.UserId && o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbyHOD.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).OrderByDescending(c => c.ReferenceNumber).ToListAsync();

                        applications.AddRange(res);
                    }
                }

                foreach (var application in applications)
                {
                    var fundingCall = application.FundingCalls;


                    if (fundingCall != null)
                    {
                        var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                        .ToListAsync();


                        fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                    }
                }


                // return applications;

                return applications.OrderBy(c => c.ApplicationEndDate).ToList();

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }

        }

        public async Task<List<Applications>> GetSiaDirectorProcessedApplications()
        {
            try
            {
                var res = await _context.Applications
                            .Include(o => o.ApplicationStatus)
                            .Include(o => o.Applicant)
                            .Include(o => o.FundingCalls)
                            .Where(o => o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbySIADirector.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).OrderByDescending(o => o.ReferenceNumber).ToListAsync();

                foreach (var application in res)
                {
                    var fundingCall = application.FundingCalls;


                    if (fundingCall != null)
                    {
                        var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                        .ToListAsync();
                        fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                    }
                }

                return res;




            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }

        }

        public async Task<List<Applications>> GetViceDeanMyApplications(int userId)
        {
            try
            {
                var applications = new List<Applications>();

                var viceDeanDetails = await _userStoreDbContext.Users.Where(u => u.UserId == userId).FirstOrDefaultAsync();
                if (await (CheckIfPersonIsMEC(viceDeanDetails.HRPostNumber)))
                {
                    return applications;
                }

                if (string.IsNullOrEmpty(viceDeanDetails.HRPostNumber))
                    return applications.OrderBy(c => c.ApplicationEndDate).ToList();
                {
                    var viceDeanUsers = await _userStoreDbContext.Users.Where(u => u.ViceDeanStaffNumber.ToLower().Trim() == viceDeanDetails.HRPostNumber.ToLower().Trim()).ToListAsync();

                    foreach (var user in viceDeanUsers)
                    {
                        var res = await _context.Applications
                             .Include(o => o.ApplicationStatus)
                             .Include(o => o.Applicant)
                             .Include(o => o.FundingCalls)
                             .Where(o => o.Applicant.UserId == user.UserId && o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.PendingApproval.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).OrderByDescending(c => c.ApplicationEndDate).ToListAsync();

                        applications.AddRange(res);
                    }
                }

                foreach (var application in applications)
                {
                    var fundingCall = application.FundingCalls;


                    if (fundingCall != null)
                    {
                        var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                        .ToListAsync();


                        fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                    }
                }
                return applications.OrderByDescending(c => c.ReferenceNumber).ToList();

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<List<Applications>> GetViceDeanProcessedApplications(int userId)
        {
            try
            {
                var applications = new List<Applications>();

                var viceDeanDetails = await _userStoreDbContext.Users.Where(u => u.UserId == userId).FirstOrDefaultAsync();

                if (await (CheckIfPersonIsMEC(viceDeanDetails.HRPostNumber)))
                {
                    return applications;
                }

                if (string.IsNullOrEmpty(viceDeanDetails.HRPostNumber))
                    return applications.OrderBy(c => c.ApplicationEndDate).ToList();
                {
                    var viceDeanUsers = await _userStoreDbContext.Users.Where(u => u.ViceDeanStaffNumber.ToLower().Trim() == viceDeanDetails.HRPostNumber.ToLower().Trim()).ToListAsync();

                    foreach (var user in viceDeanUsers)
                    {
                        var res = await _context.Applications
                            .Include(o => o.ApplicationStatus)
                            .Include(o => o.Applicant)
                            .Include(o => o.FundingCalls)
                            .Where(o =>
                            //o.User.UserId == user.UserId && 
                            o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.PendingApprovalByFa.GetDescription().ToLower().Trim()
                            || o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbyViceDean.GetDescription().ToLower().Trim())
                            .Where(o => o.ReferenceNumber != null).OrderByDescending(c => c.ReferenceNumber).ToListAsync();

                        applications.AddRange(res);
                    }
                }


                foreach (var application in applications)
                {
                    var fundingCall = application.FundingCalls;


                    if (fundingCall != null)
                    {
                        var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                        .ToListAsync();


                        fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                    }
                }



                return applications
                    .DistinctBy(a => a.Id)
                    .OrderByDescending(c => c.ReferenceNumber).ToList();

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }

        }

        public async Task<List<Applications>> GetMyApplications(int userId)
        {



            var ids = await _userIdResolver.ResolveUserIdsAsync(userId);
            //var apps = await _context.Applications
            //            .Where(a => ids.Contains(a.User.UserId))
            //            .ToListAsync();


            var ids2 = await _userIdResolver.ResolveUserIdsAsync(userId); // e.g., [299, 3208]
            if (ids2 == null || ids2.Count == 0)
                return new List<Applications>();

            var idSet = new HashSet<int>(ids2);

            var query = _context.Applications
                .AsNoTracking()
                .Where(a => idSet.Contains(a.UserId.Value))
                .Include(a => a.ApplicationStatus)
                .Include(a => a.Applicant)
                .Include(a => a.FundingCalls)
                .OrderByDescending(a => a.ApplicationEndDate);


            var sql = query.ToQueryString();
            var res = await query.ToListAsync();

            //var res = await _context.Applications
            //    .Include(o => o.ApplicationStatus)
            //    .Include(o => o.User)
            //    .Include(o => o.FundingCalls)
            //    .Where(o => o.User.UserId == userId)
            //    .OrderByDescending(c => c.ApplicationEndDate).ToListAsync();


            // foreach (var application in query)
            //  {
            //                     var fundingCall = application.FundingCalls;


            //                     if (fundingCall != null)
            //                     {
            //                         var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
            //                                         .ToListAsync();


            //                         fundingCall.FundingCallProjects =await GetApplicationProjectsByApplicationId(application.Id);

            //                     }
            //                 }

            //                         foreach (var application in res)
            //                 {
            //                     var fundingCall = application.FundingCalls;


            //                     if (fundingCall != null)
            //                     {
            //                         var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
            //                                         .ToListAsync();


            //                         fundingCall.FundingCallProjects =await GetApplicationProjectsByApplicationId(application.Id);

            //                     }
            //}



            foreach (var application in res)
            {
                var fundingCall = application.FundingCalls;
                if (fundingCall != null)
                {
                    // Example of awaited work:
                    var appProjects = await _context.ApplicationsProjects
                        .Where(fc => fc.ApplicationsId == application.Id)
                        .ToListAsync();

                    fundingCall.FundingCallProjects =
                        await GetApplicationProjectsByApplicationId(application.Id);
                }
            }

            return res.OrderByDescending(c => c.ApplicationEndDate).ToList();
        }

        public async Task<string> GetApprovedAs(int userId)
        {
            var res = await _context.TemporaryApproverApplications
                .Where(o => o.User.UserId == userId).Select(c => c.ApprovedAs).FirstOrDefaultAsync();
            return res;
        }

        public async Task<List<Applications>> GetInProgressApplications()
        {
            var res = await _context.Applications
                .Include(o => o.ApplicationStatus)
                .Include(o => o.Applicant)
                .Include(o => o.FundingCalls)
                .Where(o => o.ReferenceNumber != null).OrderByDescending(c => c.ReferenceNumber).ToListAsync();
            return res;
        }

        public async Task<List<Applications>> GetTemporaryApproverApplications(int userId)
        {
            var applicationsList = new List<Applications>();

            var temporaryApproverApplications = await _context.TemporaryApproverApplications.Where(s => s.User.UserId == userId).Include(c => c.User).Include(a => a.Applications).ToListAsync();

            foreach (var item in temporaryApproverApplications)
            {
                var application = await _context.Applications.Include(c => c.ApplicationStatus).Include(c => c.Applicant).Include(c => c.FundingCalls).Where(a => a.Id == item.Applications.Id).Where(c => c.ReferenceNumber != null).FirstOrDefaultAsync();
                applicationsList.Add(application);
            }

            return applicationsList;

        }

        public async Task<Applications> Add(ApplicationDetailsViewModel model)
        {
            try
            {
                var user = await _context.Users.FirstOrDefaultAsync(u => u.UserId == model.UserId);
                var status = await _context.ApplicationStatus.FirstOrDefaultAsync(s => s.Status.ToLower() == ApplicationStatusEnum.Incomplete.GetDescription().ToLower());
                var fundingCall = await _context.FundingCalls.FirstOrDefaultAsync(f => f.Id == model.FundingCallDetailsId);

                if (user == null || fundingCall == null) return null;
                var applicant = new Applications
                {
                    Applicant = user,
                    FundingCalls = fundingCall,
                    ApplicationStatus = status,
                    LastSavedStep = model.LastSavedStep,
                    ApplicationStartDate = model.StartDate,
                    ApplicantCategory = model.ApplicantCategory,
                    AppointmentCategory = model.AppointmentCategory,
                    FundingStartDate = model.FundingStartDate,
                    FundingEndDate = model.FundingEndDate,
                    CostCentreName = model.CostCentreName,
                    CostCentreNumber = model.CostCentreNumber,
                    PreviousFundingYear = model.PreviousFundingYear,
                    PreviousFundingAmount = model.PreviousFundingAmount,
                    PreviousFundingOutcome = model.PreviousFundingOutcome
                };

                await _context.Applications.AddAsync(applicant);

                await _context.SaveChangesAsync();

                return applicant;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }



        public async Task<Applications> AddNewApplicationV2(ApplicationDetailsViewModel model, User user)
        {
            try
            {
                var status = await _context.ApplicationStatus.FirstOrDefaultAsync(s => s.Status.ToLower() == ApplicationStatusEnum.Incomplete.GetDescription().ToLower());
                var fundingCall = await _context.FundingCalls.FirstOrDefaultAsync(f => f.Id == model.FundingCallDetailsId);

                if (fundingCall == null) return null;

                var applicant = new Applications
                {
                    UserId = null,
                    FundingCalls = fundingCall,
                    ApplicationStatus = status,
                    LastSavedStep = model.LastSavedStep,
                    ApplicationStartDate = model.StartDate,
                    ApplicantCategory = model.ApplicantCategory,
                    AppointmentCategory = model.AppointmentCategory,
                    FundingStartDate = model.FundingStartDate,
                    FundingEndDate = model.FundingEndDate,
                    CostCentreName = model.CostCentreName,
                    CostCentreNumber = model.CostCentreNumber,
                    PreviousFundingYear = model.PreviousFundingYear,
                    PreviousFundingAmount = model.PreviousFundingAmount,
                    PreviousFundingOutcome = model.PreviousFundingOutcome,
                    ApplicantUserStoreUserId = user.UserId,
                    Username = user.Username
                };

                await _context.Applications.AddAsync(applicant);
                await _context.SaveChangesAsync();

                return applicant;
            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<Applications> GetIncompleteApplicationByFundingIdUserId(int fundingCallId, int userId)
        {
            try
            {
                if (fundingCallId == 0 || userId == 0) return null;
                var application = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.Applicant.UserId == userId && f.FundingCalls.Id == fundingCallId && f.ApplicationStatus.Status.ToLower() == ApplicationStatusEnum.Incomplete.GetDescription().ToLower());

                return application;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        //new

        public async Task<Applications> GetIncompleteApplicationByFundingIdUserAsync(int fundingCallId, int applicantUserStoreUserId, string username, string staffNumber)
        {
            try
            {
                if (fundingCallId <= 0 || applicantUserStoreUserId <= 0)
                    return null;

                username = username?.Trim().ToLower();
                staffNumber = staffNumber?.Trim();

                var incompleteStatus = ApplicationStatusEnum.Incomplete.GetDescription();

                int? legacyUserId = null;

                if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(staffNumber))
                {
                    legacyUserId = await _context.Users
                        .Where(u => u.Username == username && u.StaffNumber == staffNumber)
                        .Select(u => (int?)u.UserId)
                        .FirstOrDefaultAsync();
                }

                var application = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .FirstOrDefaultAsync(f =>
                        f.FundingCallsId == fundingCallId &&
                        f.ApplicationStatus.Status == incompleteStatus &&
                        (
                            f.ApplicantUserStoreUserId == applicantUserStoreUserId
                            ||
                            (legacyUserId.HasValue && f.UserId == legacyUserId.Value)
                        ));

                return application;
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving incomplete application.", ex);
            }
        }


        public async Task<Applications> GetCompleteApplicationByFundingIdUserId(int fundingCallId, int userId)
        {
            try
            {
                if (fundingCallId == 0 || userId == 0) return null;
                var application = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.Applicant.UserId == userId && f.FundingCalls.Id == fundingCallId && f.ApplicationStatus.Status.ToLower() != ApplicationStatusEnum.Incomplete.GetDescription().ToLower());

                return application;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<Applications> GetCompleteApplicationByFundingIdUsername(int fundingCallId, string username)
        {
            try
            {
                if (fundingCallId == 0 || string.IsNullOrEmpty(username)) return null;
                var application = await _context.Applications.Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.Username == username && f.FundingCalls.Id == fundingCallId && f.ApplicationStatus.Status.ToLower() != ApplicationStatusEnum.Incomplete.GetDescription().ToLower());

                return application;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<Applications> DownloadCompleteApplications(int applicationId)
        {
            try
            {
                if (applicationId == 0) return null;
                var application = await _context.Applications.Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.Id == applicationId && f.ApplicationStatus.Status.ToLower() != ApplicationStatusEnum.Incomplete.GetDescription().ToLower());
                if (application.ApplicantUserStoreUserId != null)
                {
                    application.UserStoreUser = await _userStoreDbContext.Users.FirstOrDefaultAsync(u => u.UserId == application.ApplicantUserStoreUserId);
                }
                else
                {
                    application.Applicant = await _context.Users.FirstOrDefaultAsync(u => u.UserId == application.UserId);
                }
                return application;
            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<List<Applications>> GetCompleteApplicationsByUserName(int userId)
        {
            try
            {
                if (userId == 0) return null;
                var user = await _userStoreDbContext.Users.FirstOrDefaultAsync(u => u.UserId == userId);

                if (user == null) return null;
                var application = await _context.Applications.Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).Where(f => f.Applicant.UserId == user.UserId && f.ApplicationStatus.Status.ToLower() != ApplicationStatusEnum.Incomplete.GetDescription().ToLower()).ToListAsync();

                return application;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<List<Applications>> GetIncompleteApplicationsByUserName(int userId)
        {
            try
            {
                if (userId == 0) return null;
                var user = await _userStoreDbContext.Users.FirstOrDefaultAsync(u => u.UserId == userId);

                if (user == null) return null;
                var application = await _context.Applications.Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).Where(f => f.Applicant.UserId == user.UserId && f.ApplicationStatus.Status.ToLower() == ApplicationStatusEnum.Incomplete.GetDescription().ToLower()).ToListAsync();

                return application;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<Applications> Update(ApplicationDetailsViewModel model)
        {
            try
            {
                //UpdateWorkFlowRefId();

                if (model.Id == 0) return null;
                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.Id == model.Id);

                var applicantIgnored = entity.Applicant;
                if (applicantIgnored != null && _context.Entry(applicantIgnored).State != EntityState.Detached)
                {
                    _context.Entry(applicantIgnored).State = EntityState.Detached;
                }

                var currUserId = entity.ApplicantUserStoreUserId ?? entity?.UserId;

                if (entity.ApplicantUserStoreUserId != null)
                {
                    var applicant = _userStoreDbContext.Users.Where(u => u.UserId == (int)entity.ApplicantUserStoreUserId).FirstOrDefault();

                    if (applicant == null)
                    {
                        applicantIgnored = _context.Users.Where(u => u.UserId == (int)entity.ApplicantUserStoreUserId).FirstOrDefault();
                    }
                    else
                    {
                        applicantIgnored = new User
                        {
                            UserId = (int)currUserId
                        };
                    }
                }

                var user = applicantIgnored;

                if (user == null)
                {
                    user = new User();
                    user.UserId = int.Parse(entity.ApplicantUserStoreUserId.ToString());
                }
                var fundingCall = await _context.FundingCalls.FirstOrDefaultAsync(f => f.Id == model.FundingCallDetailsId);
                var end = new DateTime(0001, 01, 01);


                var executiveManagementDesc = EmployeePersonTypeEnum.ExecutiveManagement.GetDescription().Trim().ToLower();
                var viceDeanDesc = EmployeePersonTypeEnum.ViceDean.GetDescription().Trim().ToLower();
                var directorDesc = EmployeePersonTypeEnum.Director.GetDescription().Trim().ToLower();

                // Normalize input strings

                var hodPersonType = user?.HodPersonType?.Trim().ToLower();
                var viceDeanPersonType = user?.ViceDeanPersonType?.Trim().ToLower();
                var position = user?.Position?.Trim().ToLower();


                if (entity == null) return null;
                {
                    if (model.LastSavedStep.ToLower().Trim() == ApplicationStepsEnum.ApplicantDetails.GetDescription().ToLower().Trim())
                    {
                        var status = await _context.ApplicationStatus.FirstOrDefaultAsync(s => s.Status.ToLower() == ApplicationStatusEnum.Incomplete.GetDescription().ToLower());

                        entity.Applicant = user;
                        entity.FundingCalls = fundingCall;
                        entity.ApplicationStatus = status;
                        entity.LastSavedStep = model.LastSavedStep;
                        entity.ApplicationStartDate = model.StartDate;
                        entity.ApplicantCategory = model.ApplicantCategory;
                        entity.AppointmentCategory = model.AppointmentCategory;
                        entity.FundingStartDate = model.FundingStartDate == end ? entity.FundingStartDate : model.FundingStartDate;
                        entity.FundingEndDate = model.FundingEndDate == end ? entity.FundingEndDate : model.FundingEndDate;
                        entity.CostCentreName = model.CostCentreName;
                        entity.CostCentreNumber = model.CostCentreNumber;

                        entity.PreviousFundingYear = model.PreviousFundingYear;
                        entity.PreviousFundingAmount = model.PreviousFundingAmount;
                        entity.PreviousFundingOutcome = model.PreviousFundingOutcome;
                        entity.LastModifiedDate = DateTime.Now;

                        await _context.SaveChangesAsync();
                    }

                    if (model.LastSavedStep.Trim().Equals(ApplicationStepsEnum.ApproveProjects.GetDescription().Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        entity.LastSavedStep = model.LastSavedStep;

                        var applicationsProjects = _context.ApplicationsProjects.Where(c => c.ApplicationsId == entity.Id).ToList();

                        if (applicationsProjects.Any())
                        {
                            _context.ApplicationsProjects.RemoveRange(applicationsProjects);
                        }

                        if (model.ProjectId?.Any() == true)
                        {
                            foreach (var projectId in model.ProjectId.Distinct())
                            {
                                _context.ApplicationsProjects.Add(new ApplicationsProjects
                                {
                                    ProjectsId = Convert.ToInt32(projectId),
                                    ApplicationsId = entity.Id
                                });
                            }
                        }

                        await _context.SaveChangesAsync();
                        entity.Applicant = user;
                    }

                    if (model.LastSavedStep.ToLower().Trim() == ApplicationStepsEnum.ImprovementOfStaffQualifications.GetDescription().ToLower().Trim())
                    {
                        entity.LastSavedStep = model.LastSavedStep;
                        entity.StudyingTowards = model.StudyingTowards;
                        entity.PlannedGraduationYear = model.PlannedGraduationYear;
                        entity.FirstYearRegistration = model.FirstYearRegistration;
                        if (model.AppointmentOption != null)
                            entity.AppointmentOption = model.AppointmentOption[0] != null
                                ? model.AppointmentOption[0]
                                : "";
                        entity.Describe = model.Describe;
                        if (model.SupportRequired != null)
                            entity.SupportRequired = model.SupportRequired[0] != null ? model.SupportRequired[0] : "";
                        entity.AppointmentDescribe = model.AppointmentDescribe;

                        await _context.SaveChangesAsync();

                        var supportRequiredList = new List<string>();
                        if (model.SupportRequired != null)
                            foreach (var s in model.SupportRequired)
                            {
                                var supportList = s.Split(",");
                                foreach (var prj in supportList)
                                {
                                    if (!supportRequiredList.Contains(prj))
                                    {
                                        supportRequiredList.Add(prj);
                                    }
                                }
                            }


                        if (supportRequiredList?.Any() == true)

                        {
                            var supportReqList = await _context.ApplicationSupportRequired.Where(s => s.ApplicationsId == model.Id).ToListAsync();

                            foreach (var items in supportReqList)
                            {
                                _context.ApplicationSupportRequired.Remove(items);
                                await _context.SaveChangesAsync();
                            }


                            foreach (var item in supportRequiredList)
                            {
                                var reqList = await _context.SupportRequired.FirstOrDefaultAsync(s => s.Description.ToLower().Trim() == item.ToLower().Trim());

                                if (reqList == null) continue;
                                if (reqList.Id != 0)
                                {
                                    _context.AddRange(new ApplicationSupportRequired { SupportRequiredId = Convert.ToInt32(reqList.Id), ApplicationsId = model.Id });
                                }
                            }
                        }

                        await _context.SaveChangesAsync();

                    }

                    if (model.LastSavedStep.ToLower().Trim() == ApplicationStepsEnum.ImproveStaffResearch.GetDescription().ToLower().Trim())
                    {
                        entity.LastSavedStep = model.LastSavedStep;
                        entity.FinancialSupport = model.FinancialSupport[0] != null ? model.FinancialSupport[0] : "";
                        entity.Applicant = user;

                        await _context.SaveChangesAsync();
                    }

                    if (model.LastSavedStep.ToLower().Trim() == ApplicationStepsEnum.SupportingDocuments.GetDescription().ToLower().Trim())
                    {
                        entity.LastSavedStep = model.LastSavedStep;

                        await _context.SaveChangesAsync();
                    }

                    if (model.LastSavedStep.ToLower().Trim() == ApplicationStepsEnum.CareerDevelopment.GetDescription().ToLower().Trim())
                    {
                        entity.Applicant = user;
                        entity.LastSavedStep = model.LastSavedStep;
                        entity.CareerFinancialSupport = model.CareerFinancialSupport[0] != null ? model.CareerFinancialSupport[0] : "";
                        entity.CareerTeachingRelief = model.CareerTeachingRelief[0] != null ? model.CareerTeachingRelief[0] : "";

                        await _context.SaveChangesAsync();

                        var careerTeachingReliefList = new List<string>();
                        if (model.CareerTeachingRelief[0] != null)
                        {
                            foreach (var s in model.CareerTeachingRelief)
                            {
                                var teachingList = s.Split(",");
                                foreach (var prj in teachingList)
                                {
                                    if (!careerTeachingReliefList.Contains(prj))
                                    {
                                        careerTeachingReliefList.Add(prj);
                                    }
                                }
                            }

                            if (careerTeachingReliefList?.Any() == true)
                            {
                                var supportReqList = await _context.ApplicationSupportRequired.Where(s => s.ApplicationsId == model.Id).ToListAsync();

                                foreach (var items in supportReqList)
                                {
                                    _context.ApplicationSupportRequired.Remove(items);
                                    await _context.SaveChangesAsync();
                                }


                                foreach (var item in careerTeachingReliefList)
                                {
                                    var reqList = await _context.SupportRequired.FirstOrDefaultAsync(s => s.Description.ToLower().Trim() == item.ToLower().Trim());

                                    if (reqList == null) continue;
                                    if (reqList.Id != 0)
                                    {
                                        _context.AddRange(new ApplicationSupportRequired { SupportRequiredId = Convert.ToInt32(reqList.Id), ApplicationsId = model.Id });
                                    }
                                }
                            }

                            await _context.SaveChangesAsync();
                        }
                        var careerFinancialSupportList = new List<string>();

                        if (model.CareerFinancialSupport[0] != null)
                        {
                            foreach (var u in model.CareerFinancialSupport)
                            {
                                var teachingList = u.Split(",");
                                foreach (var prj in teachingList)
                                {
                                    if (!careerFinancialSupportList.Contains(prj))
                                    {
                                        careerFinancialSupportList.Add(prj);
                                    }
                                }
                            }

                            if (careerFinancialSupportList?.Any() == true)
                            {
                                var supportReqList = await _context.ApplicationSupportRequired.Where(s => s.ApplicationsId == model.Id).ToListAsync();

                                foreach (var items in supportReqList)
                                {
                                    _context.ApplicationSupportRequired.Remove(items);
                                    await _context.SaveChangesAsync();
                                }


                                foreach (var item in careerFinancialSupportList)
                                {
                                    var reqList = await _context.SupportRequired.FirstOrDefaultAsync(s => s.Description.ToLower().Trim() == item.ToLower().Trim());

                                    if (reqList == null) continue;
                                    if (reqList.Id != 0)
                                    {
                                        _context.AddRange(new ApplicationSupportRequired { SupportRequiredId = Convert.ToInt32(reqList.Id), ApplicationsId = model.Id });
                                    }
                                }
                            }

                            await _context.SaveChangesAsync();
                        }
                    }

                    if (model.LastSavedStep.ToLower().Trim() !=
                        ApplicationStepsEnum.FinalStep.GetDescription().ToLower().Trim()) return entity;
                    ApplicationStatus finalStatus = new ApplicationStatus();
                    {
                        _workFlowIntegration.Options = _options;
                        _workFlowIntegration.WorkflowDefinitionName = _options.WorkflowDefinitionName;

                        var workflowInstanceResource = new WorkflowInstanceResource();
                        var res = _workFlowIntegration.IsWorkFlowSetUp();
                        if (res != null)
                        {

                            var workFlowInst = new CreateWorkflowInstanceResource
                            {
                                CreatedBy = entity.Applicant.Username,
                                WorkflowDefinitionId = res.WorkflowDefinitionId
                            };
                            workflowInstanceResource = await _workFlowIntegration.CreateWorkflowInstance(workFlowInst);
                        }

                        var sendFundAdminEmail = false;
                        if (entity.RFIByFundAdmin == "Yes")
                        {
                            if (entity.DHETFundsRequested == model.DHETFundsRequested || float.Parse(entity.DHETFundsRequested, CultureInfo.InvariantCulture.NumberFormat) > float.Parse(model.DHETFundsRequested, CultureInfo.InvariantCulture.NumberFormat))
                            {
                                finalStatus = await _context.ApplicationStatus.FirstOrDefaultAsync(s => s.Status.ToLower() == ApplicationStatusEnum.ApprovedbyViceDean.GetDescription().ToLower());
                                sendFundAdminEmail = true;
                            }
                        }
                        else
                        {
                            finalStatus = await _context.ApplicationStatus.FirstOrDefaultAsync(s => s.Status.ToLower() == ApplicationStatusEnum.PendingApproval.GetDescription().ToLower());

                        }


                        if (await IsHodMec(user, entity))
                        {
                            finalStatus = await _context.ApplicationStatus.FirstOrDefaultAsync(s =>
                                s.Status.Trim().ToLower() == ApplicationStatusEnum.PendingApprovalByFa.GetDescription().Trim().ToLower());
                        }
                        else
                        {
                            finalStatus = await _context.ApplicationStatus.FirstOrDefaultAsync(s =>
                                s.Status.Trim().ToLower() == ApplicationStatusEnum.PendingApprovalByHod.GetDescription().Trim().ToLower());

                        }


                        if (entity.ApplicationStatus.Status == ApplicationStatusEnum.ApprovedbyHOD.GetDescription().Trim().ToLower())
                        {

                            if (await IsViceDeanMec(user, entity))
                            {
                                finalStatus = await _context.ApplicationStatus.FirstOrDefaultAsync(s =>
                                    s.Status.Trim().ToLower() == ApplicationStatusEnum.PendingApprovalByFa.GetDescription().Trim().ToLower());
                            }
                            else
                            {
                                finalStatus = await _context.ApplicationStatus.FirstOrDefaultAsync(s =>
                                    s.Status.Trim().ToLower() == ApplicationStatusEnum.PendingApprovalByHod.GetDescription().Trim().ToLower());

                            }
                        }


                        entity.LastSavedStep = model.LastSavedStep;
                        entity.FinancialMotivation = model.FinancialMotivation;
                        entity.ApplicantProgress = model.ApplicantProgress;
                        entity.OutputMeasure = model.OutputMeasure;
                        entity.FacultyContibution =
                            model.FacultyContibution == ".00" ? "0.00" : model.FacultyContibution;
                        entity.DepartmentContribution = model.DepartmentContribution == ".00"
                            ? "0.00"
                            : model.DepartmentContribution;
                        entity.ResearchFundsContribution = model.ResearchFundsContribution == ".00"
                            ? "0.00"
                            : model.ResearchFundsContribution;
                        entity.DHETFundsRequested = model.DHETFundsRequested;
                        entity.TotalCost = model.TotalCost;
                        entity.ReferenceNumber = model.ReferenceNumber;
                        entity.ApplicationEndDate = DateTime.Now;
                        entity.ApplicationStatus = finalStatus;
                        entity.ReferenceId = workflowInstanceResource?.Id ?? Guid.Empty;
                        entity.RFIByFundAdmin = "No";
                        entity.SubmittedDate = DateTime.Now;
                        entity.LastModifiedDate = DateTime.Now;
                        entity.OtherFunding = model.OtherFunding == ".00" ? "0.00" : model.OtherFunding;


                        await _context.SaveChangesAsync();

                        if (workflowInstanceResource == null)
                            _ = UpdateWorkflowReferenceId(entity.Id);

                        var lstApprover = new List<ApplicationApproversViewModel>();

                        /* if (finalStatus.Status.ToLower() == ApplicationStatusEnum.PendingApprovalByFa.GetDescription().ToLower())
                         {
                             _emailSentRepository.SendNotificationEmail(model, user, entity, "Applicant",
                                 "New Application Submitted - Applicant", "NewApplicationSubmitted", lstApprover,
                                 "");
                             _emailSentRepository.SendNotificationEmail(model, user, entity, "Fund Administrator",
                                 "New Application Received - Fund Administrator ", "ApplicationFundingAdminReceivedEmail",
                                 GetApproverDetailsByStaffNo(entity,
                                     AssignableUserRoles.FundAdministrator.GetDescription().ToLower().Trim(),
                                     model.LastModifierUsername), "");
                         }
                         else
                         {


                             //  if (sendFundAdminEmail == false)
                             //   {
                             _emailSentRepository.SendNotificationEmail(model, user, entity, "Applicant",
                                 "New Application Submitted - Applicant", "NewApplicationSubmitted", lstApprover,
                                 "");
                             _emailSentRepository.SendNotificationEmail(model, user, entity, "HOD",
                                 "New Application Received - First Line Manager ", "NewApplicationHODReceived",
                                 GetApproverDetailsByStaffNo(entity,
                                     AssignableUserRoles.HOD.GetDescription().ToLower().Trim(),
                                     model.LastModifierUsername), "");
                             //    }
                             //else
                             //{
                             //    _emailSentRepository.SendNotificationEmail(model, user, entity, "HOD",
                             //        "New Application Received - HOD ", "NewApplicationHODReceived",
                             //        GetApproverDetailsByStaffNo(entity,
                             //            AssignableUserRoles.HOD.GetDescription().ToLower().Trim(),
                             //            model.LastModifierUsername), "");
                             //}
                         }*/
                    }


                }

                return entity;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<Applications> UpdateAmountApproved(UpdateApplicationStatusResource statusUpdateModel)
        {
            try
            {
                if (statusUpdateModel.ApplicationId == 0) return null;
                var application = _context.Applications.Include(c => c.FundingCalls).Include(c => c.Applicant).Include(c => c.ApplicationStatus).FirstOrDefault(u => u.Id == statusUpdateModel.ApplicationId);
                var userName = _userStoreDbContext.Users.FirstOrDefault(u => u.Username.ToLower().Trim() == statusUpdateModel.CurrentUsername.ToLower().Trim());

                if (userName != null)
                {
                    var fullName = userName.Name + " " + userName.Surname;


                    if (application == null) return null;
                    application.ApprovedAmount = statusUpdateModel.ApprovedAmount;
                    application.FundAdminApprovedAmount = statusUpdateModel.FundAdminApprovedAmount;
                    application.LastModifierUsername = fullName;
                }

                if (application == null) return application;
                application.FundAdminComment = statusUpdateModel.FundAdminComment;
                application.RFIByFundAdmin = statusUpdateModel.StatusName.ToLower() == ApplicationStatuesConstants.ReturnedRorInfo.ToLower()
                        ? "Yes"
                        : "No";
                await _context.SaveChangesAsync();

                if (statusUpdateModel.StatusName == "Approved")
                {
                    createBudgetTransaction(application);
                }

                return application;
            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        private async void createBudgetTransaction(Applications application)
        {
            var project = _context.ApplicationsProjects.Where(ap => ap.ApplicationsId == application.Id).FirstOrDefault();
            var fundingBudgetLedger = new FundingBudgetLedger();
            fundingBudgetLedger.FundingCallId = application.FundingCallsId;
            fundingBudgetLedger.ProjectId = project.ProjectsId;
            fundingBudgetLedger.ApplicationId = application.Id;
            fundingBudgetLedger.UserId = application.UserId;
            fundingBudgetLedger.TransactionAmount = Convert.ToDecimal(application.FundAdminApprovedAmount.Replace(",", "")) * -1;
            fundingBudgetLedger.TransactionDate = DateTime.Now;
            fundingBudgetLedger.Description = "Fund admin approved amount";
            _context.FundingBudgetLedger.Add(fundingBudgetLedger);
            await _context.SaveChangesAsync();
        }


        public async Task<Applications> UpdateSiaAmountApproved(UpdateApplicationStatusResource statusUpdateModel)
        {
            try
            {
                if (statusUpdateModel.ApplicationId == 0) return null;
                var application = _context.Applications.Include(c => c.FundingCalls).Include(c => c.Applicant).Include(c => c.ApplicationStatus).FirstOrDefault(u => u.Id == statusUpdateModel.ApplicationId);
                var userName = _userStoreDbContext.Users.FirstOrDefault(u => u.Username.ToLower().Trim() == statusUpdateModel.CurrentUsername.ToLower().Trim());
                if (userName != null)
                {
                    var fullName = userName.Name + " " + userName.Surname;

                    if (application != null)
                    {
                        application.ApprovedAmount = statusUpdateModel.ApprovedAmount;
                        application.LastModifierUsername = fullName;
                        application.SIAComment = statusUpdateModel.SIAComment;
                        application.FundAdminApprovedAmount = statusUpdateModel.StatusName == "Returned for Info" ? "0.00" : application.FundAdminApprovedAmount;
                        application.FundAdminComment = statusUpdateModel.StatusName == "Returned for Info" ? null : application.FundAdminComment;

                        await _context.SaveChangesAsync();
                    }
                }

                var model = new ApplicationDetailsViewModel();

                if (application == null) return null;
                model.Id = application.Id;
                model.ApprovedAmount = application.ApprovedAmount;
                model.FundAdminApprovedAmount = application.FundAdminApprovedAmount;
                model.FundAdminComment = application.FundAdminComment;
                model.ReferenceNumber = application.ReferenceNumber;
                model.SIAComment = application.SIAComment;
                model.FundingCallDetailsId = application.FundingCalls.Id;

                // Send Award Letter Ready email when SIA Director approves
                //if (statusUpdateModel.StatusName?.ToLower() == "approved")
                //{
                //    try
                //    {
                //        var emailModel = new ApplicationDetailsViewModel
                //        {
                //            Id = application.Id,
                //            ReferenceNumber = application.ReferenceNumber,
                //            UserId = application.Applicant?.UserId ?? 0,
                //            FundingCallDetailsId = application.FundingCalls?.Id ?? 0,
                //            ApprovedAmount = application.ApprovedAmount,
                //            FundAdminApprovedAmount = application.FundAdminApprovedAmount
                //        };

                //        await _emailSentRepository.SendAwardLetterReadyEmail(emailModel);
                //    }
                //    catch (Exception emailEx)
                //    {
                //        SaveErrorLog("UpdateSiaAmountApproved", "Error sending award letter ready email: " + emailEx.Message, application.ReferenceNumber);
                //    }
                //}
                return application;
            }
            catch (Exception msg)
            {
                throw new NotImplementedException("Error: " + msg.ToString());
            }
        }

        public async Task<List<Applications>> GetAllApplicationsByUserId(int userId)
        {
            try
            {
                if (userId == 0) return null;
                var user = await _userStoreDbContext.Users.FirstOrDefaultAsync(u => u.UserId == userId);

                if (user == null) return null;
                var application = await _context.Applications.Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).Where(f => f.Applicant.UserId == user.UserId && f.ApplicationStatus.Status.ToLower() != ApplicationStatusEnum.Incomplete.GetDescription().ToLower() && f.ReferenceNumber != null).ToListAsync();
                return application;
            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<List<Applications>> FilterGetMyApplications(SearchApplicationViewModel model)
        {
            var res = await _context.Applications
                .Include(o => o.ApplicationStatus)
                .Include(o => o.Applicant)
                .Include(o => o.FundingCalls)
                .Where(o => o.Applicant.UserId == model.UserId).ToListAsync();

            if (!string.IsNullOrEmpty(model.FundingCallName))
            {
                res = res.Where(x => x.FundingCalls.FundingCallName.ToLower().Contains(model.FundingCallName.ToLower())).ToList();

            }

            if (model.StatusId != 0)
            {
                res = res.Where(x => x.ApplicationStatus.ApplicationStatusId == model.StatusId).ToList();

            }

            if (!string.IsNullOrEmpty(model.RefferenceNumber))
            {
                res = res.Where(x => x.ReferenceNumber == model.RefferenceNumber).ToList();

            }
            foreach (var application in res)
            {
                var fundingCall = application.FundingCalls;


                if (fundingCall != null)
                {
                    var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                    .ToListAsync();


                    fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                }
            }
            return res;
        }

        public async Task<List<Applications>> GetNewApplications()
        {
            var res = await _context.Applications
                .Include(o => o.ApplicationStatus)
                .Include(o => o.Applicant)
                .Include(o => o.FundingCalls)
                .Where(o => o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.PendingApproval.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).ToListAsync();
            return res;
        }

        private async Task<List<Projects>> GetApplicationProjectsByApplicationId(int applicationId)
        {

            var allProjects = await _context.Projects.Select(p => new { p.Id, p.ProjectName }).ToListAsync();

            var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == applicationId)
                                       .ToListAsync();

            var lstPrj = new List<Projects>();

            if (applicationId == 3484)
            {
                int i = 0;
            }
            try
            {
                if (appProjects.Count > 0)
                {
                    var sb = new StringBuilder();
                    // Corrected type


                    foreach (var appProject in appProjects)
                    {

                        var ProjectDetails = allProjects.FirstOrDefault(p => p.Id == appProject.ProjectsId);


                        if (ProjectDetails != null)
                        {

                            var prj = new Projects();
                            prj.ProjectName = ProjectDetails.ProjectName;
                            prj.Id = ProjectDetails.Id;

                            lstPrj.Add(prj);
                        }
                    }
                }

                return lstPrj;
            }
            catch (Exception ex)
            {

                return lstPrj;
            }
        }

        public async Task<List<Applications>> GetNewFundingAdminApplications()
        {
            var allProjects = await _context.Projects.Select(p => new { p.Id, p.ProjectName }).ToListAsync();


            var res = await _context.Applications
                .Include(o => o.ApplicationStatus)
                .Include(o => o.Applicant)
                .Include(o => o.FundingCalls)
                .OrderByDescending(c => c.LastModifiedDate).ThenBy(c => c.ApplicationEndDate).Where(o => o.ReferenceNumber != null).ToListAsync();

            //return res;

            List<Applications> updatedApplications = new List<Applications>();



            foreach (var application in res)
            {

                var fundingCalls = application.FundingCalls;

                if (fundingCalls != null)
                {
                    // Fetch new projects assigned to the current application
                    var newProjects = await GetApplicationProjectsByApplicationId(application.Id);

                    if (application.ReferenceNumber == "202500082")
                    {
                        int aa = 0; // Debugging
                    }


                    // Ensure FundingCallProjects is initialized for the current FundingCall
                    if (fundingCalls.FundingCallProjects == null)
                    {
                        fundingCalls.FundingCallProjects = new List<Projects>();
                    }
                    else
                    {
                        // Clear the old projects (if needed)
                        fundingCalls.FundingCallProjects.Clear();
                    }

                    // Add only the new projects for this application
                    //fundingCalls.FundingCallProjects.AddRange(newProjects);


                    //Create a new instance of the application to avoid reference issues
                    var updatedApplication = new Applications
                    {
                        Id = application.Id,
                        ApplicationStatus = application.ApplicationStatus,
                        Applicant = application.Applicant,
                        FundingCalls = new FundingCalls
                        {
                            Id = application.FundingCalls.Id,
                            FundingCallName = application.FundingCalls.FundingCallName,
                            FundingBudget = application.FundingCalls.FundingBudget,
                            ShortDescription = application.FundingCalls.ShortDescription,
                            OpeningDate = application.FundingCalls.OpeningDate,
                            ClosingDate = application.FundingCalls.ClosingDate,
                            AmendedClosingDate = application.FundingCalls.AmendedClosingDate,
                            CreatedDate = application.FundingCalls.CreatedDate,
                            CreatedBy = application.FundingCalls.CreatedBy,
                            ModifiedBy = application.FundingCalls.ModifiedBy,
                            ModifiedDate = application.FundingCalls.ModifiedDate,
                            FundingCallProjects = newProjects
                        },
                        FundingStartDate = application.FundingStartDate,
                        FundingEndDate = application.FundingEndDate,
                        ApplicantCategory = application.ApplicantCategory,
                        ApplicantProgress = application.ApplicantProgress,
                        AppointmentCategory = application.AppointmentCategory,
                        LastSavedStep = application.LastSavedStep,

                        //Improvement of Staff Qualifications Step
                        StudyingTowards = application.StudyingTowards,
                        FirstYearRegistration = application.FirstYearRegistration,
                        PlannedGraduationYear = application.PlannedGraduationYear,
                        Describe = application.Describe,
                        AppointmentDescribe = application.AppointmentDescribe,
                        SupportRequired = application.SupportRequired,
                        AppointmentOption = application.SupportRequired,
                        FinancialSupport = application.FinancialSupport,
                        CareerFinancialSupport = application.FinancialSupport,
                        CareerTeachingRelief = application.CareerTeachingRelief,

                        //Final Step
                        FinancialMotivation = application.FinancialMotivation,
                        OutputMeasure = application.OutputMeasure,
                        FacultyContibution = application.FacultyContibution,
                        DepartmentContribution = application.DepartmentContribution,
                        OtherFunding = application.OtherFunding,
                        ResearchFundsContribution = application.ResearchFundsContribution,
                        DHETFundsRequested = application.DHETFundsRequested,
                        TotalCost = application.TotalCost,
                        ApprovedAmount = application.ApprovedAmount,
                        FundAdminApprovedAmount = application.FundAdminApprovedAmount,
                        FundAdminComment = application.FundAdminComment,
                        SIAComment = application.SIAComment,
                        ReferenceNumber = application.ReferenceNumber,
                        ReferenceId = application.ReferenceId,
                        LastModifiedDate = application.LastModifiedDate,
                        LastModifierUsername = application.LastModifierUsername,
                        SubmittedDate = application.SubmittedDate,

                        CostCentreName = application.CostCentreName,
                        CostCentreNumber = application.CostCentreNumber,
                        PreviousFundingYear = application.PreviousFundingYear,
                        PreviousFundingOutcome = application.PreviousFundingOutcome,
                        PreviousFundingAmount = application.PreviousFundingAmount,
                        RFIByFundAdmin = application.RFIByFundAdmin,
                        ApplicationEndDate = application.ApplicationEndDate,
                        ApplicationStartDate = application.ApplicationStartDate
                    };


                    updatedApplications.Add(updatedApplication);





                }

            }


            return updatedApplications;

        }

        public async Task<List<Applications>> GetFundingAdminApplications(int applicationStatusId)
        {
            var res = await _context.Applications.Where(c => c.ApplicationStatus.ApplicationStatusId == applicationStatusId)
                 .Include(o => o.ApplicationStatus)
                 .Include(o => o.Applicant)
                 .Include(o => o.FundingCalls).OrderByDescending(c => c.LastModifiedDate).ThenBy(c => c.ApplicationEndDate).Where(o => o.ReferenceNumber != null).ToListAsync();

            foreach (var application in res)
            {
                var fundingCall = application.FundingCalls;


                if (fundingCall != null)
                {
                    var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                    .ToListAsync();
                    fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                }
            }

            return res;
        }

        public async Task<List<Applications>> GetNewSiaDirectorApplications()
        {
            var res = await _context.Applications
                    .Include(o => o.ApplicationStatus)
                    .Include(o => o.Applicant)
                    .Include(o => o.FundingCalls)
                    .Where(o => o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbyFundAdmin.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).ToListAsync();


            foreach (var application in res)
            {
                var fundingCall = application.FundingCalls;


                if (fundingCall != null)
                {
                    var appProjects = await _context.ApplicationsProjects.Where(fc => fc.ApplicationsId == application.Id)
                                    .ToListAsync();
                    fundingCall.FundingCallProjects = await GetApplicationProjectsByApplicationId(application.Id);

                }
            }

            return res;
        }

        public async Task<List<Applications>> GetNewFbpApplications()
        {
            var res = await _context.Applications
                 .Include(o => o.ApplicationStatus)
                 .Include(o => o.Applicant)
                 .Include(o => o.FundingCalls)
                 .Where(o => o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.ApprovedbySIADirector.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).ToListAsync();
            return res;
        }

        public async Task<List<Applications>> GetProcessedApplications()
        {
            var res = await _context.Applications
                .Include(o => o.ApplicationStatus)
                .Include(o => o.Applicant)
                .Include(o => o.FundingCalls)
                .Where(o => o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.Approved.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).ToListAsync();
            return res;
        }

        public async Task<List<Applications>> GetDvcNewApplications(int userId)
        {
            try
            {
                var applications = new List<Applications>();

                var dvcDetails = await _userStoreDbContext.Users.Where(u => u.UserId == userId).FirstOrDefaultAsync();

                if (string.IsNullOrEmpty(dvcDetails.HRPostNumber)) return applications;
                {
                    var dvcUsers = await _userStoreDbContext.Users.Where(u => u.ViceDeanStaffNumber.ToLower().Trim() == dvcDetails.HRPostNumber.ToLower().Trim()).ToListAsync();

                    foreach (var user in dvcUsers)
                    {
                        var res = await _context.Applications
                            .Include(o => o.ApplicationStatus)
                            .Include(o => o.Applicant)
                            .Include(o => o.FundingCalls)
                            .Where(o => o.Applicant.UserId == user.UserId && o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.PendingDVCApproval.GetDescription().ToLower().Trim()).Where(o => o.ReferenceNumber != null).ToListAsync();

                        applications.AddRange(res);
                    }
                }

                return applications;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }

        }

        public async Task<List<Applications>> GetDvcProcessedApplications(int userId)
        {
            try
            {
                var applications = new List<Applications>();

                var dvcDetails = await _userStoreDbContext.Users.Where(u => u.UserId == userId).FirstOrDefaultAsync();

                if (string.IsNullOrEmpty(dvcDetails.HRPostNumber)) return applications;
                {
                    var dvcUsers = await _userStoreDbContext.Users.Where(u => u.ViceDeanStaffNumber.ToLower().Trim() == dvcDetails.HRPostNumber.ToLower().Trim()).ToListAsync();

                    foreach (var user in dvcUsers)
                    {
                        var res = await _context.Applications
                            .Include(o => o.ApplicationStatus)
                            .Include(o => o.Applicant)
                            .Include(o => o.FundingCalls)
                            .Where(o => o.Applicant.UserId == user.UserId && o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.DVCApproved.GetDescription().ToLower().Trim()).ToListAsync();

                        applications.AddRange(res);
                    }
                }

                return applications;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<List<Comments>> GetAllComment()
        {
            try
            {
                var applicationStatuses = await _context.Comments.ToListAsync();

                return applicationStatuses.ToList();
            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        //public async Task<List<Comments>> GetCommentsByApplicationId(int applicationId)
        //{
        //    if (applicationId == 0) return null;
        //    var comments = await _context.Comments.Include(c => c.Applications).Include(c => c.Applications.FundingCalls).Include(c => c.User).Where(f => f.ApplicationsId == applicationId).ToListAsync();
        //    return comments;

        //}

        public async Task<List<Comments>> GetCommentsByApplicationId(int applicationId)
        {
            if (applicationId == 0)
                return new List<Comments>();

            var comments = await _context.Comments
                .Where(c => c.ApplicationsId == applicationId)
                .AsNoTracking()
                .ToListAsync();

            if (!comments.Any())
                return new List<Comments>();

            var userStoreIds = comments
                .Where(c => c.UserStoreUserId.HasValue && c.UserStoreUserId.Value > 0)
                .Select(c => c.UserStoreUserId.Value)
                .Distinct()
                .ToList();

            var userIds = comments
                .Where(c => (!c.UserStoreUserId.HasValue || c.UserStoreUserId.Value == 0) && c.UserId > 0)
                .Select(c => c.UserId)
                .Distinct()
                .ToList();

            var userStoreUsers = userStoreIds.Count == 0
                ? new Dictionary<int, UserStoreUser>()
                : await _userStoreDbContext.Users
                    .Where(u => userStoreIds.Contains(u.UserId))
                    .AsNoTracking()
                    .ToDictionaryAsync(u => u.UserId);

            var legacyUsers = userIds.Count == 0
                ? new Dictionary<int, User>()
                : await _context.Users
                    .Where(u => userIds.Contains(u.UserId))
                    .AsNoTracking()
                    .ToDictionaryAsync(u => u.UserId);

            var result = comments.Select(c =>
            {
                string username = string.Empty;
                string displayName = string.Empty;

                if (c.UserStoreUserId.HasValue && c.UserStoreUserId.Value > 0 &&
                    userStoreUsers.TryGetValue(c.UserStoreUserId.Value, out var usUser))
                {
                    username = usUser.Username ?? string.Empty;
                    displayName = $"{usUser.Name ?? ""} {usUser.Surname ?? ""}".Trim();
                }
                else if (c.UserId > 0 && legacyUsers.TryGetValue(c.UserId, out var legacyUser))
                {
                    username = legacyUser.Username ?? string.Empty;
                    displayName = $"{legacyUser.FirstName ?? ""} {legacyUser.Surname ?? ""}".Trim();
                }

                return new Comments
                {
                    Id = c.Id,
                    ApplicationsId = c.ApplicationsId,
                    UserId = c.UserId,
                    UserStoreUserId = c.UserStoreUserId,
                    Comment = c.Comment,
                    Username = username,
                    DisplayName = displayName
                };
            }).ToList();

            return result;
        }

        public async Task<List<Applications>> GetFaCommentsByApplicationId(int applicationId)
        {
            if (applicationId == 0) return null;
            var comments = await _context.Applications.Include(c => c.FundingCalls).Include(c => c.Applicant).Where(f => f.Id == applicationId).ToListAsync();
            return comments;

        }

        public async Task<Comments> AddComments(AppplicationCommentVeiwModel model)
        {
            var comments = new Comments();
            try
            {
                var user = await _userStoreDbContext.Users.FirstOrDefaultAsync(u => u.UserId == model.UserId);
                if (user == null) return null;
                comments.UserStoreUserId = model.UserId;
                comments.ApplicationsId = model.ApplicationsId;
                comments.Comment = model.Comment;

                await _context.Comments.AddAsync(comments);

                await _context.SaveChangesAsync();

                return comments;
            }

            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<List<Applications>> GetApprovalLetter(int userId)
        {
            var res = await _context.Applications
                .Include(o => o.ApplicationStatus)

               .Include(o => o.FundingCalls)
               .Include(o => o.Applicant)
               .Include(o => o.ReferenceId)

               .Where(o => o.FundingCalls.Id == userId && o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.Approved.GetDescription().ToLower().Trim()).ToListAsync();
            return res;
        }

        public async Task<Applications> GetApplicationsById(int id)
        {
            try
            {
                if (id == 0) return null;
                var application = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.Id == id);

                if (application.ApplicantUserStoreUserId != null)
                {
                    if (application.Applicant != null)
                        _context.Entry(application.Applicant).State = EntityState.Detached;

                    var applicant = _userStoreDbContext.Users.Where(u => u.UserId == application.ApplicantUserStoreUserId).FirstOrDefault();
                    application.Applicant = MapUserStoreUser(applicant);

                }

                return application;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        private static User MapUserStoreUser(UserStoreUser userStore)
        {
            return new User()
            {
                UserId = userStore.UserId,
                Username = userStore.Username,
                FirstName = userStore.Name,
                Surname = userStore.Surname,
                Nationality = userStore.Nationality,
                IdPassportNumber = userStore.IdNumber,
                DateOfBirth = userStore.DateOfBirth ?? DateTime.MinValue,
                EmailAddress = userStore.Email,
                AlternativeEmailAddress = userStore.AlternativeEmailAddress,
                CellPhoneNumber = userStore.CellPhone,
                TelephoneNumber = userStore.OfficeContact,
                CreatedDate = userStore.CreatedDate ?? DateTime.MinValue,
                ModifiedDate = userStore.ModifiedDate ?? DateTime.MinValue,
                IsProfileCompleted = userStore.IsProfileCompleted ?? false,
                Campus = userStore.Campus,
                Title = userStore.Title,
                StaffNumber = userStore.HRPostNumber,
                Position = userStore.Position,
                IsAcademic = userStore.IsAcademic ?? false,
                Faculty = userStore.FacultyDivision,
                Department = userStore.Department,
                Race = userStore.Race,
                Gender = userStore.Gender,
                Disability = userStore.Disability,
                ViceDean = userStore.ViceDean,
                ViceDeanStaffNUmber = userStore.ViceDeanStaffNumber,
                ViceDeanPersonType = userStore.ViceDeanPersonType,
                HodPersonType = userStore.HodPersonType,
                HOD = string.Join(" ", new[] { userStore.LineManagerName, userStore.LineManagerSurname }.Where(s => !string.IsNullOrWhiteSpace(s)))
            };
        }

        public async Task<Applications> UpdateApplicationStatus(Guid referenceId, int statusId)
        {
            var application = await _context.Applications.Include(applications => applications.ApplicationStatus).FirstOrDefaultAsync(o => o.ReferenceId == referenceId);
            if (application == null) return null;
            application.ApplicationStatus.ApplicationStatusId = statusId;
            await _refresh.RefreshSingleCurrentApproverFromStatusAsync(application.Id, 0);
            await _context.SaveChangesAsync();
            return application;
        }

        public async Task<Applications> UpdateAwardDeclinedByApplicant(UpdateApplicationStatusResource statusUpdateModel)
        {
            try
            {
                if (statusUpdateModel.ApplicationId != 0)
                {
                    var status = await _context.ApplicationStatus.Where(c => c.StatusName.Trim().ToLower() == ApplicationStatusEnum.AwawrdLetterDeclined.GetDescription().Trim().ToLower()).FirstOrDefaultAsync();
                    var application = _context.Applications.FirstOrDefault(u => u.Id == statusUpdateModel.ApplicationId);

                    if (application != null)
                    {

                        application.LastModifierUsername = statusUpdateModel.CurrentUsername;
                        application.ApplicationStatus = status;
                        await _context.SaveChangesAsync();
                    }

                    if (application == null) return null;
                    {
                        var model = new ApplicationDetailsViewModel
                        {
                            Id = application.Id,
                            ReferenceNumber = application.ReferenceNumber
                        };


                        if (model.Id == 0) return application;
                        int[] roleId = { 5, 4, 6 };

                        var user = await _context.Users.Include(o => o.UserRoles).ThenInclude(o => o.Role).Where(u => u.IsActive && roleId.Contains(u.UserRoles.FirstOrDefault().RoleId)).ToListAsync();
                        var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.Id == model.Id);
                        if (entity != null)
                        {
                            _emailSentRepository.SendNotificationEmail(model, user.FirstOrDefault(o => o.UserRoles.FirstOrDefault()!.RoleId == 5), entity, "SIA Director", "Application Declined By the Applicant - SIA", "ApplicatDecliningAwardLetter", GetApproverDetailsByStaffNo(entity, AssignableUserRoles.SIADirector.GetDescription().ToLower().Trim(), statusUpdateModel.CurrentUsername), "");
                            _emailSentRepository.SendNotificationEmail(model, user.FirstOrDefault(o => o.UserRoles.FirstOrDefault()!.RoleId == 6), entity, "Financial Business Partner", "Application Declined By the Applicant - FBP", "ApplicantFBPDecliningAwardLetter", GetApproverDetailsByStaffNo(entity, AssignableUserRoles.FinancialBusinessPartner.GetDescription().ToLower().Trim(), statusUpdateModel.CurrentUsername), "");
                            _emailSentRepository.SendNotificationEmail(model, user.FirstOrDefault(o => o.UserRoles.FirstOrDefault()!.RoleId == 4), entity, "Fund Administrator", "Application Declined By the Applicant - FA", "ApplicantFundAdminDecliningAwardLetter", GetApproverDetailsByStaffNo(entity, AssignableUserRoles.FundAdministrator.GetDescription().ToLower().Trim(), statusUpdateModel.CurrentUsername), "");
                        }
                    }

                    return application;
                }
                return null;
            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }


        public string UpdateAwardAcceptingByApplicant(UpdateApplicationStatusResource statusUpdateModel)
        {
            try
            {
                // ============================================================
                // VALIDATE INPUT
                // ============================================================
                if (statusUpdateModel.ApplicationId == 0) return null;

                // ============================================================
                // USE A DATABASE TRANSACTION WITH ROW LOCK
                // ============================================================
                using (var transaction = _context.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    var transactionCommitted = false;
                    try
                    {
                        // Lock the application row for update (prevents concurrent access)
                        var lockedApplication = _context.Applications
                            .Include(a => a.ApplicationStatus)
                            .FirstOrDefault(a => a.Id == statusUpdateModel.ApplicationId);

                        if (lockedApplication == null) return null;

                        // CHECK: Is application already ACCEPTED?
                        if (lockedApplication.ApplicationStatus != null &&
                            lockedApplication.ApplicationStatus.StatusName != null &&
                            lockedApplication.ApplicationStatus.StatusName.Trim().ToLower() ==
                                ApplicationStatusEnum.AwawrdLetterAccepted.GetDescription().Trim().ToLower())
                        {
                            SaveErrorLog("UpdateAwardAcceptingByApplicant",
                                $"Application already ACCEPTED - skipping duplicate processing for AppId: {statusUpdateModel.ApplicationId}",
                                lockedApplication.ReferenceNumber);
                            return "Already accepted - no action taken";
                        }

                        // Get the accepted status
                        var acceptedStatus = _context.ApplicationStatus
                            .FirstOrDefault(c => c.StatusName.Trim().ToLower() ==
                                ApplicationStatusEnum.AwawrdLetterAccepted.GetDescription().Trim().ToLower());

                        if (acceptedStatus == null) return null;

                        // UPDATE STATUS IMMEDIATELY (within the transaction)
                        // Use a conditional UPDATE to guarantee idempotency under concurrent requests.
                        var rowsUpdated = _context.Database.ExecuteSqlInterpolated($@"
                            UPDATE Applications
                            SET ApplicationStatusId = {acceptedStatus.ApplicationStatusId},
                                LastModifierUsername = {statusUpdateModel.CurrentUsername}
                            WHERE Id = {statusUpdateModel.ApplicationId}
                              AND ApplicationStatusId <> {acceptedStatus.ApplicationStatusId}");

                        if (rowsUpdated == 0)
                        {
                            SaveErrorLog("UpdateAwardAcceptingByApplicant",
                                $"Application already ACCEPTED during concurrent processing - skipping duplicate emails for AppId: {statusUpdateModel.ApplicationId}",
                                lockedApplication.ReferenceNumber);
                            transaction.Rollback();
                            return "Already accepted - no action taken";
                        }

                        SaveErrorLog("UpdateAwardAcceptingByApplicant",
                            $"Application status updated to ACCEPTED for AppId: {statusUpdateModel.ApplicationId}",
                            lockedApplication.Id.ToString());

                        // COMMIT the transaction - status is now persisted
                        transaction.Commit();
                        transactionCommitted = true;

                        // ============================================================
                        // NOW SEND EMAILS (after status is locked and committed)
                        // ============================================================
                        int[] roleId = [5, 4, 6, 2, 1, 3];

                        var applicants = _userStoreDbContext.Users
                            .AsNoTracking()
                            .Where(u => u.IsActive)
                            .Where(u => !string.IsNullOrEmpty(u.HRPostNumber))
                            .Include(u => u.UserRoles)
                            .ThenInclude(ur => ur.Role)
                            .ToList()
                            .Where(u => u.UserRoles.Any(ur => roleId.Contains(ur.RoleId)))
                            .ToList();

                        var user = (from applicant in applicants
                                    select new User
                                    {
                                        FirstName = applicant.Name,
                                        Surname = applicant.Surname,
                                        Nationality = applicant.Nationality,
                                        IdPassportNumber = applicant.IdNumber,
                                        DateOfBirth = (DateTime)applicant.DateOfBirth,
                                        EmailAddress = applicant.Email,
                                        AlternativeEmailAddress = applicant.AlternativeEmailAddress,
                                        CellPhoneNumber = applicant.CellPhone,
                                        TelephoneNumber = applicant.OfficeContact,
                                        IsProfileCompleted = true,
                                        Campus = applicant.Campus,
                                        Title = applicant.Title,
                                        StaffNumber = applicant.HRPostNumber,
                                        Position = applicant.Position,
                                        IsAcademic = true,
                                        Gender = applicant.Gender,
                                        Department = applicant.Department,
                                        Race = applicant.Race,
                                        Faculty = applicant.FacultyDivision,
                                        HOD = applicant.LineManagerName,
                                        HODStaffNUmber = applicant.LineManagerStaffNumber,
                                        UserId = applicant.UserId,
                                        Username = applicant.Username,
                                        OtherProgramme = false,
                                        OtherProgrammeName = "N/A",
                                        OtherFundSource = false,
                                        OtherFundSourceName = "N/A",
                                        ViceDean = applicant.ViceDean,
                                        ViceDeanStaffNUmber = applicant.ViceDeanStaffNumber,
                                        UserRoles = applicant.UserRoles
                                    }).ToList();

                        var entity = _context.Applications
                            .AsNoTracking()
                            .Include(c => c.Applicant)
                            .Include(c => c.FundingCalls)
                            .Include(c => c.ApplicationStatus)
                            .FirstOrDefault(f => f.Id == lockedApplication.Id);

                        if (entity == null) return null;

                        // Get fresh application data
                        var calltoappliation = _documetSignOffRepository.GetMyApplicationsByReff(entity.ReferenceNumber).GetAwaiter().GetResult();
                        var freshApplication = calltoappliation.applications;
                        if (freshApplication != null && entity != null)
                        {
                            entity.Applicant = freshApplication.Applicant;
                        }

                        var model = new ApplicationDetailsViewModel
                        {
                            Id = lockedApplication.Id,
                            ReferenceNumber = lockedApplication.ReferenceNumber
                        };

                        // Send emails
                        SendMailToApprover(statusUpdateModel, model, user, entity);
                        SendMailToApplicantCc(statusUpdateModel, model, user, entity);

                        SaveErrorLog("UpdateAwardAcceptingByApplicant",
                            $"Award letter acceptance emails sent successfully for Application: {entity.ReferenceNumber}",
                            lockedApplication.Id.ToString());

                        return "";
                    }
                    catch (Exception ex)
                    {
                        if (!transactionCommitted)
                        {
                            transaction.Rollback();
                            SaveErrorLog("UpdateAwardAcceptingByApplicant", "Transaction error: " + ex.Message, "");
                        }
                        else
                        {
                            SaveErrorLog("UpdateAwardAcceptingByApplicant", "Post-commit processing error: " + ex.Message, "");
                        }

                        return null;
                    }
                }
            }
            catch (Exception msg)
            {
                SaveErrorLog("UpdateAwardAcceptingByApplicant", "Error - Unable to Update Award Accepting By Applicant: " + msg.Message, "");
                return null;
            }
        }


        public void SendAwardLetterAcceptingByApplicant(UpdateApplicationStatusResource statusUpdateModel)
        {
            try
            {
                //   int[] roleId = [5, 4, 6, 2, 1, 3];

                var application = _context.Applications.FirstOrDefault(u => u.Id == statusUpdateModel.ApplicationId);

                //var user = _context.Users
                //    .AsNoTracking()
                //    .Where(u => u.IsActive)
                //    .Include(u => u.UserRoles)
                //    .ThenInclude(ur => ur.Role)
                //    .ToList()
                //    .Where(u => u.UserRoles.Any(ur => roleId.Contains(ur.RoleId)))
                //    .ToList();


                var entity = _context.Applications
                    .AsNoTracking()
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .FirstOrDefault(f => f.Id == application.Id);

                var calltoappliation = _documetSignOffRepository.GetMyApplicationsByReff(entity.ReferenceNumber).GetAwaiter().GetResult();
                application = calltoappliation.applications;
                entity.Applicant = application.Applicant;

                if (application == null)
                    return;

                var model = new ApplicationDetailsViewModel
                {
                    Id = application.Id,
                    ReferenceNumber = application.ReferenceNumber
                };
                var messageId = _emailSentRepository.GetMessageIdByReminderEmailSubmission(model, entity, "Applicant", "UCDP Funding Progress Report, Overdue for Submission", "SendApplicantProgressReportReminder");

                if (entity != null)
                {
                    var mrd = new MessageRecipientDetails
                    {
                        ApplicationId = entity.Id,
                        MessageRecipientId = messageId,
                        CreatedDate = DateTime.Now
                    };

                    _context.MessageRecipientDetails.Add(mrd);
                }

                _context.SaveChanges();
            }
            catch (Exception msg)
            {
                SaveErrorLog("SendAwardLetterAcceptingByApplicant", "Error - Unable to Send Award Letter Accepting By Applicant" + msg.Message, "");

            }
        }

        public void SendAwardLetterAcceptingByApplicantTemp()
        {
            try
            {

                var application = _context.Applications.Where(u => u.ApplicationStatus.ApplicationStatusId == 8 && u.FundingStartDate.Year == 2024).ToList();



                application.ForEach(o =>
                {



                    var entity = _context.Applications
                        .AsNoTracking()
                        .Include(c => c.Applicant)
                        .Include(c => c.FundingCalls)
                        .Include(c => c.ApplicationStatus)
                        .FirstOrDefault(f => f.Id == o.Id);


                    var model = new ApplicationDetailsViewModel
                    {
                        Id = o.Id,
                        ReferenceNumber = o.ReferenceNumber
                    };



                    var messageId = _emailSentRepository.GetMessageIdByReminderEmailSubmission(model, entity, "Applicant", "UCDP Funding Progress Report, Overdue for Submission", "SendApplicantProgressReportReminder");

                    if (entity != null)
                    {
                        var mrd = new MessageRecipientDetails
                        {
                            ApplicationId = entity.Id,
                            MessageRecipientId = messageId,
                            CreatedDate = DateTime.Now
                        };

                        _context.MessageRecipientDetails.Add(mrd);
                    }

                    _context.SaveChanges();


                });
            }
            catch (Exception msg)
            {
                SaveErrorLog("SendAwardLetterAcceptingByApplicant", "Error - Unable to Send Award Letter Accepting By Applicant" + msg.Message, "");

            }
        }
        public void SendMailToApprover(UpdateApplicationStatusResource statusUpdateModel, ApplicationDetailsViewModel model, List<User> user, Applications entity)
        {
            try
            {
                var roleMappings = new List<(string RoleName, string EmailSubject, string EmailTemplate)>
        {
            ("HOD", "Award Letter Accepted By Applicant - First Line Manager", "ApplicantAcceptingAwardLetterHOD"),
            ("Executive / Vice Dean", "Award Letter Accepted By Applicant - Second Line Manager", "ApplicantAcceptingAwardLetterVC"),
            ("Fund Administrator", "Award Letter Accepted By Applicant - Fund Admin", "ApplicantAcceptingAwardLetterFundAdmin"),
            ("SIA Director", "Award Letter Accepted By Applicant - SIA Director", "ApplicantAcceptingAwardLetterSIA")
        };

                foreach (var mapping in roleMappings)
                {
                    var approverDetails = GetApproverDetailsByStaffNo(entity, mapping.RoleName.ToLower().Trim(), statusUpdateModel.CurrentUsername);

                    if (approverDetails.Any())
                    {
                        var approverStaffNumber = approverDetails[0].StaffNumber;

                        if (!CheckIfRoleIsMEC(approverStaffNumber))
                        {
                            _emailSentRepository.SendNotificationEmail(
                                model,
                                null,
                                entity,
                                mapping.RoleName,
                                mapping.EmailSubject,
                                mapping.EmailTemplate,
                                approverDetails,
                                ""
                            );

                            SaveErrorLog("SendMailToApprover",
                                $"Email sent to {mapping.RoleName}: {approverDetails[0].EmailAddress}",
                                entity.ReferenceNumber);
                        }
                        else
                        {
                            SaveErrorLog("SendMailToApprover",
                                $"Skipped {mapping.RoleName} - User is MEC member: {approverStaffNumber}",
                                entity.ReferenceNumber);
                        }
                    }
                    else
                    {
                        SaveErrorLog("SendMailToApprover",
                            $"No approver details found for role: {mapping.RoleName}",
                            entity.ReferenceNumber);
                    }
                }
            }
            catch (Exception ex)
            {
                SaveErrorLog("SendMailToApprover", "Error - Unable to Send Mail To Approver: " + ex.Message, "");
            }
        }

        public void SendMailToApplicantCc(UpdateApplicationStatusResource statusUpdateModel, ApplicationDetailsViewModel model, List<User> user, Applications entity)
        {
            try
            {
                var getApproverByRoleName = new List<ApplicationApproversViewModel>();

                // Get the applicant who accepted the award letter
                User applicant = entity.Applicant;

                if (applicant != null && !string.IsNullOrEmpty(applicant.EmailAddress))
                {
                    if (!CheckIfRoleIsMEC(applicant.StaffNumber))
                    {
                        // Send confirmation email to the applicant
                        var applicantDetails = new List<ApplicationApproversViewModel>
                {
                    new ApplicationApproversViewModel
                    {
                        EmailAddress = applicant.EmailAddress,
                        FullTittle = $"{applicant.FirstName} {applicant.Surname}"
                    }
                };

                        _emailSentRepository.SendNotificationEmail(
                            model,
                            applicant,
                            entity,
                            "Applicant",
                            "Award Letter Accepted - Confirmation",
                            "ApplicatAcceptingAwardLetter",
                            applicantDetails,
                            ""
                        );

                        SaveErrorLog("SendMailToApplicantCc",
                            $"Confirmation email sent to applicant: {applicant.EmailAddress}",
                            entity.ReferenceNumber);
                    }
                    else
                    {
                        SaveErrorLog("SendMailToApplicantCc",
                            $"Skipped applicant email - User is MEC member: {applicant.StaffNumber}",
                            entity.ReferenceNumber);
                    }
                }
                else
                {
                    SaveErrorLog("SendMailToApplicantCc",
                        $"Applicant is null or has no email address for ApplicationId: {entity.Id}",
                        entity.ReferenceNumber);
                }
            }
            catch (Exception ex)
            {
                SaveErrorLog("SendMailToApplicantCc", "Error - Unable to Send Mail To Applicant: " + ex.Message, "");
            }
        }

        public bool CheckIfRoleIsMEC(string empNo)
        {
            try
            {
                return _context.MecMembers.Any(u => u.EmployeeNo == empNo);
            }
            catch (Exception)
            {
                return false;
            }
        }




        public async Task SaveMessageRecipientDetails(int id, int applicationId)
        {
            try
            {
                var mrd = new MessageRecipientDetails
                {
                    ApplicationId = applicationId,
                    MessageRecipientId = id,
                    CreatedDate = DateTime.Now
                };

                await _context.MessageRecipientDetails.AddAsync(mrd);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                SaveErrorLog("SaveMessageRecipientDetails", "Error: Unable to Save Message Recipient Details " + ex.Message, "");
            }

        }

        public async Task<string> UpdateWorkflowReferenceId(int applicationId)
        {
            try
            {
                if (applicationId == 0) return "00000000-0000-0000-0000-000000000000";
                var applicationDetails = await _context.Applications
                    .Include(c => c.Applicant)
                    .FirstOrDefaultAsync(c => c.Id == applicationId);

                if (applicationDetails == null) return "00000000-0000-0000-0000-000000000000";
                {
                    //if (applicationDetails.Applicant == null)
                    //{
                    //    return string.Empty;
                    //}

                    var userDetails = await _userStoreDbContext.Users
                        .FirstOrDefaultAsync(c => c.UserId == applicationDetails.ApplicantUserStoreUserId);

                    var user = new User();
                    if (userDetails == null)
                    {
                        user = await _context.Users
                        .FirstOrDefaultAsync(c => c.UserId == applicationDetails.UserId);
                    }

                    _workFlowIntegration.Options = _options;
                    _workFlowIntegration.WorkflowDefinitionName = _options.WorkflowDefinitionName;
                    var workflowInfo = _workFlowIntegration.IsWorkFlowSetUp();

                    var res = _workFlowIntegration.IsWorkFlowSetUp();
                    if (res == null) return applicationDetails.ReferenceId.ToString();
                    var workFlowInst = new CreateWorkflowInstanceResource
                    {
                        CreatedBy = userDetails != null ? userDetails.Username : user.Username,
                        WorkflowDefinitionId = res.WorkflowDefinitionId
                    };

                    var workflowInstanceResource = await _workFlowIntegration.CreateWorkflowInstance(workFlowInst);

                    applicationDetails.ReferenceId = workflowInstanceResource?.Id ?? Guid.Empty;

                    await _context.SaveChangesAsync();
                    return applicationDetails.ReferenceId.ToString();
                }
            }
            catch (Exception ex)
            {
                SaveErrorLog("UpdateWorkflowReferenceId", "Error" + ex.Message, "");
                throw new Exception("An error occurred while updating the workflow reference ID.", ex);
            }
        }


        public void SaveErrorLog(string functionality, string applicationError, string parameterValue)
        {
            var errorDetails = new ErrorLogs
            {
                Functionality = functionality,
                ApplicationError = applicationError,
                DateCreated = DateTime.Now,

            };

            _context.ErrorLogs.Add(errorDetails);
            _context.SaveChanges();
        }


        public List<ApplicationApproversViewModel> GetApproverDetailsByStaffNo(Applications entity, string sendToValue, string currentUsername)
        {
            var lstResults = new List<ApplicationApproversViewModel>();

            if (entity == null || sendToValue == "Applicant")
                return lstResults;

            try
            {
                if (entity.Applicant.UserId == 0)
                    return lstResults;

                var approverDetails = GetApproverDetails(entity, sendToValue);
                if (approverDetails == null) return lstResults;


                var title = char.ToUpper(approverDetails.Title[0]) + "" + approverDetails.Title.Substring(1).ToLower();

                var fullTitle = title + " " + $" {approverDetails.FirstName} {approverDetails.Surname}";

                lstResults.Add(new ApplicationApproversViewModel
                {


                    EmailAddress = approverDetails.EmailAddress,
                    FullTittle = fullTitle + "",
                    //  RoleName = item,
                    ApproverUserId = approverDetails.UserId,
                    Fistname = approverDetails.FirstName,
                    Surname = approverDetails.Surname,
                    FullName = $"{approverDetails.FirstName} {approverDetails.Surname}".Trim(),
                    StaffNumber = approverDetails.StaffNumber
                });

                return lstResults;
            }
            catch
            {
                return lstResults;
            }
        }


        public List<ApplicationApproversViewModel> GetApproverDetailsByStaffNoV2(Applications entity, List<string> rolesNames)
        {
            var lstResults = new List<ApplicationApproversViewModel>();
            try
            {
                if (rolesNames.Count <= 0) return lstResults;
                foreach (var item in rolesNames)
                {

                    if (entity.Applicant.UserId == 0)
                        return lstResults;

                    var approverDetails = GetApproverDetails(entity, item);
                    if (approverDetails == null) continue;

                    var title = char.ToUpper(approverDetails.Title[0]) + "" + approverDetails.Title.Substring(1).ToLower();

                    var fullTitle = title + " " + $"{approverDetails.FirstName} {approverDetails.Surname}";

                    lstResults.Add(new ApplicationApproversViewModel
                    {
                        EmailAddress = approverDetails.EmailAddress,
                        FullTittle = fullTitle + " ",
                        RoleName = item,
                        ApproverUserId = approverDetails.UserId,
                        Fistname = approverDetails.FirstName,
                        StaffNumber = approverDetails.StaffNumber
                    });
                }
                return lstResults;
            }
            catch (Exception)
            {
                return lstResults;
            }

        }





        private User GetApproverDetails(Applications entity, string sendToValue)
        {
            try
            {
                var approverDetails = new User();
                UserStoreUser storeApproverDetails = null;

                User MapStaffInfoToUser(dynamic staffInfo)
                {
                    if (staffInfo == null || string.IsNullOrWhiteSpace(staffInfo.EMAIL_ADDRESS)) return null;
                    return new User
                    {
                        FirstName = staffInfo.FIRST_NAME,
                        Surname = staffInfo.LAST_NAME,
                        EmailAddress = staffInfo.EMAIL_ADDRESS,
                        StaffNumber = staffInfo.PERSAL_NO,
                        Title = staffInfo.TITLE
                    };
                }

                switch (sendToValue.ToLower().Trim())
                {
                    case "hod":
                        // HOD is the applicant's line manager
                        if (entity.ApplicantUserStoreUserId.HasValue)
                        {
                            var applicantDetails = _userStoreDbContext.Users
                                .FirstOrDefault(u => u.UserId == entity.ApplicantUserStoreUserId.Value);

                            if (applicantDetails != null && !string.IsNullOrEmpty(applicantDetails.LineManagerStaffNumber))
                            {
                                storeApproverDetails = _userStoreDbContext.Users
                                    .FirstOrDefault(u => u.HRPostNumber != null &&
                                        u.HRPostNumber.Trim() == applicantDetails.LineManagerStaffNumber.Trim() &&
                                        u.IsActive);
                            }
                        }

                        if (storeApproverDetails == null && !string.IsNullOrEmpty(entity.Applicant?.HODStaffNUmber))
                        {
                            storeApproverDetails = _userStoreDbContext.Users
                                .FirstOrDefault(u => u.HRPostNumber != null &&
                                    u.HRPostNumber.Trim() == entity.Applicant.HODStaffNUmber.Trim() &&
                                    u.IsActive);
                        }

                        if (storeApproverDetails != null)
                        {
                            approverDetails = new User
                            {
                                Surname = storeApproverDetails.Surname,
                                FirstName = storeApproverDetails.Name,
                                Title = storeApproverDetails.Title,
                                UserId = storeApproverDetails.UserId,
                                EmailAddress = storeApproverDetails.Email,
                                StaffNumber = storeApproverDetails.HRPostNumber
                            };
                        }
                        else if (entity.Applicant != null && !string.IsNullOrEmpty(entity.Applicant.HODStaffNUmber))
                        {
                            // Fallback to Legacy Users table
                            approverDetails = _context.Users
                                .FirstOrDefault(u => u.StaffNumber != null &&
                                    u.StaffNumber.Trim() == entity.Applicant.HODStaffNUmber.Trim() &&
                                    u.IsActive);
                        }

                        if (string.IsNullOrWhiteSpace(approverDetails?.EmailAddress))
                        {
                            var hodStaffNumber = entity.Applicant?.HODStaffNUmber;
                            if (string.IsNullOrWhiteSpace(hodStaffNumber) && entity.ApplicantUserStoreUserId.HasValue)
                            {
                                var applicantDetails = _userStoreDbContext.Users
                                    .FirstOrDefault(u => u.UserId == entity.ApplicantUserStoreUserId.Value);
                                hodStaffNumber = applicantDetails?.LineManagerStaffNumber;
                            }

                            if (!string.IsNullOrWhiteSpace(hodStaffNumber))
                            {
                                var staffInfo = _integrationCircleService.GetStaffInformationWithStaffNum(hodStaffNumber).GetAwaiter().GetResult();
                                var mapped = MapStaffInfoToUser(staffInfo);
                                if (mapped != null)
                                {
                                    approverDetails = mapped;
                                    SaveErrorLog("GetApproverDetails", $"HOD found via IntegrationCircle API: {mapped.EmailAddress}", "");
                                }
                            }
                        }
                        break;

                    case "executive / vice dean":
                        // Vice Dean is the applicant's vice dean
                        if (entity.ApplicantUserStoreUserId.HasValue)
                        {
                            var applicantDetails = _userStoreDbContext.Users
                                .FirstOrDefault(u => u.UserId == entity.ApplicantUserStoreUserId.Value);

                            if (applicantDetails != null && !string.IsNullOrEmpty(applicantDetails.ViceDeanStaffNumber))
                            {
                                storeApproverDetails = _userStoreDbContext.Users
                                    .FirstOrDefault(u => u.HRPostNumber != null &&
                                        u.HRPostNumber.Trim() == applicantDetails.ViceDeanStaffNumber.Trim() &&
                                        u.IsActive);
                            }
                        }

                        if (storeApproverDetails == null && entity.Applicant != null && !string.IsNullOrEmpty(entity.Applicant.ViceDeanStaffNUmber))
                        {
                            storeApproverDetails = _userStoreDbContext.Users
                                .FirstOrDefault(u => u.HRPostNumber != null &&
                                    u.HRPostNumber.Trim() == entity.Applicant.ViceDeanStaffNUmber.Trim() &&
                                    u.IsActive);
                        }

                        if (storeApproverDetails != null)
                        {
                            approverDetails = new User
                            {
                                Surname = storeApproverDetails.Surname,
                                FirstName = storeApproverDetails.Name,
                                Title = storeApproverDetails.Title,
                                UserId = storeApproverDetails.UserId,
                                EmailAddress = storeApproverDetails.Email,
                                StaffNumber = storeApproverDetails.HRPostNumber
                            };
                        }
                        else if (entity.Applicant != null && !string.IsNullOrEmpty(entity.Applicant.ViceDeanStaffNUmber))
                        {
                            approverDetails = _context.Users
                                .FirstOrDefault(u => u.StaffNumber != null &&
                                    u.StaffNumber.Trim() == entity.Applicant.ViceDeanStaffNUmber.Trim() &&
                                    u.IsActive);
                        }

                        if (string.IsNullOrWhiteSpace(approverDetails?.EmailAddress))
                        {
                            var vdStaffNumber = entity.Applicant?.ViceDeanStaffNUmber;
                            if (string.IsNullOrWhiteSpace(vdStaffNumber) && entity.ApplicantUserStoreUserId.HasValue)
                            {
                                var applicantDetails = _userStoreDbContext.Users
                                    .FirstOrDefault(u => u.UserId == entity.ApplicantUserStoreUserId.Value);
                                vdStaffNumber = applicantDetails?.ViceDeanStaffNumber;
                            }

                            if (!string.IsNullOrWhiteSpace(vdStaffNumber))
                            {
                                var staffInfo = _integrationCircleService.GetStaffInformationWithStaffNum(vdStaffNumber).GetAwaiter().GetResult();
                                var mapped = MapStaffInfoToUser(staffInfo);
                                if (mapped != null)
                                {
                                    approverDetails = mapped;
                                    SaveErrorLog("GetApproverDetails", $"Vice Dean found via IntegrationCircle API: {mapped.EmailAddress}", "");
                                }
                            }
                        }
                        break;

                    case "fund administrator":
                        // Fund Administrator is a ROLE, not a line manager
                        var fundAdminRole = _userStoreDbContext.Roles
                            .FirstOrDefault(r => r.RoleType != null &&
                                r.RoleType.Trim().ToLower() == "fund administrator" &&
                                r.IsActive);

                        if (fundAdminRole != null && fundAdminRole.RoleId != 0)
                        {
                            var userRole = _userStoreDbContext.UserRoles
                                .FirstOrDefault(u => u.RoleId == fundAdminRole.RoleId && u.IsActive);

                            if (userRole != null)
                            {
                                storeApproverDetails = _userStoreDbContext.Users
                                    .FirstOrDefault(u => u.UserId == userRole.UserId && u.IsActive);

                                if (storeApproverDetails != null)
                                {
                                    approverDetails = new User
                                    {
                                        Surname = storeApproverDetails.Surname,
                                        FirstName = storeApproverDetails.Name,
                                        Title = storeApproverDetails.Title,
                                        UserId = storeApproverDetails.UserId,
                                        EmailAddress = storeApproverDetails.Email,
                                        StaffNumber = storeApproverDetails.HRPostNumber
                                    };

                                    SaveErrorLog("GetApproverDetails", $"Fund Admin found: {storeApproverDetails.Email}", "");
                                }
                            }
                        }

                        // If not found in UserStore, try Legacy Users table
                        if (string.IsNullOrEmpty(approverDetails.EmailAddress))
                        {
                            var legacyFundAdmin = _context.Users
                                .Include(u => u.UserRoles)
                                .ThenInclude(ur => ur.Role)
                                .FirstOrDefault(u => u.IsActive &&
                                    u.UserRoles.Any(ur => ur.Role != null &&
                                        ur.Role.Name != null &&
                                        ur.Role.Name.Trim().ToLower() == "fund administrator"));

                            if (legacyFundAdmin != null)
                            {
                                approverDetails = legacyFundAdmin;
                                SaveErrorLog("GetApproverDetails", $"Fund Admin found in Legacy table: {legacyFundAdmin.EmailAddress}", "");
                            }
                        }
                        break;

                    case "sia director":
                        // SIA Director is a ROLE, not a line manager
                        var siaRole = _userStoreDbContext.Roles
                            .FirstOrDefault(r => r.RoleType != null &&
                                r.RoleType.Trim().ToLower() == "sia director" &&
                                r.IsActive);

                        if (siaRole != null && siaRole.RoleId != 0)
                        {
                            var userRole = _userStoreDbContext.UserRoles
                                .FirstOrDefault(u => u.RoleId == siaRole.RoleId && u.IsActive);

                            if (userRole != null)
                            {
                                storeApproverDetails = _userStoreDbContext.Users
                                    .FirstOrDefault(u => u.UserId == userRole.UserId && u.IsActive);

                                if (storeApproverDetails != null)
                                {
                                    approverDetails = new User
                                    {
                                        Surname = storeApproverDetails.Surname,
                                        FirstName = storeApproverDetails.Name,
                                        Title = storeApproverDetails.Title,
                                        UserId = storeApproverDetails.UserId,
                                        EmailAddress = storeApproverDetails.Email,
                                        StaffNumber = storeApproverDetails.HRPostNumber
                                    };

                                    SaveErrorLog("GetApproverDetails", $"SIA Director found: {storeApproverDetails.Email}", "");
                                }
                            }
                        }

                        // If not found in UserStore, try Legacy Users table
                        if (string.IsNullOrEmpty(approverDetails.EmailAddress))
                        {
                            var legacySiaDirector = _context.Users
                                .Include(u => u.UserRoles)
                                .ThenInclude(ur => ur.Role)
                                .FirstOrDefault(u => u.IsActive &&
                                    u.UserRoles.Any(ur => ur.Role != null &&
                                        ur.Role.Name != null &&
                                        ur.Role.Name.Trim().ToLower() == "sia director"));

                            if (legacySiaDirector != null)
                            {
                                approverDetails = legacySiaDirector;
                                SaveErrorLog("GetApproverDetails", $"SIA Director found in Legacy table: {legacySiaDirector.EmailAddress}", "");
                            }
                        }
                        break;

                    case "financial business partner":
                        // Financial Business Partner is a ROLE
                        var fbpRole = _userStoreDbContext.Roles
                            .FirstOrDefault(r => r.RoleType != null &&
                                r.RoleType.Trim().ToLower() == "financial business partner" &&
                                r.IsActive);

                        if (fbpRole != null && fbpRole.RoleId != 0)
                        {
                            var userRole = _userStoreDbContext.UserRoles
                                .FirstOrDefault(u => u.RoleId == fbpRole.RoleId && u.IsActive);

                            if (userRole != null)
                            {
                                storeApproverDetails = _userStoreDbContext.Users
                                    .FirstOrDefault(u => u.UserId == userRole.UserId && u.IsActive);

                                if (storeApproverDetails != null)
                                {
                                    approverDetails = new User
                                    {
                                        Surname = storeApproverDetails.Surname,
                                        FirstName = storeApproverDetails.Name,
                                        Title = storeApproverDetails.Title,
                                        UserId = storeApproverDetails.UserId,
                                        EmailAddress = storeApproverDetails.Email,
                                        StaffNumber = storeApproverDetails.HRPostNumber
                                    };
                                }
                            }
                        }
                        break;
                }

                return approverDetails;
            }
            catch (Exception ex)
            {
                SaveErrorLog("GetApproverDetails", $"Error: {ex.Message} for role: {sendToValue}", "");
                return null;
            }
        }

        public async Task<List<Applications>> GetMyPreviousApplications(int userId)
        {

            var ids2 = await _userIdResolver.ResolveUserIdsAsyncV2(userId);

            //var ids2 = await _userIdResolver.ResolveUserIdsAsync(userId); // e.g., [299, 3208]
            if (ids2 == null || ids2.Count == 0)
                return new List<Applications>();

            var idSet = new HashSet<int>(ids2);

            var query = _context.Applications
                .AsNoTracking()
                .Where(a => idSet.Contains(a.UserId.Value))
                .Include(a => a.ApplicationStatus)
                .Include(a => a.Applicant)
                .Include(a => a.FundingCalls)
                .OrderByDescending(a => a.ApplicationEndDate);


            var sql = query.ToQueryString();
            var res = await query.ToListAsync();

            foreach (var application in res)
            {
                var fundingCall = application.FundingCalls;
                if (fundingCall != null)
                {
                    // Example of awaited work:
                    var appProjects = await _context.ApplicationsProjects
                        .Where(fc => fc.ApplicationsId == application.Id)
                        .ToListAsync();

                    fundingCall.FundingCallProjects =
                        await GetApplicationProjectsByApplicationId(application.Id);
                }
            }

            return res.OrderByDescending(c => c.ApplicationEndDate).ToList();
        }



        public async Task<List<MotivationLetterResponse>> CreateLinkUserMotivationLetter(List<MotivationLetterReadModel> model)
        {
            if (model == null || model.Count == 0)
                return new List<MotivationLetterResponse>();

            var batchGuid = Guid.NewGuid();

            var entities = model.Select(item => new LinkUserMotivationLetter
            {
                UserId = item.UserId ?? 0,
                FundingCallId = item.FundingCallId ?? 0,
                DocumentId = item.DocumentId,
                DocumentExtention = item.DocumentExtention,
                // DocumentFile = item.DocumentFile,
                Filename = item.Filename,
                UploadType = item.UploadType,
                DateAdded = DateTime.UtcNow,
                ApplicationId = item.ApplicationId,
                BatchGuid = batchGuid,
                DocumentGuid = Guid.NewGuid()

            }).ToList();

            await _context.LinkUserMotivationLetter.AddRangeAsync(entities);
            await _context.SaveChangesAsync();

            var result = entities.Select(e => new MotivationLetterResponse
            {
                Id = e.Id,
                UserId = e.UserId,
                FundingCallId = e.FundingCallId,
                ApplicationId = e.ApplicationId,
                DocumentId = e.DocumentId,
                Filename = e.Filename,
                DocumentExtention = e.DocumentExtention,
                UploadType = e.UploadType,
                DateAdded = e.DateAdded,
                BatchGuid = batchGuid,
                DocumentGuid = e.DocumentGuid

            }).ToList();

            var docStoreResult = await _appCircleService.UploadDocuments([.. result.Select(d => new DocumentCreationModel
                                    {
                                        DocumentGuid = d.DocumentGuid,
                                        BatchGuid = d.BatchGuid,
                                        OriginalDocumentName = d.Filename,
                                        DocumentContent = model[0].DocumentFile,
                                        IsArchived = false
                                    })]);
            if (!docStoreResult.IsSuccessStatusCode)
            {
                throw new Exception("Failed to upload documents to external document store");
            }

            return result;
        }

        public async Task<List<MotivationLetterReadModel>> CreateLinkUserMotivationLetterV2(List<MotivationLetterReadModel> model)
        {


            var test = new List<MotivationLetterReadModel>();


            foreach (var item in model)
            {

                var entity = new LinkUserMotivationLetter
                {
                    UserId = (int)item.UserId,
                    FundingCallId = (int)item.FundingCallId,
                    DocumentId = item.DocumentId,
                    DocumentExtention = item.DocumentExtention,
                    DocumentFile = item.DocumentFile,
                    Filename = item.Filename,
                    UploadType = item.UploadType,
                    DateAdded = DateTime.UtcNow
                };

                // _context.Set<LinkUserMotivationLetter>().Add(entity);

                await _context.LinkUserMotivationLetter.AddAsync(entity);

            }

            await _context.SaveChangesAsync();

            return null;
        }

        public async Task<ApplicationStatus> ApplicationStatusByName(string statusName)
        {
            if (string.IsNullOrWhiteSpace(statusName))
                return null;

            var normalized = statusName.Trim().ToLower();

            var status = await _context.ApplicationStatus
                .FirstOrDefaultAsync(o =>
                    o.StatusName != null &&
                    o.StatusName.ToLower().Trim() == normalized);

            if (status != null)
                return status;

            var statusCode = await _context.ApplicationStatus
                .FirstOrDefaultAsync(o =>
                    o.Status != null &&
                    o.Status.ToLower().Trim() == normalized);

            return statusCode;
        }

        private async Task<RfiResubmissionResolutionResult> ResolveRfiResubmissionStatusFromCommentsAsync(Applications application)
        {
            if (application == null)
                return null;

            var latestComment = await _context.Comments
                .Where(c => c.ApplicationsId == application.Id &&
                            c.UserStoreUserId.HasValue &&
                            c.UserStoreUserId.Value > 0)
                .OrderByDescending(c => c.Id)
                .AsNoTracking()
                .FirstOrDefaultAsync();

            if (latestComment?.UserStoreUserId == null || latestComment.UserStoreUserId.Value <= 0)
                return null;

            var commentUserStoreUserId = latestComment.UserStoreUserId.Value;

            var tempAssignment = await _userStoreDbContext.TemporaryUserRoles
                .Include(t => t.Role)
                .AsNoTracking()
                .Where(t =>
                    t.UserId == commentUserStoreUserId &&
                    t.ApplicationId == application.Id &&
                    t.IsActive)
                .OrderByDescending(t => t.TemporaryUserRoleId)
                .FirstOrDefaultAsync();

            if (tempAssignment != null)
            {
                var tempUser = await _userStoreDbContext.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.UserId == commentUserStoreUserId);

                var tempRoleType = tempAssignment.Role?.RoleType?.Trim();

                ApplicationStatus status = null;

                if (string.Equals(tempRoleType, "First Line Manager (Temporary)", StringComparison.OrdinalIgnoreCase))
                    status = await ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByHOD);
                else if (string.Equals(tempRoleType, "Second Line Manager (Temporary)", StringComparison.OrdinalIgnoreCase))
                    status = await ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByViceDean);
                else if (string.Equals(tempRoleType, "Fund Administrator (Temporary)", StringComparison.OrdinalIgnoreCase))
                    status = await ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByFA);
                else if (string.Equals(tempRoleType, "SIA Director (Temporary)", StringComparison.OrdinalIgnoreCase))
                    status = await ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalbySIA);

                if (status != null)
                {
                    return new RfiResubmissionResolutionResult
                    {
                        PendingStatus = status,
                        IsTemporaryApprover = true,
                        TemporaryUserId = tempUser?.UserId,
                        TemporaryUserEmail = tempUser?.Email,
                        TemporaryRoleType = tempRoleType
                    };
                }
            }

            var rfiUserStoreUser = await _userStoreDbContext.Users
                .Include(u => u.UserRoles)
                    .ThenInclude(ur => ur.Role)
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.UserId == commentUserStoreUserId);

            var rfiStaffNo = rfiUserStoreUser?.HRPostNumber?.Trim();

            var activeRoles = rfiUserStoreUser?.UserRoles?
                .Where(r => r.IsActive && r.Role != null && !string.IsNullOrWhiteSpace(r.Role.RoleType))
                .Select(r => r.Role.RoleType.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (activeRoles != null)
            {
                if (activeRoles.Contains("Fund Administrator"))
                {
                    return new RfiResubmissionResolutionResult
                    {
                        PendingStatus = await ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByFA)
                    };
                }

                if (activeRoles.Contains("SIA Director"))
                {
                    return new RfiResubmissionResolutionResult
                    {
                        PendingStatus = await ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalbySIA)
                    };
                }
            }

            if (application.ApplicantUserStoreUserId.HasValue)
            {
                var applicantUser = await _userStoreDbContext.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.UserId == application.ApplicantUserStoreUserId.Value);

                var hodStaffNo = applicantUser?.LineManagerStaffNumber?.Trim();
                var viceDeanStaffNo = applicantUser?.ViceDeanStaffNumber?.Trim();

                if (!string.IsNullOrWhiteSpace(rfiStaffNo) &&
                    !string.IsNullOrWhiteSpace(hodStaffNo) &&
                    rfiStaffNo.Equals(hodStaffNo, StringComparison.OrdinalIgnoreCase))
                {
                    return new RfiResubmissionResolutionResult
                    {
                        PendingStatus = await ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByHOD)
                    };
                }

                if (!string.IsNullOrWhiteSpace(rfiStaffNo) &&
                    !string.IsNullOrWhiteSpace(viceDeanStaffNo) &&
                    rfiStaffNo.Equals(viceDeanStaffNo, StringComparison.OrdinalIgnoreCase))
                {
                    return new RfiResubmissionResolutionResult
                    {
                        PendingStatus = await ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByViceDean)
                    };
                }
            }

            return null;
        }

        private static bool MatchesStatus(ApplicationStatus status, string value)
        {
            return
                (!string.IsNullOrWhiteSpace(status.Status) &&
                 status.Status.Trim().Equals(value, StringComparison.CurrentCultureIgnoreCase))
                ||
                (!string.IsNullOrWhiteSpace(status.StatusName) &&
                 status.StatusName.Trim().Equals(value, StringComparison.CurrentCultureIgnoreCase));
        }
        public async Task<bool> SubmitApplication(ApplicationSubmissionModel model)
        {
            var application = await _context.Applications
                .Include(a => a.Applicant)
                .Include(a => a.FundingCalls)
                .Include(a => a.ApplicationStatus)
                .FirstOrDefaultAsync(a => a.Id == model.ApplicationId);

            if (application == null)
            {
                SaveErrorLog("SubmitApplication", $"Application {model.ApplicationId} not found", "");
                return false;
            }

            // ============================================================
            // CAPTURE RESUBMISSION STATUS BEFORE CHANGING ANYTHING
            // ============================================================
            bool isResubmission = application.IsResubmission == true
                                  || application.RFIByFundAdmin == "Yes"
                                  || (application.ApplicationStatus != null &&
                                      !string.IsNullOrWhiteSpace(application.ApplicationStatus.Status) &&
                                      application.ApplicationStatus.Status.Equals(ApplicationStatuesConstants.ReturnedRorInfo, StringComparison.CurrentCultureIgnoreCase));

            SaveErrorLog("SubmitApplication", $"IsResubmission: {isResubmission}, IsResubmissionFlag: {application.IsResubmission}, RFIByFundAdmin: {application.RFIByFundAdmin}, Current Status: {application.ApplicationStatus?.Status}", application.ReferenceNumber ?? application.Id.ToString());

            if (application.Applicant == null && application.ApplicantUserStoreUserId.HasValue)
            {
                var userStoreUser = await _userStoreDbContext.Users
                    .FirstOrDefaultAsync(u => u.UserId == application.ApplicantUserStoreUserId.Value);

                if (userStoreUser != null)
                {
                    application.Applicant = new User() { EmailAddress = userStoreUser.Email };
                    await _context.SaveChangesAsync();
                }
                else
                {
                    SaveErrorLog("SubmitApplication", $"User not found in UserStore table : {application.ApplicantUserStoreUserId.Value}", application.Id.ToString());
                    return false;
                }
            }

            // Update application details
            application.FlightsChooseCheapest = model.FlightsChooseCheapest;
            application.FlightsCheapestExplanation = model.FlightsCheapestExplanation;
            application.AccomChooseCheapest = model.AccomChooseCheapest;
            application.AccomCheapestExplanation = model.AccomCheapestExplanation;
            application.FinancialMotivation = model.FinancialMotivation;
            application.ApplicantProgress = model.ApplicantProgress;
            application.OutputMeasure = model.OutputMeasure;
            application.OtherFunding = model.OtherFunding.ToString();
            application.FacultyContibution = model.FacultyContibution.ToString();
            application.DepartmentContribution = model.DepartmentContribution.ToString();
            application.ResearchFundsContribution = model.ResearchFundsContribution.ToString();
            application.DHETFundsRequested = model.DHETFundsRequested.ToString();
            application.OtherFundingSource = model.OtherFundingSource;
            application.TotalCost = model.TotalCost.ToString();
            application.RFIByFundAdmin = "No";
            application.LastModifiedDate = DateTime.Now;
            application.SubmittedDate = DateTime.Now;

            // Determine first approver: HOD normally, but if applicant's line manager is MEC then go to FA
            ApplicationStatus pendingStatus = null;
            var isRfiResubmission = application.ApplicationStatus != null && !string.IsNullOrWhiteSpace(application.ApplicationStatus.Status) &&
                application.ApplicationStatus.Status.Equals(ApplicationStatuesConstants.ReturnedRorInfo, StringComparison.CurrentCultureIgnoreCase);
            RfiResubmissionResolutionResult rfiResolution = null;
            if (isRfiResubmission)
            {
                rfiResolution = await ResolveRfiResubmissionStatusFromCommentsAsync(application);
                pendingStatus = rfiResolution?.PendingStatus;
            }
            else
            {
                if (application.ApplicantUserStoreUserId.HasValue)
                {
                    var applicantUser = await _userStoreDbContext.Users
                        .FirstOrDefaultAsync(u => u.UserId == application.ApplicantUserStoreUserId.Value);

                    var applicantManagerEmpNo = applicantUser?.LineManagerStaffNumber?.Trim();

                    var isApplicantManagerMec =
                        !string.IsNullOrWhiteSpace(applicantManagerEmpNo) &&
                        await CheckIfPersonIsMEC(applicantManagerEmpNo);

                    var pendingStatusCode = isApplicantManagerMec
                        ? ApplicationStatuesConstants.PendingApprovalByFA
                        : ApplicationStatuesConstants.PendingApprovalByHOD;

                    pendingStatus = await ApplicationStatusByName(pendingStatusCode);
                }
            }

            if (pendingStatus == null)
            {
                pendingStatus = await ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByHOD);
            }

            if (pendingStatus != null)
            {
                application.ApplicationStatusId = pendingStatus.ApplicationStatusId;
                application.ApplicationStatus = pendingStatus;
            }

            try
            {
                int rowsAffected = await _context.SaveChangesAsync();
                Console.WriteLine($"SaveChanges result: {rowsAffected} rows affected");

                if (string.IsNullOrEmpty(application.ReferenceNumber))
                {
                    var currentYear = DateTime.Now.Year.ToString();
                    var lastApplication = await _context.Applications
                        .Where(a => a.ReferenceNumber != null && a.ReferenceNumber.StartsWith(currentYear))
                        .OrderByDescending(a => a.ReferenceNumber)
                        .FirstOrDefaultAsync();

                    if (lastApplication == null)
                    {
                        application.ReferenceNumber = $"{currentYear}00001";
                    }
                    else
                    {
                        var lastNumber = int.Parse(lastApplication.ReferenceNumber.Substring(4));
                        var newNumber = lastNumber + 1;
                        application.ReferenceNumber = $"{currentYear}{newNumber:D5}";
                    }

                    await _context.SaveChangesAsync();
                }

                application.TotalCost = model.TotalCost.ToString();
                await _context.SaveChangesAsync();
                await _refresh.RefreshSingleCurrentApproverFromStatusAsync(application.Id, 0);
                await _context.Entry(application).ReloadAsync();

                var emailModel = new ApplicationDetailsViewModel
                {
                    Id = application.Id,
                    ReferenceNumber = application.ReferenceNumber
                };

                try
                {
                    // ============================================================
                    // PASS THE ISRESUBMISSION FLAG TO ALL EMAIL METHODS
                    // ============================================================
                    await _emailSentRepository.SendNewApplicantEmail(emailModel, isResubmission);

                    if (pendingStatus != null)
                    {
                        if (MatchesStatus(pendingStatus, ApplicationStatuesConstants.PendingApprovalByHOD))
                        {
                            await _emailSentRepository.SendNewApplicationHodEmailBody(emailModel, isResubmission);
                        }
                        else if (MatchesStatus(pendingStatus, ApplicationStatuesConstants.PendingApprovalByViceDean))
                        {
                            await _emailSentRepository.SendNewApplicationViceDeanReceivedEmail(emailModel, isResubmission);
                        }
                        else if (MatchesStatus(pendingStatus, ApplicationStatuesConstants.PendingApprovalByFA))
                        {
                            await _emailSentRepository.SendNewApplicationFundingAdminReceivedEmail(emailModel, isResubmission);
                        }
                        else if (MatchesStatus(pendingStatus, ApplicationStatuesConstants.PendingApprovalbySIA))
                        {
                            await _emailSentRepository.SendNewApplicationDirectorReceivedEmail(emailModel, isResubmission);
                        }
                    }

                    SaveErrorLog("SubmitApplication", $"Emails sent successfully. IsResubmission: {isResubmission}", application.ReferenceNumber);
                    Console.WriteLine("Emails sent successfully");
                }
                catch (Exception emailEx)
                {
                    SaveErrorLog("SubmitApplication", $"Email sending failed: {emailEx.Message}", application.ReferenceNumber);
                }

                return true;
            }
            catch (Exception ex)
            {
                SaveErrorLog("SubmitApplication", $"Error saving application: {ex.Message}", application.ReferenceNumber);
                return false;
            }
        }




        // Add this helper method
        private async Task<string> GenerateReferenceNumber()
        {
            var currentYear = DateTime.Now.Year.ToString();
            var lastApplication = await _context.Applications
                .Where(a => a.ReferenceNumber != null && a.ReferenceNumber.StartsWith(currentYear))
                .OrderByDescending(a => a.ReferenceNumber)
                .FirstOrDefaultAsync();

            if (lastApplication == null)
            {
                return $"{currentYear}00001";
            }

            var lastNumber = int.Parse(lastApplication.ReferenceNumber.Substring(4));
            var newNumber = lastNumber + 1;
            return $"{currentYear}{newNumber:D5}";
        }



        //public async Task<bool> SubmitApplication(ApplicationSubmissionModel model)
        //{
        //    var application = _context.Applications.FirstOrDefault(a => a.Id == model.ApplicationId);

        //    if (application != null)
        //    {
        //        // Track if this is a resubmission (application was previously returned for info)
        //        bool isResubmission = application.ApplicationStatus?.Status?.ToLower() == "returned for info" ||
        //                               application.RFIByFundAdmin == "Yes";
        //        // Update the new properties
        //        application.FlightsChooseCheapest = model.FlightsChooseCheapest; // or false
        //        application.FlightsCheapestExplanation = model.FlightsCheapestExplanation;
        //        application.AccomChooseCheapest = model.AccomChooseCheapest; // or true
        //        application.AccomCheapestExplanation = model.AccomCheapestExplanation;
        //        application.ApplicationStatusId = _context.ApplicationStatus.FirstOrDefault(s => s.StatusName.ToLower().Trim() == ApplicationStatusEnum.PendingApprovalByHod.GetDescription().ToLower().Trim())?.ApplicationStatusId ?? application.ApplicationStatusId;
        //        application.FinancialMotivation = model.FinancialMotivation;
        //        application.ApplicantProgress = model.ApplicantProgress;
        //        application.OutputMeasure = model.OutputMeasure;
        //        application.OtherFunding = model.OtherFunding.ToString();
        //        application.FacultyContibution = model.FacultyContibution.ToString();
        //        application.DepartmentContribution = model.DepartmentContribution.ToString();
        //        application.ResearchFundsContribution = model.ResearchFundsContribution.ToString();
        //        application.DHETFundsRequested = model.DHETFundsRequested.ToString();
        //        application.OtherFundingSource = model.OtherFundingSource;
        //        application.RFIByFundAdmin = "No"; //  Reset RFI flag
        //        application.LastModifiedDate = DateTime.Now; //  Update last modified date
        //        try
        //        {
        //            await _context.SaveChangesAsync();
        //        }
        //        catch (Exception ex)
        //        {

        //            throw;
        //        }
        //        // ADD THIS: Send resubmission notification to HOD if this was a resubmission
        //        if (isResubmission)
        //        {
        //            try
        //            {
        //                var emailModel = new ApplicationDetailsViewModel
        //                {
        //                    Id = application.Id,
        //                    ReferenceNumber = application.ReferenceNumber,
        //                    UserId = application.Applicant?.UserId ?? 0,
        //                    FundingCallDetailsId = application.FundingCalls?.Id ?? 0
        //                };

        //                await _emailSentRepository.SendResubmittedApplicationToHODEmail(emailModel);
        //            }
        //            catch (Exception emailEx)
        //            {
        //                SaveErrorLog("SubmitApplication", "Error sending resubmitted application email: " + emailEx.Message, application.ReferenceNumber);
        //            }
        //        }

        //        // Save changes to the database
        //        await _context.SaveChangesAsync();
        //    }
        //    return true;
        //}


        public async Task<MotivationLetterResponse> GetLinkUserMotivationLetter(int userId)
        {
            var result = await _context.Set<LinkUserMotivationLetter>()
                .AsNoTracking()
                .Where(x => x.UserId == userId)
                .OrderByDescending(x => x.Id)
                .Select(x => new MotivationLetterResponse
                {
                    Id = x.Id,
                    UserId = x.UserId,
                    FundingCallId = x.FundingCallId,
                    DocumentId = x.DocumentId,
                    DateAdded = x.DateAdded,
                    DocumentExtention = x.DocumentExtention,
                    Filename = x.Filename,
                    UploadType = x.UploadType,
                })
                .FirstOrDefaultAsync();



            return result;
        }

        public async Task<MotivationLetterReadModel> ViewMotivationLetterById(int documentId)
        {
            var entity = await _context.Set<LinkUserMotivationLetter>()
                .AsNoTracking()
                .Where(x => x.Id == documentId)
                .FirstOrDefaultAsync();

            if (entity is null)
                return null;

            var getDocumentByGuid = await _appCircleService.GetDocument(entity.DocumentGuid.ToString());

            return new MotivationLetterReadModel
            {
                Id = entity.Id,
                Filename = entity.Filename,
                UploadType = entity.UploadType,
                DocumentExtention = entity.DocumentExtention,
                DocumentFile = getDocumentByGuid.DocumentContent,
                FundingCallId = entity.FundingCallId,
                UserId = entity.UserId,
                DocumentId = entity.DocumentId,
                DateAdded = entity.DateAdded,
            };
        }

        public async Task<bool> DeleteMotivationLetterById(int documentId)
        {
            try
            {
                var entity = await _context.Set<LinkUserMotivationLetter>()
                    .FirstOrDefaultAsync(x => x.Id == documentId);

                if (entity == null)
                    return false;

                _context.Remove(entity);
                await _context.SaveChangesAsync();
                return true;
            }
            catch
            {
                return false;
            }
        }
        public async Task<Applications> UpdateApplicantDetails(ApplicationDetailsViewModel model)
        {
            if (model == null || model.Id <= 0)
                return null;

            var entity = await _context.Applications
                .Include(a => a.Applicant)
                .Include(a => a.FundingCalls)
                .Include(a => a.ApplicationStatus)
                .FirstOrDefaultAsync(a => a.Id == model.Id);

            if (entity == null)
                return null;

            entity.LastSavedStep = model.LastSavedStep;
            entity.FundingStartDate = model.FundingStartDate;
            entity.FundingEndDate = model.FundingEndDate;
            entity.ApplicantCategory = model.ApplicantCategory;
            entity.AppointmentCategory = model.AppointmentCategory;
            entity.CostCentreName = model.CostCentreName;
            entity.CostCentreNumber = model.CostCentreNumber;
            entity.PreviousFundingYear = model.PreviousFundingYear;
            entity.PreviousFundingAmount = model.PreviousFundingAmount;
            entity.PreviousFundingOutcome = model.PreviousFundingOutcome;
            entity.LastModifiedDate = DateTime.Now;

            if (model.FundingCallDetailsId > 0)
            {
                var fundingCall = await _context.FundingCalls
                    .FirstOrDefaultAsync(f => f.Id == model.FundingCallDetailsId);

                if (fundingCall != null)
                    entity.FundingCalls = fundingCall;
            }

            var currentStatus = entity.ApplicationStatus?.Status?.Trim();

            // Keep it incomplete while still editing the form,
            // but do not overwrite Returned for Info
            if (!string.Equals(currentStatus, "Returned for Info", StringComparison.OrdinalIgnoreCase))
            {
                var incompleteStatus = await _context.ApplicationStatus
                    .FirstOrDefaultAsync(s => s.Status != null &&
                                              s.Status.ToLower() == "incomplete");

                if (incompleteStatus != null)
                    entity.ApplicationStatus = incompleteStatus;
            }

            await _context.SaveChangesAsync();
            return entity;
        }
        public async Task<Applications> SaveImprovementStaffQualifications(ApplicationDetailsViewModel model)
        {
            try
            {
                var application = await _context.Applications
                    .FirstOrDefaultAsync(a => a.Id == model.Id);

                if (application == null)
                    return null;

                application.StudyingTowards = model.StudyingTowards;
                application.FirstYearRegistration = model.FirstYearRegistration;
                application.PlannedGraduationYear = model.PlannedGraduationYear;
                application.Describe = model.Describe;
                application.AppointmentDescribe = model.AppointmentDescribe;
                application.FieldOfStudy = model.FieldOfStudy;
                application.TitleOfThesis = model.TitleOfThesis;
                application.LastSavedStep = model.LastSavedStep;

                application.SupportRequired = model.SupportRequired != null
                    ? string.Join(",", model.SupportRequired)
                    : null;

                application.AppointmentOption = model.AppointmentOption != null
                    ? string.Join(",", model.AppointmentOption)
                    : null;

                await _context.SaveChangesAsync();

                return application;
            }
            catch (Exception ex)
            {
                throw new Exception("Error saving staff improvement details.", ex);
            }
        }




        public async Task<List<Applications>> GetAllIncompleteApplicationsByUserId(int userId)
        {
            try
            {
                if (userId == 0) return null;
                var user = await _userStoreDbContext.Users.FirstOrDefaultAsync(u => u.UserId == userId);

                if (user == null) return null;
                var application = await _context.Applications.Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).Where(f => f.ApplicantUserStoreUserId == user.UserId && f.ApplicationStatus.Status.ToLower() == ApplicationStatusEnum.Incomplete.GetDescription().ToLower()).ToListAsync();

                return application;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }

        public async Task<List<Applications>> SearchCompleteApplicationsByUserId(int userId)
        {
            try
            {
                if (userId == 0) return null;
                var user = await _userStoreDbContext.Users.FirstOrDefaultAsync(u => u.UserId == userId);

                if (user == null) return null;
                var application = await _context.Applications.Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).Where(f => f.ApplicantUserStoreUserId == user.UserId && f.ApplicationStatus.Status.ToLower() != ApplicationStatusEnum.Incomplete.GetDescription().ToLower()).ToListAsync();

                return application;

            }
            catch (Exception msg)
            {
                throw new NotImplementedException(msg.ToString());
            }
        }
    }

}



