using AutoMapper;
//using System.Data.Entity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UCDG.Persistence;
using UCDG.Persistence.Enums;
using UDCG.Application.Common.Constants;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.Application.Interface;
using UDCG.Application.Feature.Application.Resources;
using UDCG.Application.Feature.Emails.Interface;
using UDCG.Application.Interface;

namespace UCDG.Infrastructure.ExternalServices
{
    public class WorkFlowIntegrationService : IWorkFlowIntegrationService
    {
        private readonly IApplicationRepository _applicationRepository;
        private readonly IApplicationStatusRepository _applicationStatusRepository;
        private readonly UCDGDbContext _context;
        private readonly IEmailSentRepository _emailRepository;
        private readonly IMapper _mapper;
        private readonly UserStoreDbContext _userStore;

        public WorkFlowIntegrationService(IApplicationRepository applicationRepository, IApplicationStatusRepository applicationStatusRepository, UCDGDbContext context, IEmailSentRepository emailRepository, IMapper mapper, UserStoreDbContext userStore)
        {
            _applicationRepository = applicationRepository;
            _applicationStatusRepository = applicationStatusRepository;
            _context = context;
            _emailRepository = emailRepository;
            _mapper = mapper;
            _userStore = userStore;

        }

        public async Task<ApplicationStatus> GetApplicationStatusByRoleName(string roleName, string status, string username)
        {
            var applicationStatus = new ApplicationStatus();

            if (string.Equals(roleName, UserRolesConstants.HOD, StringComparison.CurrentCultureIgnoreCase))
            {
                if (username != "")
                {
                    var userDetails = _applicationRepository.GetUserDetailsByUserName(username);

                    if (userDetails != null)
                    {
                        var isMec = _applicationRepository.CheckIfPersonIsMEC(userDetails.Result.StaffNumber);

                        if (await isMec)
                        {
                            if (status.ToLower() == ApplicationStatuesConstants.Approved.ToLower())
                            {
                                var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByFA);
                                if (res != null)
                                    applicationStatus = res;
                            }
                        }
                        else
                        {
                            if (status.ToLower() == ApplicationStatuesConstants.Approved.ToLower())
                            {
                                var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ApprovedByHOD);
                                if (res != null)
                                    applicationStatus = res;
                            }
                        }
                    }
                }

            }
            if (roleName.ToLower() == UserRolesConstants.FundAdministrator.ToLower())
            {
                if (status.ToLower() == ApplicationStatuesConstants.Approved.ToLower())
                {
                    var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ApprovedByFundAdmin);
                    if (res != null)
                        applicationStatus = res;
                }
            }
            //if (roleName.ToLower() == UserRolesConstants.ViceDean.ToLower())
            //{
            //    if (status.ToLower() == ApplicationStatuesConstants.Approved.ToLower())
            //    {
            //        var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ApprovedbyViceDean);
            //        if (res != null)
            //            applicationStatus = res;
            //    }
            //}

            if (string.Equals(roleName, UserRolesConstants.ViceDean, StringComparison.CurrentCultureIgnoreCase))
            {
                if (username != "")
                {
                    var userDetails = _applicationRepository.GetUserDetailsByUserName(username);

                    if (userDetails != null)
                    {
                        var isMec = _applicationRepository.CheckIfPersonIsMEC(userDetails.Result.StaffNumber);
                        if (await isMec)
                        {
                            if (status.ToLower() == ApplicationStatuesConstants.Approved.ToLower())
                            {
                                var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByFA);
                                if (res != null)
                                    applicationStatus = res;
                            }
                        }
                        else
                        {
                            if (status.ToLower() == ApplicationStatuesConstants.Approved.ToLower())
                            {
                                var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ApprovedbyViceDean);
                                if (res != null)
                                    applicationStatus = res;
                            }
                        }
                    }
                }

            }
            if (roleName.ToLower() == UserRolesConstants.SIADirector.ToLower())
            {
                if (status.ToLower() == ApplicationStatuesConstants.Approved.ToLower())
                {
                    var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ApprovedBySIADirector);
                    if (res != null)
                        applicationStatus = res;
                }
            }
            if (roleName.ToLower() == UserRolesConstants.FinancialBusinessPartner.ToLower())
            {
                if (status.ToLower() == ApplicationStatuesConstants.Approved.ToLower())
                {
                    var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ApprovedByFinancialBusinessPartner);
                    if (res != null)
                        applicationStatus = res;
                }
            }
            //
            if (status.ToLower() == ApplicationStatuesConstants.Declined.ToLower())
            {
                var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.Declined);
                if (res != null)
                    applicationStatus = res;
            }
            if (status.ToLower() == ApplicationStatuesConstants.ReturnedRorInfo.ToLower())
            {
                var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ReturnedRorInfo);
                if (res != null)
                    applicationStatus = res;
            }
            //
            if (status.ToLower() == ApplicationStatuesConstants.AwardLetterAccepted.ToLower())
            {
                var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.AwardLetterAccepted);
                if (res != null)
                    applicationStatus = res;
            }

            if (status.ToLower() == ApplicationStatuesConstants.AwardLetterDeclined.ToLower())
            {
                var res = await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.AwardLetterDeclined);
                if (res != null)
                    applicationStatus = res;
            }

            return applicationStatus;
        }

        public async Task<ApplicationStatus> GetApplicationStatusByRoleNameV2(string roleName, string status, UserStoreUser userDetails)
        {
            var emptyStatus = new ApplicationStatus();

            if (string.IsNullOrWhiteSpace(status))
                return emptyStatus;

            // Final actions first
            if (status.Equals(ApplicationStatuesConstants.Declined, StringComparison.CurrentCultureIgnoreCase))
            {
                return await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.Declined)
                       ?? emptyStatus;
            }

            if (status.Equals(ApplicationStatuesConstants.ReturnedRorInfo, StringComparison.CurrentCultureIgnoreCase))
            {
                return await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ReturnedRorInfo)
                       ?? emptyStatus;
            }

            // Only approved logic below
            if (!status.Equals(ApplicationStatuesConstants.Approved, StringComparison.CurrentCultureIgnoreCase))
                return emptyStatus;

            // HOD approved -> next is normally Vice Dean,
            // but if HOD's manager is MEC, skip to Fund Admin
            if (string.Equals(roleName, UserRolesConstants.HOD, StringComparison.CurrentCultureIgnoreCase))
            {
                var nextApproverEmpNo = userDetails?.LineManagerStaffNumber?.Trim();

                var isNextApproverMec = !string.IsNullOrWhiteSpace(nextApproverEmpNo) && await _applicationRepository.CheckIfPersonIsMEC(nextApproverEmpNo);

                var nextStatusName = isNextApproverMec ? ApplicationStatuesConstants.PendingApprovalByFA
                    : ApplicationStatuesConstants.PendingApprovalByViceDean;

                return await _applicationStatusRepository.ApplicationStatusByName(nextStatusName)
                       ?? emptyStatus;
            }

            // Vice Dean approved -> always Fund Admin
            if (string.Equals(roleName, UserRolesConstants.ViceDean, StringComparison.CurrentCultureIgnoreCase))
            {
                return await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalByFA)
                       ?? emptyStatus;
            }

            // Fund Admin approved -> SIA Director
            if (string.Equals(roleName, UserRolesConstants.FundAdministrator, StringComparison.CurrentCultureIgnoreCase))
            {
                return await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.PendingApprovalbySIA)
                       ?? emptyStatus;
            }

            // SIA Director approved -> final approved by SIA Director
            if (string.Equals(roleName, UserRolesConstants.SIADirector, StringComparison.CurrentCultureIgnoreCase))
            {
                return await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ApprovedBySIADirector)
                       ?? emptyStatus;
            }

            if (string.Equals(roleName, UserRolesConstants.FinancialBusinessPartner, StringComparison.CurrentCultureIgnoreCase))
            {
                return await _applicationStatusRepository.ApplicationStatusByName(ApplicationStatuesConstants.ApprovedByFinancialBusinessPartner)
                       ?? emptyStatus;
            }

            return emptyStatus;
        }

        public string UpdateStatus(ApplicationStatus status, Guid referenceId, string username, string roleName)
        {
            var application = _context.Applications.Include(o => o.ApplicationStatus).FirstOrDefault(o => o.ReferenceId == referenceId);
            User approverName = _context.Users.FirstOrDefault(o => o.Username.ToLower().Trim() == username.ToLower().Trim());
            try
            {
                var newStatus = new ApplicationStatus();
                newStatus = status;
                if (application == null) return "Not found";
                application.ApplicationStatus = newStatus;
                application.LastModifierUsername = username;
                application.LastModifiedDate = DateTime.Now;

                _context.SaveChanges();

                var applicationViewModel = _mapper.Map<ApplicationDetailsViewModel>(application);

                var IsApproverisMec = CheckIfNextApproverIsMEC(approverName.StaffNumber);
                if (status.StatusName == ApplicationStatusEnum.AwawrdLetterAccepted.GetDescription())
                {
                    _applicationRepository.SaveErrorLog("UpdateStatus", "Skipping workflow email for award acceptance", referenceId.ToString());
                    return "Successfully updated - emails skipped";
                }

                //if ((!IsApproverisMec))
                //{
                //    _ = SendEmail(status, applicationViewModel, roleName, approverName);
                //}


                if (newStatus.StatusName.Equals(ApplicationStatuesConstants.ApprovedByHOD, StringComparison.CurrentCultureIgnoreCase))
                {
                    var IsNextApprover_isMec = CheckIfNextApproverIsMEC(approverName.HODStaffNUmber);
                    if (IsNextApprover_isMec == true)
                    {
                        var newStatusTemp = new ApplicationStatus();
                        newStatusTemp = new ApplicationStatus { Status = "Pending Approval by UCDG_Fund_Admin", StatusName = "Pending Approval by FA", ApplicationStatusId = 31 };
                        if (application == null) return "Not found";
                        application.ApplicationStatus = newStatusTemp;
                        application.LastModifierUsername = username;
                        application.LastModifiedDate = DateTime.Now;

                        _context.SaveChanges();

                        _ = SendEmail(newStatusTemp, applicationViewModel, roleName, approverName);
                    }
                }

                return "Successfully updated";
            }
            catch (Exception e)
            {
                _applicationRepository.SaveErrorLog("UpdateStatus", e.Message, "");

                return "Internal server error. " + e.Message;
            }
        }
        public bool UpdateStatusV2(ApplicationStatus status, Guid referenceId, UserStoreUser user, string role)
        {
            // IMPORTANT:
            // Do not resolve workflow approvers from legacy Users when ApplicantUserStoreUserId exists.
            // UserStore is the source of truth for approvers and org hierarchy.
            //
            // Legacy Users should only be used to obtain applicant staff number for true legacy rows.
            // Once a staff number is available, use the current org hierarchy/refresh logic to resolve routing.
            //
            // Approvers who need to action items must exist in UserStore because login sync creates/updates them.
            // Approver routing is handled by RefreshSingleCurrentApproverFromStatusAsync(...).


            var application = _context.Applications
                .Include(o => o.ApplicationStatus)
                .FirstOrDefault(o => o.ReferenceId == referenceId);

            if (user == null)
            {
                _applicationRepository.SaveErrorLog("UpdateStatusV2", "UserStoreUser parameter is null", referenceId.ToString());
                return false;
            }

            if (application == null)
                return false;

            if (status == null || string.IsNullOrWhiteSpace(status.StatusName))
            {
                _applicationRepository.SaveErrorLog("UpdateStatusV2", "Status or StatusName is null", referenceId.ToString());
                return false;
            }

            try
            {
                application.ApplicationStatusId = status.ApplicationStatusId;
                application.LastModifierUsername = user.Username;
                application.LastModifiedDate = DateTime.Now;

                _context.SaveChanges();

                return true;
            }
            catch (Exception e)
            {
                _applicationRepository.SaveErrorLog("UpdateStatusV2", e.Message, referenceId.ToString());
                return false;
            }
        }
        public bool CheckIfNextApproverIsMEC(string empNo)
        {
            bool isMec = false;
            try
            {
                isMec = _context.MecMembers.Any(u => u.EmployeeNo == empNo);


                return isMec;

            }
            catch (Exception msg)
            {
                return false;
            }
        }


        public async Task SendEmail(ApplicationStatus status, ApplicationDetailsViewModel application, string roleName, User approverName)
        {

            try
            {
                var model = new ApplicationDetailsViewModel
                {
                    Id = application.Id,
                    ReferenceNumber = application.ReferenceNumber
                };

                // var title = char.ToUpper(approverName.Title[0]) + "" + approverName.Title.Substring(1).ToLower();
                var fullName = approverName.FirstName + " " + approverName.Surname;

                if (model.Id != 0)
                {
                    var result = LoadSendMailDbObjects(application, approverName, model);

                    // Access the results
                    Applications entity = result.Entity;
                    var temporaryApproverResult = result.TemporaryApproverResult;
                    var declineReason = result.DeclineReason;


                    var reason = string.IsNullOrEmpty(declineReason?.Comment)
                                    ? "Please login to view why your application was declined"
                                    : declineReason.Comment;

                    var applicantAddress = entity?.Applicant?.EmailAddress ?? approverName.EmailAddress;
                    var approverUsername = approverName.Username;


                    if (entity != null)
                    {
                        if (temporaryApproverResult.Count > 0)
                        {

                            var lstTempApprover = new List<ApplicationApproversViewModel>();

                            var temporaryApprover = temporaryApproverResult
                                                    .Select(t => new
                                                    {
                                                        emailAddress = t.User.Email,
                                                        fullTitle = t.User.Name + " " + t.User.Surname
                                                    }
                                                    ).FirstOrDefault();


                            lstTempApprover.Add(new ApplicationApproversViewModel { EmailAddress = temporaryApprover.emailAddress, FullTittle = temporaryApprover.fullTitle });

                            _emailRepository.SendNotificationEmail(model, approverName, entity, "Temporary Approver", "Application Approved - Temporary Approver HOD", "SendNewApplicationTemporaryApproverApprovedEmail", lstTempApprover, "");
                        }

                        SendNotificationEmailBasedOnRoleAndStatus(status, roleName, model, approverName, entity, approverUsername, reason);
                    }
                }
            }
            catch (Exception ex)
            {
                _applicationRepository.SaveErrorLog("SendEmail", "Error:" + ex.Message, "");

            }
        }
        public void SendNotificationEmailBasedOnRoleAndStatus(ApplicationStatus status, string roleName, ApplicationDetailsViewModel model, User approverName, Applications entity, string approverUsername, string reason)
        {
            var role = roleName.ToLower();

            // Add null check for status
            if (status == null || string.IsNullOrEmpty(status.StatusName))
            {
                _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                    $"Status or StatusName is null for role: {roleName}, ApplicationId: {entity?.Id}",
                    entity?.ReferenceNumber ?? "Unknown");
                return;
            }

            // Normalize status name for comparison
            var statusName = status.StatusName.ToLower().Trim();

            _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                $"Processing - Role: {roleName}, StatusName: {statusName}, ApplicationId: {entity?.Id}",
                entity?.ReferenceNumber ?? "Unknown");

            // REMOVED: All email sending logic
            // Emails are now sent directly from the controller

            // Just log what would have been sent (for debugging)
            switch (role)
            {
                case var _ when role == UserRolesConstants.HOD.ToLower():
                    if (statusName.Contains("approvedbyhod") ||
                        statusName.Contains("approved by hod") ||
                        statusName == ApplicationStatuesConstants.ApprovedByHOD.ToLower())
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"HOD Approved - Emails would be sent to Applicant and Vice Dean for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    else if (statusName.Contains("declined"))
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"HOD Declined - Email would be sent to Applicant for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    else if (statusName.Contains("returned") || statusName.Contains("rfi"))
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"HOD RFI - Email would be sent to Applicant for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    break;

                case var _ when role == UserRolesConstants.ViceDean.ToLower():
                    if (statusName.Contains("approvedbyvicedean") ||
                        statusName.Contains("approved by vice dean") ||
                        statusName == ApplicationStatuesConstants.ApprovedbyViceDean.ToLower())
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"Vice Dean Approved - Emails would be sent to Applicant, HOD, and Fund Admin for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    else if (statusName.Contains("declined"))
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"Vice Dean Declined - Emails would be sent to Applicant and HOD for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    else if (statusName.Contains("returned") || statusName.Contains("rfi"))
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"Vice Dean RFI - Emails would be sent to Applicant and HOD for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    break;

                case var _ when role == UserRolesConstants.FundAdministrator.ToLower():
                    if (statusName.Contains("approvedbyfundadmin") ||
                        statusName.Contains("approved by fund admin") ||
                        statusName == ApplicationStatuesConstants.ApprovedByFundAdmin.ToLower())
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"Fund Admin Approved - Emails would be sent to Applicant, HOD, Vice Dean, and SIA Director for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    else if (statusName.Contains("declined"))
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"Fund Admin Declined - Emails would be sent to Applicant, HOD, and Vice Dean for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    else if (statusName.Contains("returned") || statusName.Contains("rfi"))
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"Fund Admin RFI - Emails would be sent to Applicant, HOD, and Vice Dean for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    break;

                case var _ when role == UserRolesConstants.SIADirector.ToLower():
                    if (statusName.Contains("approvedbysiadirector") ||
                        statusName.Contains("approved by sia") ||
                        statusName == ApplicationStatuesConstants.ApprovedBySIADirector.ToLower())
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"SIA Director Approved - Award Letter email would be sent to Applicant for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    else if (statusName.Contains("declined"))
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"SIA Director Declined - Email would be sent to Applicant for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    else if (statusName.Contains("returned") || statusName.Contains("rfi"))
                    {
                        _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                            $"SIA Director RFI - Email would be sent to Applicant for AppId: {entity?.Id}",
                            entity?.ReferenceNumber ?? "Unknown");
                    }
                    break;

                default:
                    _applicationRepository.SaveErrorLog("SendNotificationEmailBasedOnRoleAndStatus",
                        $"Unknown role: {roleName}, StatusName: {statusName}",
                        entity?.ReferenceNumber ?? "Unknown");
                    break;
            }
        }
        public List<ApplicationApproversViewModel> GetApproversDetailsByStaffNo(Applications entity, string sendToValue, string Currentusername)
        {
            var lstResults = new List<ApplicationApproversViewModel>();

            try
            {
                if (entity != null && sendToValue != "Applicant")
                {
                    var fullTitle = string.Empty;
                    var emailAddress = "";

                    if (entity.UserId != 0 || entity.ApplicantUserStoreUserId != 0)
                    {
                        var applicantDetails = _userStore.Users.FirstOrDefault(c => c.UserId == entity.ApplicantUserStoreUserId);

                        // HOD - from UserStore
                        if (sendToValue.ToLower().Trim() == "hod")
                        {
                            if (!string.IsNullOrEmpty(applicantDetails?.LineManagerStaffNumber))
                            {
                                // Try UserStore first
                                var approverDetails = _userStore.Users
                                    .Include(o => o.UserRoles)
                                    .ThenInclude(o => o.Role)
                                    .FirstOrDefault(u => u.HRPostNumber != null && u.HRPostNumber.Trim() == applicantDetails.LineManagerStaffNumber.Trim() && u.IsActive);

                                // If not found in UserStore, try Legacy
                                if (approverDetails == null)
                                {
                                    var legacyApprover = _context.Users
                                        .FirstOrDefault(u => u.StaffNumber != null && u.StaffNumber.Trim() == applicantDetails.LineManagerStaffNumber.Trim());

                                    if (legacyApprover != null)
                                    {
                                        fullTitle = legacyApprover.FirstName + " " + legacyApprover.Surname;
                                        emailAddress = legacyApprover.EmailAddress;
                                    }
                                }
                                else
                                {
                                    var title = !string.IsNullOrEmpty(approverDetails.Title)
                                        ? char.ToUpper(approverDetails.Title[0]) + approverDetails.Title.Substring(1).ToLower()
                                        : "";
                                    fullTitle = approverDetails.Name + " " + approverDetails.Surname;
                                    emailAddress = approverDetails.Email;
                                }
                            }
                        }

                        // Vice Dean - from UserStore
                        else if (sendToValue.ToLower().Trim() == "executive / vice dean")
                        {
                            if (!string.IsNullOrEmpty(applicantDetails?.ViceDeanStaffNumber))
                            {
                                // Try UserStore first
                                var approverDetails = _userStore.Users
                                    .Include(o => o.UserRoles)
                                    .ThenInclude(o => o.Role)
                                    .FirstOrDefault(u => u.HRPostNumber != null && u.HRPostNumber.Trim() == applicantDetails.ViceDeanStaffNumber.Trim() && u.IsActive);

                                // If not found in UserStore, try Legacy
                                if (approverDetails == null)
                                {
                                    var legacyApprover = _context.Users
                                        .FirstOrDefault(u => u.StaffNumber != null && u.StaffNumber.Trim() == applicantDetails.ViceDeanStaffNumber.Trim());

                                    if (legacyApprover != null)
                                    {
                                        fullTitle = legacyApprover.FirstName + " " + legacyApprover.Surname;
                                        emailAddress = legacyApprover.EmailAddress;
                                    }
                                }
                                else
                                {
                                    var title = !string.IsNullOrEmpty(approverDetails.Title)
                                        ? char.ToUpper(approverDetails.Title[0]) + approverDetails.Title.Substring(1).ToLower()
                                        : "";
                                    fullTitle = approverDetails.Name + " " + approverDetails.Surname;
                                    emailAddress = approverDetails.Email;
                                }
                            }
                        }

                        // Fund Administrator - from Roles
                        else if (sendToValue.ToLower().Trim() == "fund administrator")
                        {
                            var roleName = AssignableUserRoles.FundAdministrator.GetDescription();

                            // Find role without using ToLower/Trim in LINQ
                            var fundAdminRole = _userStore.Roles
                                .AsEnumerable()
                                .FirstOrDefault(r => r.Name != null && string.Equals(r.Name.Trim(), roleName, StringComparison.OrdinalIgnoreCase));

                            if (fundAdminRole != null && fundAdminRole.RoleId != 0)
                            {
                                var userRole = _userStore.UserRoles
                                    .FirstOrDefault(u => u.RoleId == fundAdminRole.RoleId && u.IsActive);

                                if (userRole != null)
                                {
                                    // Try UserStore first
                                    var approverDetails = _userStore.Users
                                        .FirstOrDefault(u => u.UserId == userRole.UserId && u.IsActive);

                                    if (approverDetails != null)
                                    {
                                        fullTitle = approverDetails.Name + " " + approverDetails.Surname;
                                        emailAddress = approverDetails.Email;
                                    }

                                    // If not found in UserStore, try Legacy
                                    if (string.IsNullOrEmpty(emailAddress))
                                    {
                                        var legacyApprover = _context.Users
                                            .FirstOrDefault(u => u.UserId == userRole.UserId);

                                        if (legacyApprover != null)
                                        {
                                            fullTitle = legacyApprover.FirstName + " " + legacyApprover.Surname;
                                            emailAddress = legacyApprover.EmailAddress;
                                        }
                                    }
                                }
                            }
                        }

                        // SIA Director - from Roles
                        else if (sendToValue.ToLower().Trim() == "sia director")
                        {
                            var roleName = AssignableUserRoles.SIADirector.GetDescription();

                            var siaRole = _userStore.Roles
                                .AsEnumerable()
                                .FirstOrDefault(r => r.Name != null && string.Equals(r.Name.Trim(), roleName, StringComparison.OrdinalIgnoreCase));

                            if (siaRole != null && siaRole.RoleId != 0)
                            {
                                var userRole = _userStore.UserRoles
                                    .FirstOrDefault(u => u.RoleId == siaRole.RoleId && u.IsActive);

                                if (userRole != null)
                                {
                                    var approverDetails = _userStore.Users
                                        .FirstOrDefault(u => u.UserId == userRole.UserId && u.IsActive);

                                    if (approverDetails != null)
                                    {
                                        fullTitle = approverDetails.Name + " " + approverDetails.Surname;
                                        emailAddress = approverDetails.Email;
                                    }

                                    if (string.IsNullOrEmpty(emailAddress))
                                    {
                                        var legacyApprover = _context.Users
                                            .FirstOrDefault(u => u.UserId == userRole.UserId);

                                        if (legacyApprover != null)
                                        {
                                            fullTitle = legacyApprover.FirstName + " " + legacyApprover.Surname;
                                            emailAddress = legacyApprover.EmailAddress;
                                        }
                                    }
                                }
                            }
                        }

                        // Financial Business Partner - from Roles
                        else if (sendToValue.ToLower().Trim() == "financial business partner")
                        {
                            var roleName = AssignableUserRoles.FinancialBusinessPartner.GetDescription();

                            var fbpRole = _userStore.Roles
                                .AsEnumerable()
                                .FirstOrDefault(r => r.Name != null && string.Equals(r.Name.Trim(), roleName, StringComparison.OrdinalIgnoreCase));

                            if (fbpRole != null && fbpRole.RoleId != 0)
                            {
                                var userRole = _userStore.UserRoles
                                    .FirstOrDefault(u => u.RoleId == fbpRole.RoleId && u.IsActive);

                                if (userRole != null)
                                {
                                    var approverDetails = _userStore.Users
                                        .FirstOrDefault(u => u.UserId == userRole.UserId && u.IsActive);

                                    if (approverDetails != null)
                                    {
                                        fullTitle = approverDetails.Name + " " + approverDetails.Surname;
                                        emailAddress = approverDetails.Email;
                                    }

                                    if (string.IsNullOrEmpty(emailAddress))
                                    {
                                        var legacyApprover = _context.Users
                                            .FirstOrDefault(u => u.UserId == userRole.UserId);

                                        if (legacyApprover != null)
                                        {
                                            fullTitle = legacyApprover.FirstName + " " + legacyApprover.Surname;
                                            emailAddress = legacyApprover.EmailAddress;
                                        }
                                    }
                                }
                            }
                        }

                        // Temporary Approver
                        else if (sendToValue.ToLower().Trim() == "temporary approver")
                        {
                            var roleName = AssignableUserRoles.TemporaryApprover.GetDescription();

                            var tempRole = _userStore.Roles
                                .AsEnumerable()
                                .FirstOrDefault(r => r.Name != null && string.Equals(r.Name.Trim(), roleName, StringComparison.OrdinalIgnoreCase));

                            if (tempRole != null && tempRole.RoleId != 0)
                            {
                                var userRole = _userStore.UserRoles
                                    .FirstOrDefault(u => u.RoleId == tempRole.RoleId && u.IsActive);

                                if (userRole != null)
                                {
                                    var approverDetails = _userStore.Users
                                        .FirstOrDefault(u => u.UserId == userRole.UserId && u.IsActive);

                                    if (approverDetails != null)
                                    {
                                        fullTitle = approverDetails.Name + " " + approverDetails.Surname;
                                        emailAddress = approverDetails.Email;
                                    }
                                }
                            }
                        }

                        fullTitle = !string.IsNullOrEmpty(fullTitle) ? fullTitle : string.Empty;
                        emailAddress = !string.IsNullOrEmpty(emailAddress) ? emailAddress : string.Empty;

                        if (!string.IsNullOrEmpty(fullTitle) && !string.IsNullOrEmpty(emailAddress))
                        {
                            lstResults.Add(new ApplicationApproversViewModel { EmailAddress = emailAddress, FullTittle = fullTitle });
                        }
                    }
                }

                return lstResults;
            }
            catch (Exception ex)
            {
                _applicationRepository.SaveErrorLog("GetApproversDetailsByStaffNo", ex.Message, sendToValue);
                return lstResults;
            }
        }

        public loadSendMailDbObjectsResult LoadSendMailDbObjects(ApplicationDetailsViewModel application, User approverName, ApplicationDetailsViewModel model)
        {
            try
            {
                var entity = _context.Applications.AsNoTracking()
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .FirstOrDefault(f => f.Id == model.Id);

                var temporaryApproverResult = _context.TemporaryApproverApplications
                    .AsNoTracking()
                    //.Include(t => t.User)
                    .Where(t => t.Applications.Id == application.Id && t.UserId == approverName.UserId)
                    .Take(1)
                    .Select(t => new TemporaryApproverApplications
                    {
                        Id = t.Id,
                        ApprovedAs = t.ApprovedAs,
                        //User = t.User
                    })
                    .ToList();

                if (temporaryApproverResult.Count > 1)
                {
                    temporaryApproverResult[0].User = _userStore.Users.Where(u => u.UserId == approverName.UserId).FirstOrDefault();
                }

                var declineReason = _context.Comments.AsNoTracking()
                    .Where(c => c.ApplicationsId == application.Id)
                    .OrderByDescending(c => c.Id)
                    .FirstOrDefault();

                return new loadSendMailDbObjectsResult
                {
                    Entity = entity,
                    TemporaryApproverResult = temporaryApproverResult,
                    DeclineReason = declineReason
                };
            }
            catch (Exception ex)
            {
                _applicationRepository.SaveErrorLog("SendEmail", "Error:" + ex.Message, "");

                return new loadSendMailDbObjectsResult
                {
                    Entity = null,
                    TemporaryApproverResult = null,
                    DeclineReason = null
                };
            }
        }



        public async Task SendApplicationReturnedForInfoEmail(ApplicationStatus status, ApplicationDetailsViewModel application, string roleName, User approverName, string reason)
        {
            try
            {
                var entity = await _context.Applications
                    .Include(a => a.Applicant)
                    .Include(a => a.FundingCalls)
                    .FirstOrDefaultAsync(a => a.Id == application.Id);

                if (entity == null) return;

                var model = new ApplicationDetailsViewModel
                {
                    Id = application.Id,
                    ReferenceNumber = application.ReferenceNumber
                };

                var title = char.ToUpper(approverName.Title[0]) + "" + approverName.Title.Substring(1).ToLower();
                var fullName = title + " " + approverName.FirstName + " " + approverName.Surname;


                var lstApprover = new List<ApplicationApproversViewModel>();

                _emailRepository.SendNotificationEmail(
                    model,
                    approverName,
                    entity,
                    "Applicant",
                    "Application Returned for Information",
                    "ApplicationRFL",
                    lstApprover,
                    reason
                );
            }
            catch (Exception ex)
            {
                _applicationRepository.SaveErrorLog("SendApplicationReturnedForInfoEmail", ex.Message, "");
            }
        }

        public async Task SendProgressReportReminderEmail(Applications entity)
        {
            try
            {
                var model = new ApplicationDetailsViewModel
                {
                    Id = entity.Id,
                    ReferenceNumber = entity.ReferenceNumber
                };

                var user = await _context.Users.FirstOrDefaultAsync(u => u.UserId == entity.Applicant.UserId);

                if (user == null) return;

                var title = char.ToUpper(user.Title[0]) + "" + user.Title.Substring(1).ToLower();
                var fullName = title + " " + user.FirstName + " " + user.Surname;

                var lstApprover = new List<ApplicationApproversViewModel>();


                _emailRepository.SendNotificationEmail(
                    model,
                    user,
                    entity,
                    "Applicant",
                    "Progress Report Reminder",
                    "SendApplicantProgressReportReminder",
                    lstApprover,
                    ""
                );
            }
            catch (Exception ex)
            {
                _applicationRepository.SaveErrorLog("SendProgressReportReminderEmail", ex.Message, "");
            }
        }

        //public async Task SendAwardLetterAcceptedNotification(ApplicationDetailsViewModel model, User approverName, Applications entity)
        //{
        //    try
        //    {
        //        var roleMappings = new List<(string RoleName, string EmailSubject, string EmailTemplate)>
        //{
        //    ("HOD", "Award Letter Accepted - HOD", "ApplicantAcceptingAwardLetterHOD"),
        //    ("Executive / Vice Dean", "Award Letter Accepted - Executive Dean / Vice Dean", "ApplicantAcceptingAwardLetterVC"),
        //    ("Fund Administrator", "Award Letter Accepted - Fund Admin", "ApplicantAcceptingAwardLetterFundAdmin"),
        //    ("SIA Director", "Award Letter Accepted - SIA Director", "ApplicantAcceptingAwardLetterSIA"),
        //    ("Financial Business Partner", "Award Letter Accepted - FBP", "ApplicantAcceptingAwardLetterFBP")
        //};

        //        foreach (var mapping in roleMappings)
        //        {
        //            var approverDetails = GetApproversDetailsByStaffNo(
        //                entity,
        //                mapping.RoleName,
        //                approverName.Username
        //            );

        //            if (approverDetails.Any())
        //            {
        //                _emailRepository.SendNotificationEmail(
        //                    model,
        //                    approverName,
        //                    entity,
        //                    mapping.RoleName,
        //                    mapping.EmailSubject,
        //                    mapping.EmailTemplate,
        //                    approverDetails,
        //                    ""
        //                );
        //            }
        //        }


        //        var applicantDetails = new List<ApplicationApproversViewModel>
        //{
        //    new ApplicationApproversViewModel
        //    {
        //        EmailAddress = entity.Applicant.EmailAddress,
        //        FullTittle = $"{entity.Applicant.FirstName} {entity.Applicant.Surname}"
        //    }
        //};

        //        _emailRepository.SendNotificationEmail(
        //            model,
        //            approverName,
        //            entity,
        //            "Applicant",
        //            "Award Letter Accepted Confirmation",
        //            "ApplicantAcceptingAwardLetter",
        //            applicantDetails,
        //            ""
        //        );
        //    }
        //    catch (Exception ex)
        //    {
        //        _applicationRepository.SaveErrorLog("SendAwardLetterAcceptedNotification", ex.Message, "");
        //    }
        //}

        public async Task SendAwardLetterDeclinedNotification(ApplicationDetailsViewModel model, User approverName, Applications entity, string reason)
        {
            try
            {
                var roleMappings = new List<(string RoleName, string EmailSubject, string EmailTemplate)>
        {
            ("SIA Director", "Award Letter Declined - SIA Director", "ApplicantFBPDecliningAwardLetter"),
            ("Financial Business Partner", "Award Letter Declined - FBP", "ApplicantFBPDecliningAwardLetter"),
            ("Fund Administrator", "Award Letter Declined - Fund Admin", "ApplicantFundAdminDecliningAwardLetter")
        };

                foreach (var mapping in roleMappings)
                {
                    var approverDetails = GetApproversDetailsByStaffNo(
                        entity,
                        mapping.RoleName,
                        approverName.Username
                    );

                    if (approverDetails.Any())
                    {
                        _emailRepository.SendNotificationEmail(
                            model,
                            approverName,
                            entity,
                            mapping.RoleName,
                            mapping.EmailSubject,
                            mapping.EmailTemplate,
                            approverDetails,
                            reason
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                _applicationRepository.SaveErrorLog("SendAwardLetterDeclinedNotification", ex.Message, "");
            }
        }
        public class loadSendMailDbObjectsResult
        {
            public Applications Entity { get; set; }
            public List<TemporaryApproverApplications> TemporaryApproverResult { get; set; }
            public Comments DeclineReason { get; set; }
        }

    }
}
