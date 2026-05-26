
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json.Linq;
using System;

using System.Collections.Generic;

using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UCDG.Persistence.Enums;
using UDCG.Application.Common;
using UDCG.Application.Common.Constants;
using UDCG.Application.Feature.Application;

using UDCG.Application.Feature.Application.Resources;
using UDCG.Application.Feature.Emails.Interface;
using UDCG.Application.Feature.Notifications.Resources;
using UDCG.Application.Feature.ProgressReport;
using UDCG.Application.Interface;
using static System.Net.Mime.MediaTypeNames;

namespace UCDG.Persistence.Repositories
{
    public class EmailSentRepository : IEmailSentRepository
    {
        private readonly UCDGDbContext _context;
        private readonly UserStoreDbContext _userStore;
        private readonly INotificationService _notificationService;
        private readonly IConfiguration _config;
        private readonly ApiInfoModel _apiInfo;
        private readonly IIntegrationCircleService _integrationCircleService;

        public EmailSentRepository(UCDGDbContext context, INotificationService notificationService, IConfiguration config, IOptions<ApiInfoModel> apiInfo, UserStoreDbContext userStore, IIntegrationCircleService integrationCircleService)
        {

            _context = context;
            _notificationService = notificationService;
            _config = config;
            _apiInfo = apiInfo.Value;
            _notificationService.ApiInfo = _apiInfo;
            _userStore = userStore;
            _integrationCircleService = integrationCircleService;
        }

        public void SaveEmailErrorLog(string functionality, string applicationError, string parameterValue)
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


        public List<string> LstGenerateReminderDatesQA()
        {
            var lstReminderDates = new List<string>();

            try
            {
                //var reminderStartDate = DateTime.Now.AddDays(1);

                var reminderStartDateValue = DateTime.Now.AddDays(1);

                //var reminderEndDate = DateTime.Now.AddDays(3);

                var firstMonday = reminderStartDateValue;
                while (firstMonday.DayOfWeek != DayOfWeek.Wednesday)
                {
                    firstMonday = firstMonday.AddDays(1);
                }

                var reminderEndDateValue = firstMonday.AddDays(2);
                for (var date = firstMonday; date <= reminderEndDateValue; date = date.AddDays(1))
                {
                    if (lstReminderDates.Count == 2)
                    {
                        if (reminderEndDateValue.DayOfWeek == DayOfWeek.Saturday)
                            lstReminderDates.Add(reminderEndDateValue.AddDays(2).Date.AddHours(6).ToString("yyyy-MM-ddTHH:mm:ss.fffZ"));
                        if (reminderEndDateValue.DayOfWeek == DayOfWeek.Sunday)
                            lstReminderDates.Add(reminderEndDateValue.AddDays(1).Date.AddHours(6).ToString("yyyy-MM-ddTHH:mm:ss.fffZ"));

                        if (reminderEndDateValue.DayOfWeek != DayOfWeek.Saturday && reminderEndDateValue.DayOfWeek != DayOfWeek.Sunday)
                            lstReminderDates.Add(reminderEndDateValue.Date.AddHours(6).ToString("yyyy-MM-ddTHH:mm:ss.fffZ"));
                    }
                    else if (!IsLastWeekOfJanuary(date))
                    {
                        lstReminderDates.Add(date.Date.AddHours(6).ToString("yyyy-MM-ddTHH:mm:ss.fffZ"));
                    }
                }

                return lstReminderDates;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("lstGenerateReminderDates()", "Error: Unable to Generate ReminderDates " + ex.Message, "");
                return lstReminderDates;
            }
        }


        public List<string> LstGenerateReminderDates()
        {
            var lstReminderDates = new List<string>();

            try
            {
                var reminderStartDate = _config.GetSection("AppSettings:ProgressReportReminderStartDate").Value;

                var reminderStartDateValue = DateTime.Parse(DateTime.Now.Year + reminderStartDate);

                var reminderEndDate = _config.GetSection("AppSettings:ProgressReportReminderEndDate").Value;

                var reminderEndDateValue = DateTime.Parse(DateTime.Now.Year + 1 + reminderEndDate);

                var firstMonday = reminderStartDateValue;
                while (firstMonday.DayOfWeek != DayOfWeek.Monday)
                {
                    firstMonday = firstMonday.AddDays(1);
                }

                for (var date = firstMonday; date <= reminderEndDateValue; date = date.AddDays(14))
                {
                    if (lstReminderDates.Count == 2)
                    {
                        if (reminderEndDateValue.DayOfWeek == DayOfWeek.Saturday)
                            lstReminderDates.Add(reminderEndDateValue.AddDays(2).Date.AddHours(6).ToString("yyyy-MM-ddTHH:mm:ss.fffZ"));
                        if (reminderEndDateValue.DayOfWeek == DayOfWeek.Sunday)
                            lstReminderDates.Add(reminderEndDateValue.AddDays(1).Date.AddHours(6).ToString("yyyy-MM-ddTHH:mm:ss.fffZ"));

                        if (reminderEndDateValue.DayOfWeek != DayOfWeek.Saturday && reminderEndDateValue.DayOfWeek != DayOfWeek.Sunday)
                            lstReminderDates.Add(reminderEndDateValue.Date.AddHours(6).ToString("yyyy-MM-ddTHH:mm:ss.fffZ"));
                    }
                    else if (!IsLastWeekOfJanuary(date))
                    {
                        lstReminderDates.Add(date.Date.AddHours(6).ToString("yyyy-MM-ddTHH:mm:ss.fffZ"));
                    }
                }

                return lstReminderDates;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("lstGenerateReminderDates()", "Error: Unable to Generate ReminderDates " + ex.Message, "");
                return lstReminderDates;
            }
        }


        private static bool IsLastWeekOfJanuary(DateTime date)
        {
            if (date.Month != 1) return false;
            var lastDayOfJanuary = new DateTime(date.Year, 1, 31);
            return (lastDayOfJanuary - date).TotalDays < 7;
        }



        public async Task<int> GetMessageIdByReminderEmailSubmissionV2(ApplicationDetailsViewModel model, User user, Applications entity, string sendTo, string subject, string emailTemplate)
        {

            var messageRecipients = 0;

            try
            {
                var reminderDates = LstGenerateReminderDates();

                if (Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "QA")
                {
                    reminderDates = LstGenerateReminderDatesQA();
                }

                var (_, emailList) = MessageRecipientList(user.EmailAddress);


                if (reminderDates.Count <= 0) return messageRecipients;
                var msg = new NotificationResourceModel
                {
                    MessageBody = GetProgressReportRemindermailBody(entity),
                    Subject = subject,
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    isReminderOnly = true,
                    reminder = reminderDates.ToArray()
                };


                var response = _notificationService.SendAsyncWithResponse(msg);

                if (response == null) return messageRecipients;

                var parsedResponse = JObject.Parse(response);
                messageRecipients = (int)parsedResponse["messageRecipients"];


                var mrd = new MessageRecipientDetails
                {
                    ApplicationId = entity.Id,
                    MessageRecipientId = messageRecipients,
                    CreatedDate = DateTime.Now
                };

                await _context.MessageRecipientDetails.AddAsync(mrd);
                await _context.SaveChangesAsync();



                return messageRecipients;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("GetMessageIdByReminderEmailSubmission()", $"Error: Unable to Get Message Id By Reminder Email Submission {ex.Message}", "");
                return messageRecipients;
            }
        }

        public int GetMessageIdByReminderEmailSubmission(ApplicationDetailsViewModel model, Applications entity, string sendTo, string subject, string emailTemplate)
        {

            var messageRecipients = 0;

            try
            {
                var reminderDates = LstGenerateReminderDates();

                if (Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "QA")
                {
                    reminderDates = LstGenerateReminderDatesQA();
                }

                var (_, emailList) = MessageRecipientList(entity.Applicant.EmailAddress);


                if (reminderDates.Count <= 0) return messageRecipients;
                var msg = new NotificationResourceModel
                {
                    MessageBody = GetProgressReportRemindermailBody(entity),
                    Subject = subject,
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    isReminderOnly = true,
                    reminder = reminderDates.ToArray()
                };


                var response = _notificationService.SendAsyncWithResponse(msg);

                if (response == null) return messageRecipients;

                var parsedResponse = JObject.Parse(response);
                messageRecipients = (int)parsedResponse["messageRecipients"];
                return messageRecipients;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("GetMessageIdByReminderEmailSubmission()", $"Error: Unable to Get Message Id By Reminder Email Submission {ex.Message}", "");
                return messageRecipients;
            }
        }

        public void DeActivateProgressReportSubmissionReminder(int applicationId)
        {
            try
            {
                var entity = _context.MessageRecipientDetails
                              .Where(f => f.ApplicationId == applicationId)
                              .FirstOrDefaultAsync()
                              .GetAwaiter()
                              .GetResult();

                _notificationService.SendAsyncReminder(entity.MessageRecipientId);
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("ActivateProgressReportSubmissionReminderEmail()", "Error: Unable to Activate ProgressReport Submission Reminder Email " + ex.Message, "");

            }
        }
        public NotificationResourceModel DeActivateProgressReportSubmissionReminderV2(int applicationId)
        {
            try
            {
                var entity = _context.MessageRecipientDetails
                              .Where(f => f.ApplicationId == applicationId)
                              .FirstOrDefaultAsync()
                              .GetAwaiter()
                              .GetResult();

                _notificationService.SendAsyncReminder(entity.MessageRecipientId);

                return null;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("De ActivateProgressReportSubmissionReminderEmail()", "Error: Unable to Activate ProgressReport Submission Reminder Email " + ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendNewApplicationHodEmailBody(ApplicationDetailsViewModel model, bool isResubmission = false)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                     .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                if (entity == null)
                {
                    SaveEmailErrorLog("SendNewApplicationHodEmailBody", "Entity is null", model.Id.ToString());
                    return null;
                }

                if (entity.Applicant == null)
                {
                    SaveEmailErrorLog("SendNewApplicationHodEmailBody", "Applicant is null", model.Id.ToString());
                    return null;
                }

                var sendTo = "HOD";
                var hodEmailAddress = "";
                bool hodFound = false;

                if (entity.Applicant.UserId != 0)
                {
                    var applicantDetails = await _userStore.Users
                        .AsNoTracking()
                        .Where(c => c.UserId == entity.Applicant.UserId)
                        .FirstOrDefaultAsync();

                    //applicantDetails.LineManagerStaffNumber = "720048661";

                    if (applicantDetails != null && !string.IsNullOrEmpty(entity.CurrentApproverStaffNumber))
                    {
                        // if (UserExistsInMec(applicantDetails.LineManagerStaffNumber))
                        //return null;

                        // CHECK 1: Try UserStore first
                        var hodDetails = await _userStore.Users.AsNoTracking()
                            .Where(u => u.HRPostNumber.ToLower().Trim() == entity.CurrentApproverStaffNumber.ToLower().Trim())
                            .FirstOrDefaultAsync();

                        if (hodDetails != null)
                        {
                            var title = char.ToUpper(hodDetails.Title[0]) + "" + hodDetails.Title.Substring(1).ToLower();
                            sendTo = hodDetails.Name + " " + hodDetails.Surname;
                            hodEmailAddress = hodDetails.Email;
                            hodFound = true;
                            SaveEmailErrorLog("SendNewApplicationHodEmailBody", $"HOD found in UserStore: {hodEmailAddress}", entity.ReferenceNumber);
                        }


                        // CHECK 2: Try Legacy Users table
                        if (!hodFound)
                        {
                            var legacyHodDetails = await _context.Users
                                .AsNoTracking()
                                  .Where(u => u.HODStaffNUmber.ToLower().Trim() == entity.CurrentApproverStaffNumber.ToLower().Trim())
                                  .FirstOrDefaultAsync();

                            if (legacyHodDetails != null)
                            {
                                var title = char.ToUpper(legacyHodDetails.Title[0]) + "" + legacyHodDetails.Title.Substring(1).ToLower();
                                sendTo = legacyHodDetails.FirstName + " " + legacyHodDetails.Surname;
                                hodEmailAddress = legacyHodDetails.EmailAddress;
                                hodFound = true;
                                SaveEmailErrorLog("SendNewApplicationHodEmailBody", $"HOD found in Legacy table: {hodEmailAddress}", entity.ReferenceNumber);
                            }

                        }

                        // CHECK 3: Try IntegrationCircle API as last resort
                        if (!hodFound)
                        {
                            try
                            {
                                var staffInfo = await _integrationCircleService.GetStaffInformationWithStaffNum(entity.CurrentApproverStaffNumber);

                                if (staffInfo != null && !string.IsNullOrEmpty(staffInfo.EMAIL_ADDRESS))
                                {
                                    hodEmailAddress = staffInfo.EMAIL_ADDRESS;
                                    sendTo = $"{staffInfo.FIRST_NAME} {staffInfo.LAST_NAME}".Trim();
                                    if (string.IsNullOrWhiteSpace(sendTo))
                                        sendTo = "HOD";
                                    hodFound = true;
                                    SaveEmailErrorLog("SendNewApplicationHodEmailBody", $"HOD found via IntegrationCircle API: {hodEmailAddress}", entity.ReferenceNumber);
                                }
                                else
                                {
                                    SaveEmailErrorLog("SendNewApplicationHodEmailBody", $"IntegrationCircle API returned null or no email for staff number: {entity.CurrentApproverStaffNumber}", entity.ReferenceNumber);
                                }
                            }
                            catch (Exception apiEx)
                            {
                                SaveEmailErrorLog("SendNewApplicationHodEmailBody", $"IntegrationCircle API error: {apiEx.Message}", entity.ReferenceNumber);
                            }
                        }
                    }
                    else
                    {
                        SaveEmailErrorLog("SendNewApplicationHodEmailBody", $"Applicant has no LineManagerStaffNumber or applicantDetails is null. UserId: {entity.Applicant.UserId}", entity.ReferenceNumber);
                    }
                }

                var emailList = new List<MessageRecipient>();

                if (!string.IsNullOrEmpty(hodEmailAddress))
                {
                    emailList = new List<MessageRecipient>
            {
                new MessageRecipient() { EmailAddress = hodEmailAddress }
            };
                }
                else
                {
                    SaveEmailErrorLog("SendNewApplicationHodEmailBody", $"No HOD email address found after checking all 3 sources for ApplicationId: {entity.Id}", entity.ReferenceNumber);
                    return null; // Don't send email if no HOD found
                }

                var tempNames = await AddTemporaryApproversToEmailListAsync(emailList, entity.Id, "First Line Manager (Temporary)", "SendNewApplicationHodEmailBody", entity.ReferenceNumber);

                if (tempNames.Any())
                {
                    sendTo = $"{sendTo}, {string.Join(", ", tempNames)}";
                }

                var body = GetNewApplicationHodEmailBody(entity, sendTo);

                // Use the passed parameter instead of checking the entity
                var subject = isResubmission
                    ? $"Application Resubmitted - {entity.ReferenceNumber}"
                    : "New Application Received - First Line Manager";

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = subject,
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                _notificationService.SendAsync(msg);

                SaveEmailErrorLog("SendNewApplicationHodEmailBody",
                    $"Email sent to HOD: {hodEmailAddress}, Subject: {subject}, IsResubmission: {isResubmission}",
                    entity.ReferenceNumber);

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicationHodEmailBody", ex.Message, model.Id.ToString());
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendApplicationRfiEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null) return null;

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                // Check if RFI email was already sent for this application recently (last 5 minutes)
                // Using ApplicationError column to store reference number
                var recentRfiEmail = await _context.ErrorLogs
                    .Where(e => e.Functionality == "SendApplicationRFIEmail"
                                && e.ApplicationError != null
                                && e.ApplicationError.Contains(entity.ReferenceNumber)
                                && e.DateCreated > DateTime.Now.AddMinutes(-5))
                    .FirstOrDefaultAsync();

                if (recentRfiEmail != null)
                {
                    SaveEmailErrorLog("SendApplicationRFIEmail", $"Duplicate RFI email prevented for ref: {entity.ReferenceNumber}", "");
                    return null; // Prevent duplicate
                }

                var declineReason = await _context.Comments
                    .Where(c => c.ApplicationsId == entity.Id)
                    .OrderByDescending(c => c.Id)
                    .FirstOrDefaultAsync();

                var reason = !string.IsNullOrEmpty(declineReason?.Comment)
                    ? declineReason.Comment
                    : "Please login to view why your application was returned for information";

                var emailList = new List<MessageRecipient>
        {
            new MessageRecipient() { EmailAddress = entity.Applicant.EmailAddress }
        };

                var body = GetEmailBody(entity, entity.Applicant.FirstName + " " + entity.Applicant.Surname, reason, "ApplicationRFI");

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Request for Information",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                if (UserExistsInMec(entity.Applicant.StaffNumber))
                    return null;

                _notificationService.SendAsync(msg);

                SaveEmailErrorLog("SendApplicationRFIEmail", $"RFI email sent to {entity.Applicant.EmailAddress} for ref: {entity.ReferenceNumber}", "");

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendApplicationRFIEmail", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendNewApplicantEmail(ApplicationDetailsViewModel model, bool isResubmission = false)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null)
                {
                    SaveEmailErrorLog("SendNewApplicantEmail", "Entity is null", model.Id.ToString());
                    return null;
                }

                string applicantEmail = null;

                entity = await GetUpdateApplicantDetails(entity);

                if (entity.Applicant != null)
                {
                    applicantEmail = entity.Applicant.EmailAddress;
                }

                //if (UserExistsInMec(entity.Applicant.StaffNumber))
                //return null;

                if (string.IsNullOrEmpty(applicantEmail) && entity.UserId.HasValue && entity.UserId.Value > 0)
                {
                    var legacyUser = await _context.Users
                        .AsNoTracking()
                        .FirstOrDefaultAsync(u => u.UserId == entity.UserId.Value);

                    if (legacyUser != null && !string.IsNullOrEmpty(legacyUser.EmailAddress))
                    {
                        applicantEmail = legacyUser.EmailAddress;
                        SaveEmailErrorLog("SendNewApplicantEmail", $"Found email from Legacy User: {applicantEmail}", model.ReferenceNumber);
                    }
                }

                if (string.IsNullOrEmpty(applicantEmail) && entity.ApplicantUserStoreUserId.HasValue)
                {
                    var userStoreUser = await _userStore.Users
                        .AsNoTracking()
                        .FirstOrDefaultAsync(u => u.UserId == entity.ApplicantUserStoreUserId.Value);

                    if (userStoreUser != null && !string.IsNullOrEmpty(userStoreUser.Email))
                    {
                        applicantEmail = userStoreUser.Email;
                        SaveEmailErrorLog("SendNewApplicantEmail", $"Found email from UserStore: {applicantEmail}", model.ReferenceNumber);
                    }
                }

                if (string.IsNullOrEmpty(applicantEmail))
                {
                    SaveEmailErrorLog("SendNewApplicantEmail", $"No email found from any source for application {entity.Id}", model.Id.ToString());
                    return null;
                }

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        if (!string.IsNullOrEmpty(testEmails))
                        {
                            testEmails.Split(";").ToList().ForEach(email =>
                            {
                                emailList.Add(new MessageRecipient() { EmailAddress = email });
                            });
                        }

                        ucdgInbox = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(applicantEmail))
                            {
                                emailList = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = applicantEmail }
                        };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                        };
                            }
                            break;
                        }
                }

                var body = GetNewApplicantEmailBody(entity);

                // Use the passed parameter for subject
                var subject = isResubmission
                    ? $"Application Resubmitted - {entity.ReferenceNumber}"
                    : "New Application Submitted";

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = subject,
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                if (!UserExistsInMec(entity.Applicant.StaffNumber))
                {
                    _notificationService.SendAsync(msg);
                }

                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = subject,
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                SaveEmailErrorLog("SendNewApplicantEmail", $"SUCCESS - Email sent to {applicantEmail}, IsResubmission: {isResubmission}", model.ReferenceNumber);

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantEmail", ex.Message, model.Id.ToString());
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendNewApplicantDvcEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();
                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);
                if (entity == null) return null;
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }


                var emailList = new List<MessageRecipient>();

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                testEmails?.Split(";").ToList().ForEach(email =>
                {
                    emailList.Add(new MessageRecipient() { EmailAddress = email });
                });

                var body = GetNewApplicantDvcEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "New Application Second Line Manager Submitted",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                _notificationService.SendAsync(msg);
                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantDVCEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendNewApplicantDvcApprovedEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);
                if (entity == null) return null;
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var emailList = new List<MessageRecipient>();

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                testEmails?.Split(";").ToList().ForEach(email =>
                {
                    emailList.Add(new MessageRecipient() { EmailAddress = email });
                });

                var body = GetNewApplicantDvcApprovedEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "New Application Second Line Manager Approved Submitted",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                _notificationService.SendAsync(msg);
                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantDVCApprovedEmail", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendNewApplicationHodApprovedEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null) return null;

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                // ============================================================
                // 1. Send to APPLICANT (approved notification)
                // ============================================================
                var applicantEmailList = new List<MessageRecipient>();

                if (environ == "Test")
                {
                    testEmails?.Split(";").ToList().ForEach(email =>
                    {
                        applicantEmailList.Add(new MessageRecipient() { EmailAddress = email });
                    });
                }
                else if (environ == EnvironmentConstants.Production)
                {
                    if (!string.IsNullOrEmpty(entity.Applicant.EmailAddress))
                    {
                        applicantEmailList = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = entity.Applicant.EmailAddress }
                };
                    }
                }

                var bodyApplicant = GetEmailBody(entity, entity.Applicant.FirstName + " " + entity.Applicant.Surname, "", "ApplicationApprovedApplicant");
                var msgApplicant = new NotificationResourceModel()
                {
                    MessageBody = bodyApplicant,
                    Subject = "Application Approved - First Line Manager",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = applicantEmailList,
                    reminder = reminderValue
                };

                if (!UserExistsInMec(entity.Applicant.StaffNumber))
                {
                    _notificationService.SendAsync(msgApplicant);
                }

                // ============================================================
                // 2. Send to NEXT APPROVER: Vice Dean only (if NOT in MEC)
                // ============================================================
                string viceDeanEmailAddress = "";
                bool viceDeanFound = false;
                string viceDeanStaffNumber = null;
                string viceDeanFullName = "Executive / Vice Dean";  // Default fallback

                if (entity.ApplicantUserStoreUserId.HasValue)
                {
                    var applicantDetails = await _userStore.Users.AsNoTracking()
                        .FirstOrDefaultAsync(u => u.UserId == entity.ApplicantUserStoreUserId.Value);

                    if (applicantDetails != null)
                    {
                        viceDeanStaffNumber = entity.CurrentApproverStaffNumber;

                        if (!string.IsNullOrEmpty(viceDeanStaffNumber))
                        {
                            // CHECK 1: Try UserStore
                            var viceDeanDetails = await _userStore.Users.AsNoTracking()
                                .FirstOrDefaultAsync(u => u.HRPostNumber == viceDeanStaffNumber && u.IsActive);

                            if (viceDeanDetails != null)
                            {
                                viceDeanEmailAddress = viceDeanDetails.Email;
                                viceDeanFullName = $"{viceDeanDetails.Name} {viceDeanDetails.Surname}".Trim();
                                viceDeanFound = true;
                                SaveEmailErrorLog("SendNewApplicationHodApprovedEmail", $"Vice Dean found in UserStore: {viceDeanEmailAddress}, Name: {viceDeanFullName}", entity.ReferenceNumber);
                            }

                            // CHECK 2: Try Legacy Users table
                            if (!viceDeanFound)
                            {
                                var legacyViceDean = await _context.Users.AsNoTracking()
                                    .FirstOrDefaultAsync(u => u.StaffNumber == viceDeanStaffNumber && u.IsActive);

                                if (legacyViceDean != null)
                                {
                                    viceDeanEmailAddress = legacyViceDean.EmailAddress;
                                    viceDeanFullName = $"{legacyViceDean.FirstName} {legacyViceDean.Surname}".Trim();
                                    viceDeanFound = true;
                                    SaveEmailErrorLog("SendNewApplicationHodApprovedEmail", $"Vice Dean found in Legacy table: {viceDeanEmailAddress}, Name: {viceDeanFullName}", entity.ReferenceNumber);
                                }
                            }

                            // CHECK 3: Try IntegrationCircle API
                            if (!viceDeanFound)
                            {
                                try
                                {
                                    var staffInfo = await _integrationCircleService.GetStaffInformationWithStaffNum(viceDeanStaffNumber);
                                    if (staffInfo != null && !string.IsNullOrEmpty(staffInfo.EMAIL_ADDRESS))
                                    {
                                        viceDeanEmailAddress = staffInfo.EMAIL_ADDRESS;
                                        viceDeanFullName = $"{staffInfo.FIRST_NAME} {staffInfo.LAST_NAME}".Trim();
                                        viceDeanFound = true;
                                        SaveEmailErrorLog("SendNewApplicationHodApprovedEmail", $"Vice Dean found via API: {viceDeanEmailAddress}, Name: {viceDeanFullName}", entity.ReferenceNumber);
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                }

                // ONLY send to Vice Dean if found AND NOT in MEC
                if (viceDeanFound && !string.IsNullOrEmpty(viceDeanEmailAddress))
                {
                    // Check if Vice Dean is in MEC - if yes, skip sending email to them
                    if (UserExistsInMec(viceDeanStaffNumber))
                    {
                        SaveEmailErrorLog("SendNewApplicationHodApprovedEmail",
                            $"SKIPPING Vice Dean email - User is MEC member: {viceDeanStaffNumber}, Name: {viceDeanFullName}",
                            entity.ReferenceNumber);
                    }
                    else
                    {
                        var viceDeanEmailList = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = viceDeanEmailAddress }
                };

                        var tempNames = await AddTemporaryApproversToEmailListAsync(viceDeanEmailList, entity.Id, "Second Line Manager (Temporary)", "SendNewApplicationHodApprovedEmail", entity.ReferenceNumber);

                        // Use the actual Vice Dean name instead of hardcoded role
                        var sendTo = viceDeanFullName;
                        if (tempNames.Any())
                        {
                            sendTo = $"{sendTo}, {string.Join(", ", tempNames)}";
                        }

                        var bodyViceDean = GetNewApplicationViceDeanReceivedEmailBody(entity, sendTo);
                        var msgViceDean = new NotificationResourceModel()
                        {
                            MessageBody = bodyViceDean,
                            Subject = "New Application Received - Second Line Manager",
                            Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                            ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                            MessageRecipient = viceDeanEmailList,
                            reminder = reminderValue
                        };

                        _notificationService.SendAsync(msgViceDean);
                        SaveEmailErrorLog("SendNewApplicationHodApprovedEmail", $"Vice Dean notification sent to: {viceDeanEmailAddress} with name: {sendTo}", entity.ReferenceNumber);
                    }
                }
                else
                {
                    SaveEmailErrorLog("SendNewApplicationHodApprovedEmail", $"No Vice Dean email found for staff number: {viceDeanStaffNumber ?? "unknown"}", entity.ReferenceNumber);
                }

                return msgApplicant;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicationHodApprovedEmail", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendApplicationViceDeanApprovedEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null) return null;

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                // ============================================================
                // 1. Send to APPLICANT (approved notification)
                // ============================================================
                var applicantEmailList = new List<MessageRecipient>();

                if (environ == "Test")
                {
                    testEmails?.Split(";").ToList().ForEach(email =>
                    {
                        applicantEmailList.Add(new MessageRecipient() { EmailAddress = email });
                    });
                }
                else if (environ == EnvironmentConstants.Production)
                {
                    if (!string.IsNullOrEmpty(entity.Applicant.EmailAddress))
                    {
                        applicantEmailList = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = entity.Applicant.EmailAddress }
                };
                    }
                }

                var templatePath = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationViceDeanApproved.html");
                if (!File.Exists(templatePath))
                {
                    SaveEmailErrorLog("SendApplicationViceDeanApprovedEmail", $"Template not found", model.ReferenceNumber);
                    return null;
                }

                string body;
                using (StreamReader reader = new StreamReader(templatePath))
                {
                    body = reader.ReadToEnd();
                }

                var applicantFullName = $"{entity.Applicant.FirstName} {entity.Applicant.Surname}".Trim();
                body = body.Replace("{username}", approverName);
                body = body.Replace("{ApplicantFullName}", applicantFullName);
                body = body.Replace("{FundingCallName}", entity.FundingCalls?.FundingCallName ?? "");
                body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber ?? "");
                body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss"));

                var applicationUrl = environ == EnvironmentConstants.Test
                    ? _config.GetSection("AppSettings:ApplicationURLQA").Value
                    : _config.GetSection("AppSettings:ApplicationURL").Value;
                body = body.Replace("{ApplicationURL}", applicationUrl);

                var msgApplicant = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Application Approved - Second Line Manager",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = applicantEmailList,
                    reminder = reminderValue
                };

                if (!UserExistsInMec(entity.Applicant.StaffNumber))
                {
                    _notificationService.SendAsync(msgApplicant);
                }

                // ============================================================
                // 2. Send to NEXT APPROVER: Fund Admin (using CurrentApproverStaffNumber)
                // ============================================================
                string fundAdminStaffNumber = entity.CurrentApproverStaffNumber;
                string fundAdminEmailAddress = "";
                bool fundAdminFound = false;
                string fundAdminFullName = "Fund Administrator";  // Default fallback

                if (!string.IsNullOrEmpty(fundAdminStaffNumber))
                {
                    // CHECK 1: Try UserStore by staff number
                    var fundAdminDetails = await _userStore.Users.AsNoTracking()
                        .FirstOrDefaultAsync(u => u.HRPostNumber != null && u.HRPostNumber.Trim() == fundAdminStaffNumber.Trim() && u.IsActive);

                    if (fundAdminDetails != null)
                    {
                        fundAdminEmailAddress = fundAdminDetails.Email;
                        fundAdminFullName = $"{fundAdminDetails.Name} {fundAdminDetails.Surname}".Trim();
                        fundAdminFound = true;
                        SaveEmailErrorLog("SendApplicationViceDeanApprovedEmail", $"Fund Admin found in UserStore: {fundAdminEmailAddress}, Name: {fundAdminFullName}", entity.ReferenceNumber);
                    }

                    // CHECK 2: Try Legacy Users table
                    if (!fundAdminFound)
                    {
                        var legacyFundAdmin = await _context.Users.AsNoTracking()
                            .FirstOrDefaultAsync(u => u.StaffNumber != null && u.StaffNumber.Trim() == fundAdminStaffNumber.Trim() && u.IsActive);

                        if (legacyFundAdmin != null)
                        {
                            fundAdminEmailAddress = legacyFundAdmin.EmailAddress;
                            fundAdminFullName = $"{legacyFundAdmin.FirstName} {legacyFundAdmin.Surname}".Trim();
                            fundAdminFound = true;
                            SaveEmailErrorLog("SendApplicationViceDeanApprovedEmail", $"Fund Admin found in Legacy table: {fundAdminEmailAddress}, Name: {fundAdminFullName}", entity.ReferenceNumber);
                        }
                    }

                    // CHECK 3: Try IntegrationCircle API
                    if (!fundAdminFound)
                    {
                        try
                        {
                            var staffInfo = await _integrationCircleService.GetStaffInformationWithStaffNum(fundAdminStaffNumber);
                            if (staffInfo != null && !string.IsNullOrEmpty(staffInfo.EMAIL_ADDRESS))
                            {
                                fundAdminEmailAddress = staffInfo.EMAIL_ADDRESS;
                                fundAdminFullName = $"{staffInfo.FIRST_NAME} {staffInfo.LAST_NAME}".Trim();
                                fundAdminFound = true;
                                SaveEmailErrorLog("SendApplicationViceDeanApprovedEmail", $"Fund Admin found via API: {fundAdminEmailAddress}, Name: {fundAdminFullName}", entity.ReferenceNumber);
                            }
                        }
                        catch (Exception apiEx)
                        {
                            SaveEmailErrorLog("SendApplicationViceDeanApprovedEmail", $"IntegrationCircle API error: {apiEx.Message}", entity.ReferenceNumber);
                        }
                    }
                }

                // Fallback: If still not found by staff number, try to find by Role
                if (!fundAdminFound)
                {
                    var roleName = AssignableUserRoles.FundAdministrator.GetDescription();
                    var fundAdminRole = _userStore.Roles
                        .AsEnumerable()
                        .FirstOrDefault(r => r.Name != null && string.Equals(r.Name.Trim(), roleName, StringComparison.OrdinalIgnoreCase));

                    if (fundAdminRole != null && fundAdminRole.RoleId != 0)
                    {
                        var userRole = _userStore.UserRoles
                            .FirstOrDefault(u => u.RoleId == fundAdminRole.RoleId && u.IsActive);

                        if (userRole != null)
                        {
                            var fundAdminDetails = await _userStore.Users.AsNoTracking()
                                .FirstOrDefaultAsync(u => u.UserId == userRole.UserId && u.IsActive);

                            if (fundAdminDetails != null)
                            {
                                fundAdminEmailAddress = fundAdminDetails.Email;
                                fundAdminFullName = $"{fundAdminDetails.Name} {fundAdminDetails.Surname}".Trim();
                                fundAdminFound = true;
                                SaveEmailErrorLog("SendApplicationViceDeanApprovedEmail", $"Fund Admin found by role fallback: {fundAdminEmailAddress}, Name: {fundAdminFullName}", entity.ReferenceNumber);
                            }
                        }
                    }
                }

                if (fundAdminFound && !string.IsNullOrEmpty(fundAdminEmailAddress))
                {
                    var fundAdminEmailList = new List<MessageRecipient>
            {
                new MessageRecipient() { EmailAddress = fundAdminEmailAddress }
            };

                    var tempNames = await AddTemporaryApproversToEmailListAsync(fundAdminEmailList, entity.Id, "Fund Administrator (Temporary)", "SendApplicationViceDeanApprovedEmail", entity.ReferenceNumber);

                    // Use the actual Fund Admin name instead of hardcoded role
                    var sendTo = fundAdminFullName;
                    if (tempNames.Any())
                    {
                        sendTo = $"{sendTo}, {string.Join(", ", tempNames)}";
                    }

                    var bodyFundAdmin = GetSendNewApplicationFundingAdminReceivedEmailBody(entity, sendTo);
                    var msgFundAdmin = new NotificationResourceModel()
                    {
                        MessageBody = bodyFundAdmin,
                        Subject = "New Application Received - Funding Admin",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = fundAdminEmailList,
                        reminder = reminderValue
                    };

                    _notificationService.SendAsync(msgFundAdmin);
                    SaveEmailErrorLog("SendApplicationViceDeanApprovedEmail", $"Fund Admin notification sent to: {fundAdminEmailAddress} with name: {sendTo}", entity.ReferenceNumber);
                }
                else
                {
                    SaveEmailErrorLog("SendApplicationViceDeanApprovedEmail", $"No Fund Admin email found for staff number: {fundAdminStaffNumber ?? "unknown"}", entity.ReferenceNumber);
                }

                return msgApplicant;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendApplicationViceDeanApprovedEmail", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendApplicationFundAdminApprovedEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null) return null;

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                // ============================================================
                // 1. Send to APPLICANT (approved notification)
                // ============================================================
                var applicantEmailList = new List<MessageRecipient>();

                if (environ == "Test")
                {
                    testEmails?.Split(";").ToList().ForEach(email =>
                    {
                        applicantEmailList.Add(new MessageRecipient() { EmailAddress = email });
                    });
                }
                else if (environ == EnvironmentConstants.Production)
                {
                    if (!string.IsNullOrEmpty(entity.Applicant.EmailAddress))
                    {
                        applicantEmailList = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = entity.Applicant.EmailAddress }
                };
                    }
                }

                var bodyApplicant = GetEmailBody(entity, entity.Applicant.FirstName + " " + entity.Applicant.Surname, "", "ApplicationFundAdminApproveApplicant");
                var msgApplicant = new NotificationResourceModel()
                {
                    MessageBody = bodyApplicant,
                    Subject = "Application Approved - Fund Admin",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = applicantEmailList,
                    reminder = reminderValue
                };

                if (!UserExistsInMec(entity.Applicant.StaffNumber))
                {
                    _notificationService.SendAsync(msgApplicant);
                }

                // ============================================================
                // 2. Send to NEXT APPROVER: SIA Director only (using CurrentApproverStaffNumber)
                // ============================================================
                string siaDirectorStaffNumber = entity.CurrentApproverStaffNumber;
                string siaDirectorEmailAddress = await GetEmailByStaffNumber(siaDirectorStaffNumber);
                bool siaDirectorFound = !string.IsNullOrEmpty(siaDirectorEmailAddress);

                if (siaDirectorFound)
                {

                    string directorName = "SIA Director";

                    //  get the actual name from UserStore or Legacy tables
                    var userStoreDirector = await _userStore.Users.AsNoTracking()
                        .FirstOrDefaultAsync(u => u.HRPostNumber == siaDirectorStaffNumber && u.IsActive);

                    if (userStoreDirector != null)
                    {
                        directorName = $"{userStoreDirector.Name} {userStoreDirector.Surname}".Trim();
                    }
                    else
                    {
                        var legacyDirector = await _context.Users.AsNoTracking()
                            .FirstOrDefaultAsync(u => u.StaffNumber == siaDirectorStaffNumber && u.IsActive);

                        if (legacyDirector != null)
                        {
                            directorName = $"{legacyDirector.FirstName} {legacyDirector.Surname}".Trim();
                        }
                        else if (!string.IsNullOrEmpty(siaDirectorStaffNumber))
                        {
                            try
                            {
                                var staffInfo = await _integrationCircleService.GetStaffInformationWithStaffNum(siaDirectorStaffNumber);
                                if (staffInfo != null)
                                {
                                    directorName = $"{staffInfo.FIRST_NAME} {staffInfo.LAST_NAME}".Trim();
                                }
                            }
                            catch { }
                        }
                    }

                    var siaEmailList = new List<MessageRecipient>
    {
        new MessageRecipient() { EmailAddress = siaDirectorEmailAddress }
    };

                    var tempNames = await AddTemporaryApproversToEmailListAsync(siaEmailList, entity.Id, "SIA Director (Temporary)", "SendApplicationFundAdminApprovedEmail", entity.ReferenceNumber);

                    var sendTo = directorName;
                    if (tempNames.Any())
                    {
                        sendTo = $"{sendTo}, {string.Join(", ", tempNames)}";
                    }

                    var bodySia = GetSendNewApplicationDirectorReceivedEmailBody(entity, sendTo);
                    var msgSia = new NotificationResourceModel()
                    {
                        MessageBody = bodySia,
                        Subject = "New Application Received - SIA Director",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = siaEmailList,
                        reminder = reminderValue
                    };

                    var recipientSignature = string.Join(";", siaEmailList
                    .Where(r => !string.IsNullOrWhiteSpace(r.EmailAddress))
                    .Select(r => r.EmailAddress.Trim().ToLower())
                    .OrderBy(e => e));

                    var duplicateWindowStart = DateTime.Now.AddMinutes(-2);
                    var duplicateSignature = $"SendApplicationFundAdminApprovedEmail|{entity.ReferenceNumber}|New Application Received - SIA Director|{recipientSignature}";
                    var duplicateSendExists = _context.ErrorLogs.Any(e =>
                        e.Functionality == "SendApplicationFundAdminApprovedEmail" &&
                        e.ApplicationError == duplicateSignature &&
                        e.DateCreated >= duplicateWindowStart);

                    if (duplicateSendExists)
                    {
                        SaveEmailErrorLog("SendApplicationFundAdminApprovedEmail", $"Duplicate send prevented: {duplicateSignature}", entity.ReferenceNumber);
                    }
                    else
                    {
                        SaveEmailErrorLog("SendApplicationFundAdminApprovedEmail", duplicateSignature, entity.ReferenceNumber);
                        _notificationService.SendAsync(msgSia);
                        SaveEmailErrorLog("SendApplicationFundAdminApprovedEmail", $"SIA Director notification sent to: {siaDirectorEmailAddress}", entity.ReferenceNumber);
                    }
                }

                return msgApplicant;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendApplicationFundAdminApprovedEmail", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendNewApplicantDirectorApproveEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null)
                {
                    SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", "Entity is null", model.ReferenceNumber);
                    return null;
                }

                if (string.IsNullOrEmpty(entity.Applicant.EmailAddress))
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                if (entity.Applicant == null || string.IsNullOrEmpty(entity.Applicant.EmailAddress))
                {
                    SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"Applicant email is null after update", model.ReferenceNumber);
                    return null;
                }

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                // DEBUG: Log environment and applicant info
                SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail",
                    $"DEBUG - Environment: {environ}, Applicant Email: {entity.Applicant.EmailAddress}, StaffNumber: {entity.Applicant.StaffNumber}",
                    model.ReferenceNumber);

                // ============================================================
                // 1. Send to APPLICANT (final approval notification)
                // ============================================================
                var applicantEmailList = new List<MessageRecipient>();

                if (environ == "Test")
                {
                    SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", "DEBUG - Using Test environment emails", model.ReferenceNumber);
                    testEmails?.Split(";").ToList().ForEach(email =>
                    {
                        applicantEmailList.Add(new MessageRecipient() { EmailAddress = email });
                    });
                }
                else if (environ == EnvironmentConstants.Production)
                {
                    SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", "DEBUG - Production environment", model.ReferenceNumber);

                    bool isInMec = UserExistsInMec(entity.Applicant.StaffNumber);
                    SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"DEBUG - IsInMEC: {isInMec}", model.ReferenceNumber);

                    if (!isInMec)
                    {
                        applicantEmailList = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = entity.Applicant.EmailAddress }
                };
                        SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"DEBUG - Added applicant email to list: {entity.Applicant.EmailAddress}", model.ReferenceNumber);
                    }
                    else
                    {
                        SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"DEBUG - SKIPPING because user is in MEC", model.ReferenceNumber);
                    }
                }

                // Check if email list is empty
                if (applicantEmailList.Count == 0)
                {
                    SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", "ERROR - applicantEmailList is EMPTY! No email will be sent.", model.ReferenceNumber);
                    // Don't return null here - continue to see if template exists
                }

                var templatePath = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationDirectorApproveApplicant.html");
                if (!File.Exists(templatePath))
                {
                    SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"ERROR - Template not found at: {templatePath}", model.ReferenceNumber);
                    return null;
                }
                else
                {
                    SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"DEBUG - Template found at: {templatePath}", model.ReferenceNumber);
                }

                string body;
                using (StreamReader reader = new StreamReader(templatePath))
                {
                    body = reader.ReadToEnd();
                }

                var applicantFullName = $"{entity.Applicant.FirstName} {entity.Applicant.Surname}".Trim();
                body = body.Replace("{ApplicantFullName}", applicantFullName);
                body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber ?? "");
                body = body.Replace("{FundingCallName}", entity.FundingCalls?.FundingCallName ?? "");
                body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));

                var applicationUrl = environ == EnvironmentConstants.Test
                    ? _config.GetSection("AppSettings:ApplicationURLQA").Value
                    : _config.GetSection("AppSettings:ApplicationURL").Value;
                body = body.Replace("{ApplicationURL}", applicationUrl);

                var msgApplicant = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = $"Application Approved - {entity.ReferenceNumber}",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = applicantEmailList,
                    reminder = reminderValue
                };

                // Send email regardless of MEC status for final approval
                // (Remove the MEC check since it's already done above)
                if (applicantEmailList.Count > 0)
                {
                    try
                    {
                        _notificationService.SendAsync(msgApplicant);
                        SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"SUCCESS - Email sent to {entity.Applicant.EmailAddress}", model.ReferenceNumber);
                    }
                    catch (Exception sendEx)
                    {
                        SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"ERROR sending email: {sendEx.Message}", model.ReferenceNumber);
                    }
                }
                else
                {
                    SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"ERROR - No recipients in email list", model.ReferenceNumber);
                }

                // ============================================================
                // 2. Send AWARD LETTER (no next approver)
                // ============================================================
                // await SendAwardLetterReadyEmail(model);

                SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"SUCCESS - Final approval email sent to {entity.Applicant.EmailAddress}", model.ReferenceNumber);

                return msgApplicant;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantDirectorApproveEmail", $"EXCEPTION: {ex.Message}, StackTrace: {ex.StackTrace}", model.ReferenceNumber);
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendNewApplicantDvcDeclinedEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();
                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity != null)
                {
                    if (entity.ApplicantUserStoreUserId != null)
                    {
                        entity = await GetUpdateApplicantDetails(entity);
                    }

                    var emailList = new List<MessageRecipient>();

                    var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                    testEmails?.Split(";").ToList().ForEach(email =>
                    {
                        emailList.Add(new MessageRecipient() { EmailAddress = email });
                    });

                    var body = GetNewApplicantDvcDeclinedEmailBody(entity);

                    var msg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "New Application Second Line Manager Declined Submitted",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = emailList,
                        reminder = reminderValue
                    };

                    _notificationService.SendAsync(msg);
                    return msg;
                }

                return null;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantDVCDeclinedEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendNewApplicantDvcrfiEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);
                if (entity == null) return null;
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }


                var emailList = new List<MessageRecipient>();

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                testEmails?.Split(";").ToList().ForEach(email =>
                {
                    emailList.Add(new MessageRecipient() { EmailAddress = email });
                });

                var body = GetNewApplicantDvcrfiEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Application Second Line Manager RFI Submitted",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                _notificationService.SendAsync(msg);
                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantDVCRFIEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendNewApplicantDeanEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();
                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);
                if (entity == null) return null;
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }


                var emailList = new List<MessageRecipient>();

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                testEmails?.Split(";").ToList().ForEach(email =>
                {
                    emailList.Add(new MessageRecipient() { EmailAddress = email });
                });

                var body = GetNewApplicantDeanEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "New Application Second Line Manager Submitted",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                _notificationService.SendAsync(msg);
                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantDeanEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendNewApplicantDeanApprovedEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);
                if (entity == null) return null;
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }


                var emailList = new List<MessageRecipient>();

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                testEmails?.Split(";").ToList().ForEach(email =>
                {
                    emailList.Add(new MessageRecipient() { EmailAddress = email });
                });

                var body = GetNewApplicantDeanApprovedEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "New Application Second Line Manager Approved Submitted",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);
                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantDeanApprovedEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendNewApplicantDeanDeclinedEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);
                if (entity == null) return null;
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }



                if (entity.Applicant == null)
                {
                    SaveEmailErrorLog("SendNewApplicantDeanDeclinedEmail", "Applicant is null", model.Id.ToString());
                    return null;
                }

                var emailList = new List<MessageRecipient>();

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                testEmails?.Split(";").ToList().ForEach(email =>
                {
                    emailList.Add(new MessageRecipient() { EmailAddress = email });
                });

                var body = GetNewApplicantDeanDeclinedEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "New Application Second Line Manager Declined Submitted",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                _notificationService.SendAsync(msg);
                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantDeanDeclinedEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendNewApplicantDeanRfiEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);
                if (entity == null) return null;
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var emailList = new List<MessageRecipient>();

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                if (testEmails != null)
                    testEmails.Split(";").ToList().ForEach(email =>
                    {
                        emailList.Add(new MessageRecipient() { EmailAddress = email });
                    });

                var body = GetNewApplicantDeanRfiEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Application Second Line Manager RFI Submitted",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                _notificationService.SendAsync(msg);
                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicantDeanRFIEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendApplicationHodDeclinedEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);
                var declineReason = await _context.Comments.Where(c => c.ApplicationsId == entity.Id).OrderByDescending(c => c.Id).FirstOrDefaultAsync();

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }
                var reason = "";
                var applicantAddress = entity.Applicant.EmailAddress;
                reason = !string.IsNullOrEmpty(declineReason.Comment) ? declineReason.Comment : "Please login to view why your application was declined";


                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });


                        ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                        };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(applicantAddress))
                            {
                                emailList = new List<MessageRecipient>
                            {

                                new MessageRecipient() { EmailAddress = applicantAddress }
                            };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                            };
                            }

                            break;
                        }
                }

                var body = GetApplicationHodDeclinedEmailBody(entity, approverName, reason);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Application Declined - First Line Manager",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                if (!UserExistsInMec(entity.Applicant.StaffNumber))
                {
                    _notificationService.SendAsync(msg);
                }



                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Application Declined - First Line Manager",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;


            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendApplicationHODDeclinedEmail", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendNewApplicationViceDeanReceivedEmail(ApplicationDetailsViewModel model, bool isResubmission = false)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                // FIRST: Get entity with proper null check
                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null)
                {
                    SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                        $"Entity not found for ApplicationId: {model.Id}",
                        model.ReferenceNumber ?? model.Id.ToString());
                    return null;
                }
                //DUPLICATE CHECK FOR VICE DEAN EMAIL
                var recentViceDeanEmail = await _context.ErrorLogs
                    .Where(e => e.Functionality == "SendNewApplicationViceDeanReceivedEmail"
                                && e.ApplicationError != null
                                && e.ApplicationError.Contains(entity.ReferenceNumber)
                                && e.DateCreated > DateTime.Now.AddMinutes(-5))
                    .FirstOrDefaultAsync();

                if (recentViceDeanEmail != null)
                {
                    SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                        $"Duplicate Vice Dean email prevented for ref: {entity.ReferenceNumber}",
                        "");
                    return null;
                }
                // Update applicant details if needed
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                if (entity.Applicant == null)
                {
                    SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                        $"Applicant is null after update for ApplicationId: {entity.Id}",
                        entity.ReferenceNumber);
                    return null;
                }

                var sendTo = "Executive / Vice Dean";
                var vdEmailAddress = "";
                bool viceDeanFound = false;

                // Try to get Vice Dean email using ApplicantUserStoreUserId
                if (entity.ApplicantUserStoreUserId.HasValue && entity.ApplicantUserStoreUserId.Value != 0)
                {
                    var applicantDetails = await _userStore.Users.AsNoTracking()
                        .Where(c => c.UserId == entity.ApplicantUserStoreUserId.Value)
                        .FirstOrDefaultAsync();

                    if (applicantDetails != null)
                    {
                        if (!string.IsNullOrEmpty(entity.CurrentApproverStaffNumber))
                        {
                            // CHECK 1: Try UserStore first (case-insensitive comparison)
                            var viceDeanDetails = await _userStore.Users.AsNoTracking()
                                .Where(u => u.HRPostNumber != null &&
                                            u.HRPostNumber.Trim().ToLower() == entity.CurrentApproverStaffNumber.Trim().ToLower() &&
                                            u.IsActive)
                                .FirstOrDefaultAsync();

                            if (viceDeanDetails != null)
                            {
                                var title = !string.IsNullOrEmpty(viceDeanDetails.Title)
                                    ? char.ToUpper(viceDeanDetails.Title[0]) + viceDeanDetails.Title.Substring(1).ToLower()
                                    : "";
                                sendTo = viceDeanDetails.Name + " " + viceDeanDetails.Surname;
                                vdEmailAddress = viceDeanDetails.Email;
                                viceDeanFound = true;

                                SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                                    $"Vice Dean found in UserStore: {vdEmailAddress} for staff number: {entity.CurrentApproverStaffNumber}",
                                    entity.ReferenceNumber);
                            }

                            // CHECK 2: Try Legacy Users table as fallback
                            if (!viceDeanFound)
                            {
                                var legacyViceDeanDetails = await _context.Users.AsNoTracking()
                                    .Where(u => u.StaffNumber != null &&
                                                u.StaffNumber.Trim().ToLower() == entity.CurrentApproverStaffNumber.Trim().ToLower() &&
                                                u.IsActive)
                                    .FirstOrDefaultAsync();

                                if (legacyViceDeanDetails != null)
                                {


                                    if (!UserExistsInMec(legacyViceDeanDetails.StaffNumber))
                                    {
                                        var title = !string.IsNullOrEmpty(legacyViceDeanDetails.Title)
                                            ? char.ToUpper(legacyViceDeanDetails.Title[0]) + legacyViceDeanDetails.Title.Substring(1).ToLower()
                                            : "";
                                        sendTo = legacyViceDeanDetails.FirstName + " " + legacyViceDeanDetails.Surname;
                                        vdEmailAddress = legacyViceDeanDetails.EmailAddress;
                                        viceDeanFound = true;

                                        SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                                            $"Vice Dean found in Legacy table: {vdEmailAddress} for staff number: {entity.CurrentApproverStaffNumber}",
                                            entity.ReferenceNumber);
                                    }
                                }
                            }

                            // CHECK 3: Try IntegrationCircle API as last resort
                            if (!viceDeanFound)
                            {
                                try
                                {
                                    var staffInfo = await _integrationCircleService.GetStaffInformationWithStaffNum(entity.CurrentApproverStaffNumber);

                                    if (staffInfo != null && !string.IsNullOrEmpty(staffInfo.EMAIL_ADDRESS))
                                    {
                                        if (!UserExistsInMec(staffInfo.EMPLOYEE_NUMBER))
                                        {
                                            vdEmailAddress = staffInfo.EMAIL_ADDRESS;
                                            sendTo = $"{staffInfo.FIRST_NAME} {staffInfo.LAST_NAME}".Trim();
                                            if (string.IsNullOrWhiteSpace(sendTo))
                                                sendTo = "Executive / Vice Dean";
                                            viceDeanFound = true;
                                            SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail", $"Vice Dean found via IntegrationCircle API: {vdEmailAddress}", entity.ReferenceNumber);
                                        }
                                    }
                                    else
                                    {
                                        SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail", $"IntegrationCircle API returned null or no email for staff number: {entity.CurrentApproverStaffNumber}", entity.ReferenceNumber);
                                    }
                                }
                                catch (Exception apiEx)
                                {
                                    SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail", $"IntegrationCircle API error: {apiEx.Message}", entity.ReferenceNumber);
                                }
                            }
                        }
                        else
                        {
                            SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                                $"Applicant has no ViceDeanStaffNumber. UserId: {entity.ApplicantUserStoreUserId.Value}",
                                entity.ReferenceNumber);
                        }
                    }
                    else
                    {
                        SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                            $"Applicant details not found in UserStore for UserId: {entity.ApplicantUserStoreUserId.Value}",
                            entity.ReferenceNumber);
                    }
                }
                else
                {
                    SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                        $"ApplicantUserStoreUserId is null or zero for ApplicationId: {entity.Id}",
                        entity.ReferenceNumber);
                }

                // If no Vice Dean email found, log and return null (don't send email)
                if (!viceDeanFound || string.IsNullOrEmpty(vdEmailAddress))
                {
                    SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                        $"No Vice Dean email address found after checking all 3 sources for ApplicationId: {entity.Id}. Cannot send email.",
                        entity.ReferenceNumber);
                    return null;
                }

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });
                        ucdgInbox = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(vdEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = vdEmailAddress }
                        };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                        };
                            }
                            break;
                        }
                }

                var tempNames = await AddTemporaryApproversToEmailListAsync(emailList, entity.Id, "Second Line Manager (Temporary)", "SendNewApplicationViceDeanReceivedEmail", entity.ReferenceNumber);

                if (tempNames.Any())
                {
                    sendTo = $"{sendTo}, {string.Join(", ", tempNames)}";
                }

                var body = GetNewApplicationViceDeanReceivedEmailBody(entity, sendTo);

                // Use the passed parameter for subject
                var subject = isResubmission
                    ? $"Application Resubmitted - {entity.ReferenceNumber}"
                    : "New Application Received - Second Line Manager";

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = subject,
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                    $"Sending email to Vice Dean: {vdEmailAddress}, Subject: {subject}, IsResubmission: {isResubmission}, Reference: {entity.ReferenceNumber}",
                    entity.ReferenceNumber);

                _notificationService.SendAsync(msg);

                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = subject,
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicationViceDeanReceivedEmail",
                    $"Exception: {ex.Message}, StackTrace: {ex.StackTrace}",
                    model.ReferenceNumber ?? model.Id.ToString());
                return null;
            }
        }
        private async Task<string> GetFundAdminEmail()
        {
            var roleName = AssignableUserRoles.FundAdministrator.GetDescription();

            var fundAdminRole = _userStore.Roles
                .AsEnumerable()
                .FirstOrDefault(r => r.Name != null && string.Equals(r.Name.Trim(), roleName, StringComparison.OrdinalIgnoreCase));

            if (fundAdminRole != null && fundAdminRole.RoleId != 0)
            {
                var userRole = _userStore.UserRoles
                    .FirstOrDefault(u => u.RoleId == fundAdminRole.RoleId && u.IsActive);

                if (userRole != null)
                {
                    var fundAdmin = await _userStore.Users
                        .FirstOrDefaultAsync(u => u.UserId == userRole.UserId && u.IsActive);

                    if (fundAdmin != null)
                        return fundAdmin.Email;
                }
            }
            return null;
        }

        private async Task<string> GetSiaDirectorEmail()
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
                    var siaDirector = await _userStore.Users
                        .FirstOrDefaultAsync(u => u.UserId == userRole.UserId && u.IsActive);

                    if (siaDirector != null)
                        return siaDirector.Email;
                }
            }
            return null;
        }


        public async Task<NotificationResourceModel> SendAwardLetterReadyEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null)
                {
                    SaveEmailErrorLog("SendAwardLetterReadyEmail", "Entity is null", model.ReferenceNumber);
                    return null;
                }


                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }


                if (entity.Applicant == null)
                {
                    SaveEmailErrorLog("SendAwardLetterReadyEmail", $"Applicant is still null after update for ApplicationId: {entity.Id}", model.ReferenceNumber);
                    return null;
                }

                if (string.IsNullOrEmpty(entity.Applicant.EmailAddress))
                {
                    SaveEmailErrorLog("SendAwardLetterReadyEmail", $"Applicant email is null or empty for ApplicationId: {entity.Id}", model.ReferenceNumber);
                    return null;
                }

                var applicantEmailAddress = entity.Applicant.EmailAddress;

                // Check if applicant is in MEC - don't send if they are
                if (UserExistsInMec(entity.Applicant.StaffNumber))
                {
                    SaveEmailErrorLog("SendAwardLetterReadyEmail", $"Skipping email - User is MEC member: {entity.Applicant.StaffNumber}", model.ReferenceNumber);
                    return null;
                }

                SaveEmailErrorLog("SendAwardLetterReadyEmail", $"Preparing to send Award Letter email to: {applicantEmailAddress}", model.ReferenceNumber);

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });
                        ucdgInbox = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(applicantEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = applicantEmailAddress }
                        };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                        };
                            }
                            break;
                        }
                }

                // Check if email list has recipients
                if (emailList.Count == 0)
                {
                    SaveEmailErrorLog("SendAwardLetterReadyEmail", "No recipients in email list", model.ReferenceNumber);
                    return null;
                }


                var templatePath = Path.Combine(Environment.CurrentDirectory, @"Template\", "AwardLetterReady.html");
                if (!File.Exists(templatePath))
                {
                    SaveEmailErrorLog("SendAwardLetterReadyEmail", $"Template not found at: {templatePath}", model.ReferenceNumber);
                    return null;
                }

                string body;
                using (StreamReader reader = new StreamReader(templatePath))
                {
                    body = reader.ReadToEnd();
                }

                var applicantFullName = $"{entity.Applicant.FirstName ?? ""} {entity.Applicant.Surname ?? ""}".Trim();
                if (string.IsNullOrWhiteSpace(applicantFullName))
                {
                    applicantFullName = "Applicant";
                }

                var expiryDate = entity.SubmittedDate != DateTime.MinValue
                    ? entity.SubmittedDate.AddDays(14)
                    : DateTime.Now.AddDays(14);

                body = body.Replace("{ApplicantFullName}", applicantFullName);
                body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber ?? "");
                body = body.Replace("{FundingCallName}", entity.FundingCalls?.FundingCallName ?? "UCDG Funding");
                body = body.Replace("{ApprovedAmount}", !string.IsNullOrEmpty(entity.ApprovedAmount) ? entity.ApprovedAmount : "0.00");
                body = body.Replace("{ExpiryDate}", expiryDate.ToString("dd MMMM yyyy"));

                var applicationUrl = environ == EnvironmentConstants.Test
                    ? _config.GetSection("AppSettings:ApplicationURLQA").Value
                    : _config.GetSection("AppSettings:ApplicationURL").Value;
                body = body.Replace("{ApplicationURL}", applicationUrl ?? "");

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = $"Award Letter Ready for Action - {entity.ReferenceNumber ?? model.ReferenceNumber}",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };

                _notificationService.SendAsync(msg);

                if (environ.Equals(EnvironmentConstants.Production) && ucdgInbox.Count > 0)
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = $"Award Letter Ready for Action - {entity.ReferenceNumber ?? model.ReferenceNumber}",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                SaveEmailErrorLog("SendAwardLetterReadyEmail", $"SUCCESS - Award Letter email sent to {applicantEmailAddress}", model.ReferenceNumber);
                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendAwardLetterReadyEmail", $"Exception: {ex.Message}, StackTrace: {ex.StackTrace}", model.ReferenceNumber);
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendResubmittedApplicationToHODEmail(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null) return null;

                if (entity.ApplicantUserStoreUserId != null) entity = await GetUpdateApplicantDetails(entity);

                var sendTo = "HOD";
                var hodEmailAddress = "";
                bool hodFound = false;

                if (entity.Applicant.UserId != 0)
                {
                    var applicantDetails = await _userStore.Users.AsNoTracking().Where(c => c.UserId == entity.Applicant.UserId).FirstOrDefaultAsync();

                    if (!string.IsNullOrEmpty(entity.CurrentApproverStaffNumber))
                    {
                        // CHECK 1: Try UserStore first
                        var hodDetails = await _userStore.Users.AsNoTracking()
                            .Where(u => u.HRPostNumber.ToLower().Trim() == entity.CurrentApproverStaffNumber.ToLower().Trim())
                            .FirstOrDefaultAsync();

                        if (hodDetails != null)
                        {
                            if (!UserExistsInMec(hodDetails.HRPostNumber))
                            {
                                var title = char.ToUpper(hodDetails.Title[0]) + "" + hodDetails.Title.Substring(1).ToLower();
                                sendTo = hodDetails.Name + " " + hodDetails.Surname;
                                hodEmailAddress = hodDetails.Email;
                                hodFound = true;
                                SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", $"HOD found in UserStore: {hodEmailAddress}", entity.ReferenceNumber);
                            }
                        }

                        // CHECK 2: Try Legacy Users table as fallback
                        if (!hodFound)
                        {
                            var legacyHodDetails = await _context.Users.AsNoTracking()
                                  .Where(u => u.HODStaffNUmber.ToLower().Trim() == entity.CurrentApproverStaffNumber.ToLower().Trim())
                                  .FirstOrDefaultAsync();

                            if (legacyHodDetails != null)
                            {
                                if (!UserExistsInMec(legacyHodDetails.StaffNumber))
                                {
                                    var title = char.ToUpper(legacyHodDetails.Title[0]) + "" + legacyHodDetails.Title.Substring(1).ToLower();
                                    sendTo = legacyHodDetails.FirstName + " " + legacyHodDetails.Surname;
                                    hodEmailAddress = legacyHodDetails.EmailAddress;
                                    hodFound = true;
                                    SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", $"HOD found in Legacy table: {hodEmailAddress}", entity.ReferenceNumber);

                                }
                            }
                        }

                        // CHECK 3: Try IntegrationCircle API as last resort
                        if (!hodFound)
                        {
                            try
                            {
                                var staffInfo = await _integrationCircleService.GetStaffInformationWithStaffNum(entity.CurrentApproverStaffNumber);

                                if (staffInfo != null && !string.IsNullOrEmpty(staffInfo.EMAIL_ADDRESS))
                                {
                                    if (!UserExistsInMec(staffInfo.EMPLOYEE_NUMBER))
                                    {

                                        hodEmailAddress = staffInfo.EMAIL_ADDRESS;
                                        sendTo = $"{staffInfo.FIRST_NAME} {staffInfo.LAST_NAME}".Trim();
                                        if (string.IsNullOrWhiteSpace(sendTo))
                                            sendTo = "HOD";
                                        hodFound = true;
                                        SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", $"HOD found via IntegrationCircle API: {hodEmailAddress}", entity.ReferenceNumber);
                                    }
                                }
                                else
                                {
                                    SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", $"IntegrationCircle API returned null or no email for staff number: {entity.CurrentApproverStaffNumber}", entity.ReferenceNumber);
                                }
                            }
                            catch (Exception apiEx)
                            {
                                SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", $"IntegrationCircle API error: {apiEx.Message}", entity.ReferenceNumber);
                            }
                        }
                    }
                    else
                    {
                        SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", $"Applicant has no LineManagerStaffNumber. UserId: {entity.Applicant.UserId}", entity.ReferenceNumber);
                    }
                }
                else
                {
                    SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", $"Applicant.UserId is 0 for ApplicationId: {entity.Id}", entity.ReferenceNumber);
                }

                var emailList = new List<MessageRecipient>();
                if (!string.IsNullOrEmpty(hodEmailAddress))
                {
                    emailList = new List<MessageRecipient>
            {
                new MessageRecipient() { EmailAddress = hodEmailAddress }
            };
                }
                else
                {
                    SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", $"No HOD email address found after checking all 3 sources for ApplicationId: {entity.Id}", entity.ReferenceNumber);
                    return null;
                }
                // Get temporary approvers and append to sendTo
                var tempNames = await AddTemporaryApproversToEmailListAsync(emailList, entity.Id, "First Line Manager (Temporary)", "SendResubmittedApplicationToHODEmail", entity.ReferenceNumber);

                if (tempNames.Any())
                {
                    sendTo = $"{sendTo}, {string.Join(", ", tempNames)}";
                }
                var body = GetResubmittedApplicationHODEmailBody(entity, sendTo);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = $"Application Resubmitted - {entity.ReferenceNumber}",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);

                SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", $"Email sent to HOD: {hodEmailAddress}", entity.ReferenceNumber);

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendResubmittedApplicationToHODEmail", ex.Message, model.ReferenceNumber);
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendApplicationViceDeanDeclinedEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);
                var declineReason = await _context.Comments.Where(c => c.ApplicationsId == entity.Id).OrderByDescending(c => c.Id).FirstOrDefaultAsync();

                if (entity.ApplicantUserStoreUserId != null) entity = await GetUpdateApplicantDetails(entity);

                //var applicantEmailAddress = entity.Applicant.EmailAddress;

                string applicantEmailAddress = null;

                if (!UserExistsInMec(entity.Applicant.StaffNumber))
                {
                    applicantEmailAddress = entity.Applicant.EmailAddress;
                }

                var reason = "";
                reason = !string.IsNullOrEmpty(declineReason.Comment) ? declineReason.Comment : "Please login to view why your application was declined";
                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });


                        ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                        };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(applicantEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                            {

                                new MessageRecipient() { EmailAddress = applicantEmailAddress }
                            };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                            };
                            }

                            break;
                        }
                }

                var body = GetApplicationViceDeanDeclinedEmailBody(entity, approverName, reason);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Application Declined",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);

                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Application Approved - Fund Admin",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendApplicationViceDeanDeclinedEmail", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendApplicationViceDeanRfiEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null) return null;

                // Check for duplicate
                var recentRfiEmail = await _context.ErrorLogs
                    .Where(e => e.Functionality == "SendApplicationViceDeanRFIEmail"
                                && e.ApplicationError != null
                                && e.ApplicationError.Contains(entity.ReferenceNumber)
                                && e.DateCreated > DateTime.Now.AddMinutes(-5))
                    .FirstOrDefaultAsync();

                if (recentRfiEmail != null)
                {
                    SaveEmailErrorLog("SendApplicationViceDeanRFIEmail", $"Duplicate RFI email prevented", "");
                    return null;
                }

                var declineReason = await _context.Comments.Where(c => c.ApplicationsId == entity.Id).OrderByDescending(c => c.Id).FirstOrDefaultAsync();

                if (entity.ApplicantUserStoreUserId != null) entity = await GetUpdateApplicantDetails(entity);

                var reason = "";
                //var applicantEmailAddress = entity.Applicant.EmailAddress;
                string applicantEmailAddress = null;

                if (!UserExistsInMec(entity.Applicant.StaffNumber))
                {
                    applicantEmailAddress = entity.Applicant.EmailAddress;
                }

                reason = !string.IsNullOrEmpty(declineReason.Comment) ? declineReason.Comment : "Please login to view why your application was returned for information";

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });

                        ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                            };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(applicantEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                                {

                                    new MessageRecipient() { EmailAddress = applicantEmailAddress }
                                };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                                {
                                    new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                                };
                            }

                            break;
                        }
                }

                var body = GetSendApplicationViceDeanRfiEmailBody(entity, approverName, reason);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Second Line Manager Application RFI",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);

                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Second Line Manager Application RFI",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendApplicationViceDeanRFIEmail", ex.Message, "");
                return null;
            }
        }



        public async Task<NotificationResourceModel> SendNewApplicationFundingAdminReceivedEmail(ApplicationDetailsViewModel model, bool isResubmission = false)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null) return null;
                // DUPLICATE CHECK FOR FUND ADMIN EMAIL
                var recentFundAdminEmail = await _context.ErrorLogs
                    .Where(e => e.Functionality == "SendNewApplicationFundingAdminReceivedEmail"
                                && e.ApplicationError != null
                                && e.ApplicationError.Contains(entity.ReferenceNumber)
                                && e.DateCreated > DateTime.Now.AddMinutes(-5))
                    .FirstOrDefaultAsync();

                if (recentFundAdminEmail != null)
                {
                    SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail",
                        $"Duplicate Fund Admin email prevented for ref: {entity.ReferenceNumber}",
                        "");
                    return null;
                }
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }
                var sendTo = "Fund Administrator";
                var fundAdminEmailAddress = "";
                bool fundAdminFound = false;

                // Get the Fund Admin's staff number from CurrentApproverStaffNumber
                var fundAdminStaffNumber = entity.CurrentApproverStaffNumber;

                if (!string.IsNullOrEmpty(fundAdminStaffNumber))
                {
                    // CHECK 1: Try UserStore by staff number
                    var fundAdminDetails = await _userStore.Users.AsNoTracking()
                        .FirstOrDefaultAsync(u => u.HRPostNumber != null && u.HRPostNumber.Trim() == fundAdminStaffNumber.Trim() && u.IsActive);

                    if (fundAdminDetails != null)
                    {
                        var title = !string.IsNullOrEmpty(fundAdminDetails.Title)
                            ? char.ToUpper(fundAdminDetails.Title[0]) + fundAdminDetails.Title.Substring(1).ToLower()
                            : "";
                        sendTo = fundAdminDetails.Name + " " + fundAdminDetails.Surname;
                        fundAdminEmailAddress = fundAdminDetails.Email;
                        fundAdminFound = true;

                        SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail",
                            $"Fund Admin found in UserStore by staff number: {fundAdminStaffNumber}",
                            model.ReferenceNumber);
                    }

                    // CHECK 2: Try Legacy Users table
                    if (!fundAdminFound)
                    {
                        var legacyFundAdmin = await _context.Users.AsNoTracking()
                            .FirstOrDefaultAsync(u => u.StaffNumber != null && u.StaffNumber.Trim() == fundAdminStaffNumber.Trim() && u.IsActive);

                        if (legacyFundAdmin != null)
                        {
                            var title = !string.IsNullOrEmpty(legacyFundAdmin.Title)
                                ? char.ToUpper(legacyFundAdmin.Title[0]) + legacyFundAdmin.Title.Substring(1).ToLower()
                                : "";
                            sendTo = title + " " + legacyFundAdmin.FirstName + " " + legacyFundAdmin.Surname;
                            fundAdminEmailAddress = legacyFundAdmin.EmailAddress;
                            fundAdminFound = true;

                            SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail",
                                $"Fund Admin found in Legacy table by staff number: {fundAdminStaffNumber}",
                                model.ReferenceNumber);
                        }
                    }

                    // CHECK 3: Try IntegrationCircle API as last resort
                    if (!fundAdminFound)
                    {
                        try
                        {
                            var staffInfo = await _integrationCircleService.GetStaffInformationWithStaffNum(fundAdminStaffNumber);

                            if (staffInfo != null && !string.IsNullOrEmpty(staffInfo.EMAIL_ADDRESS))
                            {
                                fundAdminEmailAddress = staffInfo.EMAIL_ADDRESS;
                                sendTo = $"{staffInfo.FIRST_NAME} {staffInfo.LAST_NAME}".Trim();
                                if (string.IsNullOrWhiteSpace(sendTo))
                                    sendTo = "Fund Administrator";
                                fundAdminFound = true;
                                SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail", $"Fund Admin found via IntegrationCircle API: {fundAdminEmailAddress}", model.ReferenceNumber);
                            }
                            else
                            {
                                SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail", $"IntegrationCircle API returned null or no email for staff number: {fundAdminStaffNumber}", model.ReferenceNumber);
                            }
                        }
                        catch (Exception apiEx)
                        {
                            SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail", $"IntegrationCircle API error: {apiEx.Message}", model.ReferenceNumber);
                        }
                    }
                }

                // Fallback: If still not found, try to find by Role in UserStore
                if (!fundAdminFound && string.IsNullOrEmpty(fundAdminEmailAddress))
                {
                    var roleName = AssignableUserRoles.FundAdministrator.GetDescription();

                    var fundAdminRole = _userStore.Roles
                        .AsEnumerable()
                        .FirstOrDefault(r => r.Name != null && string.Equals(r.Name.Trim(), roleName, StringComparison.OrdinalIgnoreCase));

                    if (fundAdminRole != null && fundAdminRole.RoleId != 0)
                    {
                        var userRole = _userStore.UserRoles
                            .FirstOrDefault(u => u.RoleId == fundAdminRole.RoleId && u.IsActive);

                        if (userRole != null)
                        {
                            var fundAdminDetails = _userStore.Users.AsNoTracking()
                                .FirstOrDefault(c => c.UserId == userRole.UserId);

                            if (fundAdminDetails != null)
                            {
                                var title = !string.IsNullOrEmpty(fundAdminDetails.Title)
                                    ? char.ToUpper(fundAdminDetails.Title[0]) + fundAdminDetails.Title.Substring(1).ToLower()
                                    : "";
                                sendTo = fundAdminDetails.Name + " " + fundAdminDetails.Surname;
                                fundAdminEmailAddress = fundAdminDetails.Email;
                                fundAdminFound = true;

                                SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail",
                                    $"Fund Admin found in UserStore by role (fallback): {fundAdminEmailAddress}",
                                    model.ReferenceNumber);
                            }
                        }
                    }
                }

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });
                        ucdgInbox = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(fundAdminEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = fundAdminEmailAddress }
                        };
                            }
                            else
                            {
                                SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail",
                                    $"No Fund Admin email address found after checking all 3 sources for staff number: {fundAdminStaffNumber}",
                                    model.ReferenceNumber);
                                return null;
                            }
                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                        };
                            }
                            break;
                        }
                }

                var tempNames = await AddTemporaryApproversToEmailListAsync(emailList, entity.Id, "Fund Administrator (Temporary)", "SendNewApplicationFundingAdminReceivedEmail", entity.ReferenceNumber);

                if (tempNames.Any())
                {
                    sendTo = $"{sendTo}, {string.Join(", ", tempNames)}";
                }

                // Use the passed parameter instead of checking entity properties
                var subject = isResubmission
                    ? $"Application Resubmitted - {entity.ReferenceNumber}"
                    : "New Application Received - Funding Admin";

                var body = GetSendNewApplicationFundingAdminReceivedEmailBody(entity, sendTo);

                var recipientSignature = string.Join(";", emailList
                   .Where(r => !string.IsNullOrWhiteSpace(r.EmailAddress))
                   .Select(r => r.EmailAddress.Trim().ToLower())
                   .OrderBy(e => e));

                var duplicateWindowStart = DateTime.Now.AddMinutes(-2);
                var duplicateSignature = $"SendNewApplicationFundingAdminReceivedEmail|{entity.ReferenceNumber}|{subject}|{recipientSignature}";
                var duplicateSendExists = _context.ErrorLogs.Any(e =>
                    e.Functionality == "SendNewApplicationFundingAdminReceivedEmail" &&
                    e.ApplicationError == duplicateSignature &&
                    e.DateCreated >= duplicateWindowStart);

                if (duplicateSendExists)
                {
                    SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail", $"Duplicate send prevented: {duplicateSignature}", model.ReferenceNumber);
                    return null;
                }

                SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail", duplicateSignature, model.ReferenceNumber);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = subject,
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);

                SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail",
                    $"Email sent to Fund Admin: {fundAdminEmailAddress}, Subject: {subject}, IsResubmission: {isResubmission}",
                    model.ReferenceNumber);

                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = subject,
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendNewApplicationFundingAdminDeclinedEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                var declineReason = await _context.Comments
                    .Where(c => c.ApplicationsId == entity.Id)
                    .OrderByDescending(c => c.Id)
                    .FirstOrDefaultAsync();

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var reason = "";
                var applicantEmailAddress = entity.Applicant.EmailAddress;
                reason = !string.IsNullOrEmpty(declineReason?.Comment)
                    ? declineReason.Comment
                    : "Please login to view why your application was declined";

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });
                        ucdgInbox = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(applicantEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = applicantEmailAddress }
                        };
                            }
                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                        };
                            }
                            break;
                        }
                }

                var body = GetSendNewApplicationFundingAdminDeclinedEmailBody(entity, approverName, reason);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Application Declined - Funding Admin",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);

                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Application Declined - Funding Admin",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicationFundingAdminDeclinedEmail", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendNewApplicationDirectorReceivedEmail(ApplicationDetailsViewModel model, bool isResubmission = false)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null)
                {
                    SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail", "Entity is null", model.ReferenceNumber ?? model.Id.ToString());
                    return null;
                }

                SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail",
                    $"CALLED - isResubmission: {isResubmission}, Reference: {entity?.ReferenceNumber ?? "null"}",
                    model.ReferenceNumber ?? "no ref");

                // : Update applicant details if needed BEFORE checking Applicant
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                //  Check if Applicant is still null after update
                if (entity.Applicant == null)
                {
                    SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail",
                        $"Applicant is null after update for ApplicationId: {entity.Id}",
                        entity.ReferenceNumber);
                    return null;
                }

                var sendTo = "SIA Director";
                var directorEmailAddress = "";
                bool directorFound = false;

                // Get the SIA Director's staff number from CurrentApproverStaffNumber
                var directorStaffNumber = entity.CurrentApproverStaffNumber;

                if (!string.IsNullOrEmpty(directorStaffNumber))
                {
                    // CHECK 1: Try UserStore by staff number
                    var directorDetails = await _userStore.Users.AsNoTracking()
                        .FirstOrDefaultAsync(u => u.HRPostNumber != null && u.HRPostNumber.Trim() == directorStaffNumber.Trim() && u.IsActive);

                    if (directorDetails != null)
                    {
                        var title = !string.IsNullOrEmpty(directorDetails.Title)
                            ? char.ToUpper(directorDetails.Title[0]) + directorDetails.Title.Substring(1).ToLower()
                            : "";
                        sendTo = directorDetails.Name + " " + directorDetails.Surname;
                        directorEmailAddress = directorDetails.Email;
                        directorFound = true;

                        SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail",
                            $"SIA Director found in UserStore by staff number: {directorStaffNumber}",
                            model.ReferenceNumber);
                    }

                    // CHECK 2: Try Legacy Users table
                    if (!directorFound)
                    {
                        var legacyDirector = await _context.Users.AsNoTracking()
                            .FirstOrDefaultAsync(u => u.StaffNumber != null && u.StaffNumber.Trim() == directorStaffNumber.Trim() && u.IsActive);

                        if (legacyDirector != null)
                        {
                            var title = !string.IsNullOrEmpty(legacyDirector.Title)
                                ? char.ToUpper(legacyDirector.Title[0]) + legacyDirector.Title.Substring(1).ToLower()
                                : "";
                            sendTo = title + " " + legacyDirector.FirstName + " " + legacyDirector.Surname;
                            directorEmailAddress = legacyDirector.EmailAddress;
                            directorFound = true;

                            SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail",
                                $"SIA Director found in Legacy table by staff number: {directorStaffNumber}",
                                model.ReferenceNumber);
                        }
                    }

                    // CHECK 3: Try IntegrationCircle API as last resort
                    if (!directorFound)
                    {
                        try
                        {
                            var staffInfo = await _integrationCircleService.GetStaffInformationWithStaffNum(directorStaffNumber);

                            if (staffInfo != null && !string.IsNullOrEmpty(staffInfo.EMAIL_ADDRESS))
                            {
                                directorEmailAddress = staffInfo.EMAIL_ADDRESS;
                                sendTo = $"{staffInfo.FIRST_NAME} {staffInfo.LAST_NAME}".Trim();
                                if (string.IsNullOrWhiteSpace(sendTo))
                                    sendTo = "SIA Director";
                                directorFound = true;
                                SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail", $"SIA Director found via IntegrationCircle API: {directorEmailAddress}", model.ReferenceNumber);
                            }
                            else
                            {
                                SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail", $"IntegrationCircle API returned null or no email for staff number: {directorStaffNumber}", model.ReferenceNumber);
                            }
                        }
                        catch (Exception apiEx)
                        {
                            SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail", $"IntegrationCircle API error: {apiEx.Message}", model.ReferenceNumber);
                        }
                    }
                }
                else
                {
                    SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail", $"DirectorStaffNumber is null or empty for ApplicationId: {entity.Id}", model.ReferenceNumber);
                }

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });
                        ucdgInbox = new List<MessageRecipient>
                {
                    new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(directorEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = directorEmailAddress }
                        };
                            }
                            else
                            {
                                SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail",
                                    $"No SIA Director email address found after checking all 3 sources for staff number: {directorStaffNumber}",
                                    model.ReferenceNumber);
                                return null;
                            }
                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                        };
                            }
                            break;
                        }
                }

                var tempNames = await AddTemporaryApproversToEmailListAsync(emailList, entity.Id, "SIA Director (Temporary)", "SendNewApplicationDirectorReceivedEmail", entity.ReferenceNumber);

                if (tempNames.Any())
                {
                    sendTo = $"{sendTo}, {string.Join(", ", tempNames)}";
                }

                var body = GetSendNewApplicationDirectorReceivedEmailBody(entity, sendTo);

                var subject = isResubmission
                    ? $"Application Resubmitted - {entity.ReferenceNumber}"
                    : "New Application Received - SIA Director";
                var recipientSignature = string.Join(";", emailList
                    .Where(r => !string.IsNullOrWhiteSpace(r.EmailAddress))
                    .Select(r => r.EmailAddress.Trim().ToLower())
                    .OrderBy(e => e));

                var duplicateWindowStart = DateTime.Now.AddMinutes(-2);
                var duplicateSignature = $"SendNewApplicationDirectorReceivedEmail|{entity.ReferenceNumber}|{subject}|{recipientSignature}";
                var duplicateSendExists = _context.ErrorLogs.Any(e =>
                    e.Functionality == "SendNewApplicationDirectorReceivedEmail" &&
                    e.ApplicationError == duplicateSignature &&
                    e.DateCreated >= duplicateWindowStart);

                if (duplicateSendExists)
                {
                    SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail", $"Duplicate send prevented: {duplicateSignature}", model.ReferenceNumber);
                    return null;
                }

                SaveEmailErrorLog("SendNewApplicationFundingAdminReceivedEmail", duplicateSignature, model.ReferenceNumber);


                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = subject,
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);

                SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail",
                    $"Email sent to SIA Director: {directorEmailAddress}, Subject: {subject}, IsResubmission: {isResubmission}",
                    model.ReferenceNumber);

                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgMsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = subject,
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgMsg);
                }

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicationDirectorReceivedEmail", $"Exception: {ex.Message}, StackTrace: {ex.StackTrace}", model.ReferenceNumber ?? model.Id.ToString());
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendSubmissionReportDueEmail(ProgressReportDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                if (model.Id == 0) return null;
                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.ApplicationId);

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var applicantEmailAddress = entity.Applicant.EmailAddress;

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });


                        ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient()
                                { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                        };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(applicantEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                            {

                                new MessageRecipient() { EmailAddress = applicantEmailAddress }
                            };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                            };
                            }

                            break;
                        }
                }

                var body = GetSubmissionReportDueEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Progress Report Submitted",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);

                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Progress Report Submitted",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };

                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendSubmissionReportDueEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendFundingAdminReviewEmailBody(ProgressReportDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                if (model.Id == 0) return null;
                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.Id == model.ApplicationId);

                var fundingAdmin = await _userStore.Users.Include(c => c.UserRoles).ThenInclude(c => c.Role).Where(o => o.UserRoles.Any(ur => ur.Role.RoleType == UserRolesConstants.FundAdministrator)).ToListAsync();

                if (entity == null) return null;
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }
                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });


                        ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                        };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (fundingAdmin.Count > 0)
                            {
                                fundingAdmin.ForEach(email =>
                                {
                                    emailList.Add(new MessageRecipient() { EmailAddress = email.Email });
                                });
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                            };
                            }

                            break;
                        }
                }

                var body = GetFundingAdminReviewEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Progress Report Review",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);


                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Progress Report Review",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };

                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendFundingAdminReviewEmailBody", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendApplicantRfiEmail(ProgressReportDetailsViewModel model)
        {
            try
            {

                var reminderValue = Array.Empty<string>();

                if (model.Id == 0) return null;
                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.ApplicationId);

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var applicantEmailAddress = entity.Applicant.EmailAddress;
                {
                    var environ = _config.GetSection("AppSettings:Environment").Value;
                    var emailList = new List<MessageRecipient>();
                    var ucdgInbox = new List<MessageRecipient>();
                    var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;

                    var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                    switch (environ)
                    {
                        case EnvironmentConstants.Test:
                            testEmails?.Split(";").ToList().ForEach(email =>
                            {
                                emailList.Add(new MessageRecipient() { EmailAddress = email });
                            });


                            ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                            };
                            break;
                        case EnvironmentConstants.Production:
                            {
                                if (!string.IsNullOrEmpty(applicantEmailAddress))
                                {
                                    emailList = new List<MessageRecipient>
                                {

                                    new MessageRecipient() { EmailAddress = applicantEmailAddress }
                                };
                                }

                                if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                                {
                                    ucdgInbox = new List<MessageRecipient>
                                {
                                    new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                                };
                                }

                                break;
                            }
                    }

                    var reportComment = await _context.ProgressReportComments.Include(c => c.User).Include(c => c.ProgressReports).Where(f => f.ProgressReports.Id == model.Id).OrderByDescending(c => c.Id).FirstOrDefaultAsync();


                    var body = GetApplicantReportRfiEmailBody(entity, reportComment.Comment);

                    var msg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Progress Report Returned For Information",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = emailList,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(msg);


                    if (environ.Equals(EnvironmentConstants.Production))
                    {
                        var ucdgInboxmsg = new NotificationResourceModel()
                        {
                            MessageBody = body,
                            Subject = "Progress Report Returned For Information",
                            Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                            ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                            MessageRecipient = ucdgInbox,
                            reminder = reminderValue
                        };

                        _notificationService.SendAsync(ucdgInboxmsg);
                    }

                    return msg;
                }

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendFundingAdminReviewEmailBody", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendFundingReportFinalizedEmail(ProgressReportDetailsViewModel model)
        {
            try
            {

                var reminderValue = Array.Empty<string>();

                if (model.Id == 0) return null;
                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.ApplicationId);
                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }
                var applicantEmailAddress = entity.Applicant.EmailAddress;


                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });


                        ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                        };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(applicantEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                            {

                                new MessageRecipient() { EmailAddress = applicantEmailAddress }
                            };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                            };
                            }

                            break;
                        }
                }

                var body = GetFundingReportFinalizedEmailBody(entity);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Progress Report Finalized",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);

                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Progress Report Finalized",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };

                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendFundingReportFinalizedEmail", ex.Message, "");
                return null;
            }
        }


        public async Task<NotificationResourceModel> SendNewApplicationDirectorDeclinedEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var declineReason = await _context.Comments.Where(c => c.ApplicationsId == entity.Id).OrderByDescending(c => c.Id).FirstOrDefaultAsync();

                var reason = "";
                var applicantEmailAddress = entity.Applicant.EmailAddress;
                reason = !string.IsNullOrEmpty(declineReason.Comment) ? declineReason.Comment : "Please login to view why your application was declined";

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });


                        ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                        };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(applicantEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                            {

                                new MessageRecipient() { EmailAddress = applicantEmailAddress }
                            };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                            };
                            }

                            break;
                        }
                }

                var body = GetSendNewApplicationDirectorDeclinedEmailBody(entity, approverName, reason);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Application Declined - SIA Director",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);


                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Application Declined - SIA Director",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);

                }

                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicationDirectorDeclinedEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendNewApplicationFbpEmailBody(ApplicationDetailsViewModel model)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).AsNoTracking().FirstOrDefaultAsync(f => f.Id == model.Id);

                var fbpEmailAddress = "";
                if (entity == null) return null;

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                {
                    var sendTo = "Financial Business Partner";

                    if (entity.Applicant.UserId != 0)
                    {

                        var fundAdmin = await _userStore.Roles.Where(r => r.Name.ToLower().Trim() == AssignableUserRoles.FinancialBusinessPartner.GetDescription().ToLower().Trim()).FirstOrDefaultAsync();

                        if (fundAdmin != null)
                        {
                            if (fundAdmin.RoleId != 0)
                            {
                                var userRole = await _userStore.UserRoles.Where(u => u.RoleId == fundAdmin.RoleId && u.IsActive).FirstOrDefaultAsync();
                                var fundAdminDetails = await _userStore.Users.Where(c => c.UserId == userRole.UserId).FirstOrDefaultAsync();
                                var title = char.ToUpper(fundAdminDetails.Title[0]) + "" + fundAdminDetails.Title.Substring(1).ToLower();

                                sendTo = fundAdminDetails.Name + " " + fundAdminDetails.Surname;
                                fbpEmailAddress = fundAdminDetails.Email;
                            }
                        }
                    }


                    var environ = _config.GetSection("AppSettings:Environment").Value;
                    var emailList = new List<MessageRecipient>();
                    var ucdgInbox = new List<MessageRecipient>();
                    var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;


                    var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                    switch (environ)
                    {
                        case "Test":
                            testEmails?.Split(";").ToList().ForEach(email =>
                            {
                                emailList.Add(new MessageRecipient() { EmailAddress = email });
                            });


                            ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                            };
                            break;
                        case EnvironmentConstants.Production:
                            {
                                if (!string.IsNullOrEmpty(fbpEmailAddress))
                                {
                                    emailList = new List<MessageRecipient>
                                {

                                    new MessageRecipient() { EmailAddress = fbpEmailAddress }
                                };
                                }

                                if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                                {
                                    ucdgInbox = new List<MessageRecipient>
                                {
                                    new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                                };
                                }

                                break;
                            }
                    }

                    var body = GetNewApplicationFbpReceivedEmailBody(entity, sendTo);

                    var msg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "New Application Received - Financial Business Partner",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = emailList,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(msg);


                    if (environ.Equals(EnvironmentConstants.Production))
                    {
                        var ucdgInboxmsg = new NotificationResourceModel()
                        {
                            MessageBody = body,
                            Subject = "New Application Received - Financial Business Partner",
                            Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                            ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                            MessageRecipient = ucdgInbox,
                            reminder = reminderValue
                        };

                        _notificationService.SendAsync(ucdgInboxmsg);
                    }

                    return msg;
                }

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendNewApplicationFBPEmailBody", ex.Message, "");
                return null;
            }
        }
        public async Task<NotificationResourceModel> SendApplicationDirectorRfiEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                // null check BEFORE duplicate check
                if (entity == null) return null;

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                // Check for duplicate
                var recentRfiEmail = await _context.ErrorLogs
                    .Where(e => e.Functionality == "SendApplicationDirectorRFIEmail"
                                && e.ApplicationError != null
                                && e.ApplicationError.Contains(entity.ReferenceNumber)
                                && e.DateCreated > DateTime.Now.AddMinutes(-5))
                    .FirstOrDefaultAsync();

                if (recentRfiEmail != null)
                {
                    SaveEmailErrorLog("SendApplicationDirectorRFIEmail", $"Duplicate RFI email prevented for ref: {entity.ReferenceNumber}", "");
                    return null;
                }
                var declineReason = await _context.Comments.Where(c => c.ApplicationsId == entity.Id).OrderByDescending(c => c.Id).FirstOrDefaultAsync();

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var reason = "";
                var directorEmailAddress = entity.Applicant.EmailAddress;
                reason = !string.IsNullOrEmpty(declineReason.Comment) ? declineReason.Comment : "Please login to view why your application was returned for information";


                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                switch (environ)
                {
                    case "Test":
                        testEmails?.Split(";").ToList().ForEach(email =>
                        {
                            emailList.Add(new MessageRecipient() { EmailAddress = email });
                        });


                        ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                        };
                        break;
                    case EnvironmentConstants.Production:
                        {
                            if (!string.IsNullOrEmpty(directorEmailAddress))
                            {
                                emailList = new List<MessageRecipient>
                            {

                                new MessageRecipient() { EmailAddress = directorEmailAddress }
                            };
                            }

                            if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                            {
                                ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                            };
                            }

                            break;
                        }
                }

                var body = GetApplicationDirectorRfiEmailBody(entity, approverName, reason);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Return for Information - SIA Director",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);



                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Fund Admin - Return for Information",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }
                return msg;

            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendApplicationDirectorRFIEmail", ex.Message, "");
                return null;
            }
        }

        public async Task<NotificationResourceModel> SendApplicationFundAdminRfiEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                // ✅ Moved null check BEFORE duplicate check
                if (entity == null) return null;

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                // Check for duplicate
                var recentRfiEmail = await _context.ErrorLogs
                    .Where(e => e.Functionality == "SendApplicationFundAdminRFIEmail"
                                && e.ApplicationError != null
                                && e.ApplicationError.Contains(entity.ReferenceNumber)
                                && e.DateCreated > DateTime.Now.AddMinutes(-5))
                    .FirstOrDefaultAsync();

                if (recentRfiEmail != null)
                {
                    SaveEmailErrorLog("SendApplicationFundAdminRFIEmail", $"Duplicate RFI email prevented for ref: {entity.ReferenceNumber}", "");
                    return null;
                }
                var declineReason = await _context.Comments.Where(c => c.ApplicationsId == entity.Id).OrderByDescending(c => c.Id).FirstOrDefaultAsync();

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                var reason = "Please login to view why your application was returned for information";
                var applicantEmailAddress = entity.Applicant.EmailAddress;

                if (declineReason != null)
                {
                    reason = !string.IsNullOrEmpty(declineReason.Comment) ? declineReason.Comment : "Please login to view why your application was returned for information";
                }

                if (entity == null) return null;
                var environ = _config.GetSection("AppSettings:Environment").Value;
                var emailList = new List<MessageRecipient>();
                var ucdgInbox = new List<MessageRecipient>();
                var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;

                var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                if (environ == "Test")
                {
                    testEmails.Split(";").ToList().ForEach(email =>
                    {
                        emailList.Add(new MessageRecipient() { EmailAddress = email });
                    });


                    ucdgInbox = new List<MessageRecipient>
                    {
                        new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                    };
                }

                if (environ == EnvironmentConstants.Production)
                {
                    if (!string.IsNullOrEmpty(applicantEmailAddress))
                    {
                        emailList = new List<MessageRecipient>
                        {

                            new MessageRecipient() { EmailAddress = applicantEmailAddress }
                        };
                    }

                    if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                    {
                        ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                        };
                    }
                }

                var body = GetApplicationFundAdminRfiEmailBody(entity, approverName, reason);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Fund Admin - Return for Information",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);


                if (environ.Equals(EnvironmentConstants.Production))
                {
                    var ucdgInboxmsg = new NotificationResourceModel()
                    {
                        MessageBody = body,
                        Subject = "Fund Admin - Return for Information",
                        Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                        ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                        MessageRecipient = ucdgInbox,
                        reminder = reminderValue
                    };
                    _notificationService.SendAsync(ucdgInboxmsg);
                }

                return msg;
            }
            catch (Exception ex)
            {
                throw new NotImplementedException(ex.Message);
            }
        }

        private string GetNewApplicantEmailBody(Applications entity)
        {

            var body = "";
            if (entity == null) return body;

            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;

            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "NewApplicationSubmitted.html");
            if (string.IsNullOrEmpty(file)) return body;
            using (StreamReader reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = body.Replace("{ApplicationEndDate}", entity.ApplicationEndDate != null ? entity.ApplicationEndDate.Value.ToShortDateString() : DateTime.Now.ToString(CultureInfo.InvariantCulture));
            body = body.Replace("{ApplicationURL}", (string)ApplicationURL);
            return body;
        }

        private string GetNewApplicantDvcEmailBody(Applications entity)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "NewApplicationDVCReceived.html");
            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }

            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{ReferenceNumber}",
                entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
            body = body.Replace("{ApplicationEndDate}",
                entity.ApplicationEndDate != null
                    ? entity.ApplicationEndDate.Value.ToShortDateString()
                    : DateTime.Now.ToString(CultureInfo.InvariantCulture));

            return body;

        }

        private string GetNewApplicantDvcApprovedEmailBody(Applications entity)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationDVCApproved.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));

            return body;
        }

        private string GetNewApplicantDvcrfiEmailBody(Applications entity)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;

            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationDVCRFI.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }

        private string GetNewApplicantDvcDeclinedEmailBody(Applications entity)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;

            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationDVCDeclined.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }

        private string GetNewApplicantDeanEmailBody(Applications entity)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;

            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "NewApplicationDeanReceived.html");
            if (!string.IsNullOrEmpty(file))
            {
                using (StreamReader reader = new StreamReader(file))
                {
                    body = reader.ReadToEnd();
                }
                body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                body = body.Replace("{ApplicationEndDate}", entity.ApplicationEndDate != null ? entity.ApplicationEndDate.Value.ToShortDateString() : DateTime.Now.ToString(CultureInfo.InvariantCulture));
            }

            return body;
        }

        private string GetNewApplicantDeanApprovedEmailBody(Applications entity)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;

            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationDeanApproved.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                }
            }

            return body;
        }

        private string GetNewApplicantDeanRfiEmailBody(Applications entity)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;

            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationDeanRFI.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                }
            }

            return body;
        }

        private string GetNewApplicantDeanDeclinedEmailBody(Applications entity)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;

            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationDeanDeclined.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                }
            }

            return body;
        }

        private string GetProgressReportRemindermailBody(Applications entity)
        {


            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;



            var body = "";
            if (entity != null)
            {


                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "SendApplicantProgressReportReminder.html");

                if (!string.IsNullOrEmpty(file))
                {
                    var nextYear = DateTime.Now.Year + 1;

                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber);
                    body = body.Replace("{CurrentYear}", nextYear.ToString());
                    body = body.Replace("{NextYear}", nextYear.ToString());
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);


                }
            }

            return body;
        }


        private string GetApplicationRfiEmailBody(Applications entity)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {

                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationRFI.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber);
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }
        private string GetNewApplicationHodEmailBody(Applications entity, string sendTo)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {

                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "NewApplicationHODReceived.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{FullName}", sendTo);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }
        public string GetNewApplicationHodApprovedEmailBody(Applications entity, string approverName)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "NewApplicationHODApproved.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{username}", approverName);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }
        public string GetApplicationHodDeclinedEmailBody(Applications entity, string approverName, string declineReason)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationHODDeclined.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{username}", approverName);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = body.Replace("{Reason}", declineReason);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }
        public string GetNewApplicationViceDeanReceivedEmailBody(Applications entity, string sendTo)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            string body = "";
            if (entity != null)
            {
                string file = Path.Combine(Environment.CurrentDirectory, @"Template\", "NewApplicationViceDeanReceived.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{FullName}", sendTo);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

                }
            }

            return body;
        }
        public string GetApplicationViceDeanApprovedEmailBody(Applications entity, string approverName)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationViceDeanApproved.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{username}", approverName);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                }
            }

            return body;
        }
        public string GetApplicationFundAdminApprovedEmailBody(Applications entity, string approverName)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationApprovedFundAdmin.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{username}", approverName);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }
        public string GetApplicationViceDeanDeclinedEmailBody(Applications entity, string approverName, string reason)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationViceDeanDeclined.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{username}", approverName);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = body.Replace("{Reason}", reason);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }

        public string GetSendApplicationViceDeanRfiEmailBody(Applications entity, string approverName, string reason)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationViceDeanRFI.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{username}", approverName);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = body.Replace("{Reason}", reason);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }


        public string GetSendNewApplicationFundingAdminReceivedEmailBody(Applications entity, string sendTo)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationFundingAdminReceivedEmail.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }
                    body = body.Replace("{FullName}", sendTo);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }
        public string GetSendNewApplicationFundingAdminDeclinedEmailBody(Applications entity, string approverName, string reason)
        {

            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;

            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationFundingAdminDeclinedEmail.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }

                    var applicationLink = _config.GetSection("AppSettings:ApplicationUrl").Value;

                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

                    body = body.Replace("{username}", approverName);
                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
                    body = body.Replace("{Reason}", reason);
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

                }
            }

            return body;
        }


        public string GetSubmissionReportDueEmailBody(Applications entity)
        {

            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;


            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "SubmissionReportDue.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }

                    var applicationLink = _config.GetSection("AppSettings:ApplicationUrl").Value;

                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }

        public string GetFundingAdminReviewEmailBody(Applications entity)
        {

            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "FundAdminProgressReportReview.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }

                    var applicationLink = _config.GetSection("AppSettings:ApplicationUrl").Value;

                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }

        public string GetApplicantReportRfiEmailBody(Applications entity, string comments)
        {

            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;


            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicantReportRFI.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }

                    var applicationLink = _config.GetSection("AppSettings:ApplicationUrl").Value;

                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
                    body = body.Replace("{Reason}", comments);

                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }

        public string GetFundingReportFinalizedEmailBody(Applications entity)
        {

            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;

            var body = "";
            if (entity != null)
            {
                var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "FundingReportSubmission.html");

                if (!string.IsNullOrEmpty(file))
                {
                    using (StreamReader reader = new StreamReader(file))
                    {
                        body = reader.ReadToEnd();
                    }

                    var applicationLink = _config.GetSection("AppSettings:ApplicationUrl").Value;

                    body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
                    body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");

                    body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);
                }
            }

            return body;
        }

        public string GetApplicantFbpDeclineBody(Applications entity, string sendTo)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicantFBPDecliningAwardLetter.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{FullName}", sendTo);
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{ApprovedAmount}", string.Format("{0:C}", entity.ApprovedAmount));
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }


        public string GetEmailBody(Applications entity, string sendTo, string declineReason, string template)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var applicationUrl = _config.GetSection("AppSettings:ApplicationURL").Value;
            var applicationUrlQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;

            var body = string.Empty;
            if (entity == null) return body;

            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", $"{template}.html");
            if (!File.Exists(file)) return body;

            var nextYear = DateTime.Now.Year + 1;
            var currentYear = DateTime.Now.Year.ToString();

            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }

            var applicantFullName = string.Empty;

            if (entity.Applicant != null)
            {
                applicantFullName = $"{entity.Applicant.FirstName} {entity.Applicant.Surname}".Trim();
            }
            else if (entity.ApplicantUserStoreUserId.HasValue)
            {
                var userStoreUser = _userStore.Users
                    .FirstOrDefault(u => u.UserId == entity.ApplicantUserStoreUserId.Value);

                if (userStoreUser != null)
                {
                    applicantFullName = $"{userStoreUser.Name} {userStoreUser.Surname}".Trim();
                }
            }

            body = environ == EnvironmentConstants.Test
                ? body.Replace("{ApplicationURL}", applicationUrlQA)
                : body.Replace("{ApplicationURL}", applicationUrl);

            body = body.Replace("{username}", sendTo ?? string.Empty);
            body = body.Replace("{FullName}", sendTo ?? string.Empty);
            body = body.Replace("{ApplicantFullName}", applicantFullName ?? string.Empty);
            body = body.Replace("{FundingCallName}", entity.FundingCalls?.FundingCallName ?? string.Empty);

            if (!string.IsNullOrWhiteSpace(entity.ApprovedAmount) && int.TryParse(entity.ApprovedAmount, out var approvedAmount))
            {
                body = body.Replace("{ApprovedAmount}", FormatDecimalWithSpaces(approvedAmount));
            }
            else
            {
                body = body.Replace("{ApprovedAmount}", string.Empty);
            }

            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber ?? string.Empty);
            body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
            body = body.Replace("{NextYear}", nextYear.ToString());
            body = body.Replace("{CurrentYear}", currentYear);
            body = body.Replace("{Reason}", declineReason ?? string.Empty);

            return body;
        }

        private static string FormatDecimalWithSpaces(int amount)
        {
            var finalAmountDecimal = (decimal)amount;

            var formattedAmount = finalAmountDecimal.ToString("#,##0.00", CultureInfo.InvariantCulture);

            formattedAmount = formattedAmount.Replace(',', ' ');

            return formattedAmount;
        }

        //ApplicantBody 
        public string GetApplicantDeclineBody(Applications entity, string sendTo)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicatDecliningAwardLetter.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{FullName}", sendTo);
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{ApprovedAmount}", string.Format("{0:C}", entity.ApprovedAmount));
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }




        public string GetSendNewApplicationDirectorReceivedEmailBody(Applications entity, string sendTo)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationDirectorReceivedEmail.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{FullName}", sendTo);
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }
        public string GetSendNewApplicationDirectorDeclinedEmailBody(Applications entity, string approverName, string reason)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationDirectorDeclinedEmail.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (StreamReader reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{username}", approverName);
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{Reason}", reason);
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }



        public string GetNewApplicationFbpReceivedEmailBody(Applications entity, string sendTo)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "NewApplicationFBPReceived.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{FullName}", sendTo);
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }

        private string GetApplicationDirectorRfiEmailBody(Applications entity, string approverName, string reason)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;
            //string contentRootPath = _hostingEnvironment.ContentRootPath;
            //string file = Path.Combine(contentRootPath, @"Template\ApplicationRFI.html");
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationRFI.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{username}", approverName);
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{Reason}", reason);
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber);
            body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }
        private string GetApplicationFundAdminRfiEmailBody(Applications entity, string approverName, string reason)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;
            //string contentRootPath = _hostingEnvironment.ContentRootPath;
            //string file = Path.Combine(contentRootPath, @"Template\ApplicationRFI.html");
            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationFundAdminRFI.html");

            if (string.IsNullOrEmpty(file)) return body;
            using (var reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{username}", approverName);
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{Reason}", reason);
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }
        private string GetAwardLetterReadyEmailBody(Applications entity)
        {
            var body = "";
            if (entity == null) return body;

            // FIX: Check if Applicant exists
            if (entity.Applicant == null)
            {
                SaveEmailErrorLog("GetAwardLetterReadyEmailBody", "Applicant is null", entity.ReferenceNumber);
                return body;
            }

            var templatePath = Path.Combine(Environment.CurrentDirectory, @"Template\", "AwardLetterReady.html");
            if (!File.Exists(templatePath))
            {
                SaveEmailErrorLog("GetAwardLetterReadyEmailBody", $"Template not found at: {templatePath}", entity.ReferenceNumber);
                return body;
            }

            using (StreamReader reader = new StreamReader(templatePath))
            {
                body = reader.ReadToEnd();
            }

            var expiryDate = entity.SubmittedDate != DateTime.MinValue
                ? entity.SubmittedDate.AddDays(14)
                : DateTime.Now.AddDays(14);

            var applicantFullName = $"{entity.Applicant.FirstName} {entity.Applicant.Surname}".Trim();

            body = body.Replace("{ApplicantFullName}", applicantFullName);
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber ?? "");
            body = body.Replace("{FundingCallName}", entity.FundingCalls?.FundingCallName ?? "");
            body = body.Replace("{ApprovedAmount}", !string.IsNullOrEmpty(entity.ApprovedAmount) ? entity.ApprovedAmount : "0.00");
            body = body.Replace("{ExpiryDate}", expiryDate.ToString("dd MMMM yyyy"));

            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }

        private string GetResubmittedApplicationHODEmailBody(Applications entity, string sendTo)
        {
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;
            var ApplicationURLQA = _config.GetSection("AppSettings:ApplicationURLQA").Value;
            var body = "";
            if (entity == null) return body;

            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationResubmittedHOD.html");
            if (string.IsNullOrEmpty(file)) return body;

            using (StreamReader reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }

            body = body.Replace("{FullName}", sendTo);
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{Department}", entity.Applicant.Department ?? "");
            body = body.Replace("{ResubmissionDate}", DateTime.Now.ToString("dd MMMM yyyy"));

            body = environ == EnvironmentConstants.Test ? body.Replace("{ApplicationURL}", ApplicationURLQA) : body.Replace("{ApplicationURL}", ApplicationURL);

            return body;
        }
        private Tuple<List<MessageRecipient>, List<MessageRecipient>> MessageRecipientList(string emailAddress)
        {
            var testEmails = _config.GetSection("AppSettings:testEmails").Value;
            var environ = _config.GetSection("AppSettings:Environment").Value;
            var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
            var emailList = new List<MessageRecipient>();
            var ucdgInbox = new List<MessageRecipient>();

            switch (environ)
            {
                case "Test":
                    testEmails.Split(";").ToList().ForEach(email =>
                    {
                        emailList.Add(new MessageRecipient() { EmailAddress = email });
                    });


                    ucdgInbox = new List<MessageRecipient>
                    {
                        new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                    };
                    break;
                case EnvironmentConstants.Production:
                    {
                        if (!string.IsNullOrEmpty(emailAddress))
                        {
                            emailList = new List<MessageRecipient>
                        {

                            new MessageRecipient() { EmailAddress = emailAddress }
                        };
                        }

                        if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                        {
                            ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                        };
                        }

                        break;
                    }
            }

            return Tuple.Create(ucdgInbox, emailList);
        }

        public async Task<NotificationResourceModel> SendApplicationHodRfiEmail(ApplicationDetailsViewModel model, string approverName)
        {
            try
            {
                var reminderValue = Array.Empty<string>();

                var entity = await _context.Applications
                    .Include(c => c.Applicant)
                    .Include(c => c.FundingCalls)
                    .Include(c => c.ApplicationStatus)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == model.Id);

                if (entity == null) return null;

                if (entity.ApplicantUserStoreUserId != null)
                {
                    entity = await GetUpdateApplicantDetails(entity);
                }

                // Check for duplicate RFI email
                var recentRfiEmail = await _context.ErrorLogs
                    .Where(e => e.Functionality == "SendApplicationHodRFIEmail"
                                && e.ApplicationError != null
                                && e.ApplicationError.Contains(entity.ReferenceNumber)
                                && e.DateCreated > DateTime.Now.AddMinutes(-5))
                    .FirstOrDefaultAsync();

                if (recentRfiEmail != null)
                {
                    SaveEmailErrorLog("SendApplicationHodRFIEmail", $"Duplicate RFI email prevented for ref: {entity.ReferenceNumber}", "");
                    return null;
                }

                var declineReason = await _context.Comments
                    .Where(c => c.ApplicationsId == entity.Id)
                    .OrderByDescending(c => c.Id)
                    .FirstOrDefaultAsync();

                var reason = !string.IsNullOrEmpty(declineReason?.Comment)
                    ? declineReason.Comment
                    : "Please login to view why your application was returned for information";

                var emailList = new List<MessageRecipient>
        {
            new MessageRecipient() { EmailAddress = entity.Applicant.EmailAddress }
        };

                // Use ApplicationHOD_RFI.html template
                var templatePath = Path.Combine(Environment.CurrentDirectory, @"Template\", "ApplicationHOD_RFI.html");
                if (!File.Exists(templatePath))
                {
                    SaveEmailErrorLog("SendApplicationHodRFIEmail", $"Template file not found at: {templatePath}", model.ReferenceNumber);
                    return null;
                }

                string body;
                using (StreamReader reader = new StreamReader(templatePath))
                {
                    body = reader.ReadToEnd();
                }

                var applicantFullName = $"{entity.Applicant.FirstName} {entity.Applicant.Surname}".Trim();

                // Replace placeholders - {username} is the HOD who returned it
                body = body.Replace("{ApplicantFullName}", applicantFullName);
                body = body.Replace("{username}", approverName);  // This shows HOD's name
                body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber ?? "");
                body = body.Replace("{FundingCallName}", entity.FundingCalls?.FundingCallName ?? "");
                body = body.Replace("{Reason}", reason);
                body = body.Replace("{ApprovalDate}", DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss"));

                var environ = _config.GetSection("AppSettings:Environment").Value;
                var applicationUrl = environ == EnvironmentConstants.Test
                    ? _config.GetSection("AppSettings:ApplicationURLQA").Value
                    : _config.GetSection("AppSettings:ApplicationURL").Value;
                body = body.Replace("{ApplicationURL}", applicationUrl);

                var msg = new NotificationResourceModel()
                {
                    MessageBody = body,
                    Subject = "Request for Information - First Line Manager",
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = emailList,
                    reminder = reminderValue
                };
                _notificationService.SendAsync(msg);

                SaveEmailErrorLog("SendApplicationHodRFIEmail",
                    $"RFI email sent to {entity.Applicant.EmailAddress} by HOD {approverName} for ref: {entity.ReferenceNumber}",
                    "");

                return msg;
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendApplicationHodRFIEmail", ex.Message, "");
                return null;
            }
        }

        public void SendNotificationEmail(
        ApplicationDetailsViewModel model,
        User user,
        Applications entity,
        string sendTo,
        string subject,
        string emailTemplate,
        List<ApplicationApproversViewModel> approverDetails,
        string reason)
        {
            string toEmailAddress = string.Empty;
            var reminderValue = Array.Empty<string>();

            if (approverDetails.Count > 0)
            {
                var approver = approverDetails[0];

                if (!UserExistsInMec(approver.StaffNumber))
                {
                    toEmailAddress = approver.EmailAddress;


                    var firstName = approver.Fistname?.Trim();
                    var surname = approver.Surname?.Trim();
                    var fullName = $"{firstName} {surname}".Trim();

                    sendTo = !string.IsNullOrWhiteSpace(fullName)
                        ? fullName
                        : (approver.FullName?.Trim() ?? approver.FullTittle);
                }
            }
            else
            {
                toEmailAddress = user.EmailAddress;
                sendTo = $"{user.FirstName} {user.Surname}".Trim();
            }

            if (model.Id == 0) return;
            if (entity == null) return;

            var body = GetEmailBody(entity, sendTo, reason, emailTemplate);

            // Normalize recipient email to a single address
            toEmailAddress = toEmailAddress?.Trim();
            if (!string.IsNullOrEmpty(toEmailAddress) && (toEmailAddress.Contains(";") || toEmailAddress.Contains(",")))
            {
                toEmailAddress = toEmailAddress
                    .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(e => e.Trim())
                    .FirstOrDefault();
            }

            var (ucdgInbox, emailList) = MessageRecipientList(toEmailAddress);

            emailList = emailList
                .Where(r => !string.IsNullOrWhiteSpace(r.EmailAddress))
                .GroupBy(r => r.EmailAddress.Trim().ToLower())
                .Select(g => new MessageRecipient { EmailAddress = g.First().EmailAddress.Trim() })
                .ToList();

            if (!emailList.Any())
            {
                return;
            }

            var primaryRecipient = emailList.FirstOrDefault()?.EmailAddress?.Trim();
            var duplicateWindowStart = DateTime.Now.AddMinutes(-2);
            var duplicateSignature = $"SendNotificationEmail|{entity.ReferenceNumber}|{subject}|{primaryRecipient}";

            var duplicateSendExists = _context.ErrorLogs.Any(e =>
                e.Functionality == "SendNotificationEmail" &&
                e.ApplicationError == duplicateSignature &&
                e.DateCreated >= duplicateWindowStart);

            if (duplicateSendExists)
            {
                SaveEmailErrorLog("SendNotificationEmail", $"Duplicate send prevented: {duplicateSignature}", entity.ReferenceNumber);
                return;
            }

            SaveEmailErrorLog("SendNotificationEmail", duplicateSignature, entity.ReferenceNumber);

            var primaryMessage = new NotificationResourceModel
            {
                MessageBody = body,
                Subject = subject,
                Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                MessageRecipient = emailList,
                isReminderOnly = false,
                reminder = reminderValue
            };

            _notificationService.SendAsync(primaryMessage);

            var isAwardAcceptanceTemplate = !string.IsNullOrWhiteSpace(emailTemplate)
               && (
                   emailTemplate.StartsWith("ApplicantAcceptingAwardLetter", StringComparison.OrdinalIgnoreCase)
                   || emailTemplate.StartsWith("ApplicatAcceptingAwardLetter", StringComparison.OrdinalIgnoreCase)
               );

            var inboxRecipients = ucdgInbox
                .Where(r => !string.IsNullOrWhiteSpace(r.EmailAddress))
                .Where(r => !string.Equals(r.EmailAddress?.Trim(), toEmailAddress?.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (isAwardAcceptanceTemplate)
            {
                return;
            }

            if (inboxRecipients.Any())
            {
                var inboxCopyMessage = new NotificationResourceModel
                {
                    MessageBody = body,
                    Subject = subject,
                    Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                    ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                    MessageRecipient = inboxRecipients,
                    isReminderOnly = false,
                    reminder = reminderValue
                };

                _notificationService.SendAsync(inboxCopyMessage);
            }
        }

        private async Task<Applications> GetUpdateApplicantDetails(Applications entity)
        {
            var applicantDetails = await _userStore.Users.Where(c => c.UserId == entity.ApplicantUserStoreUserId).FirstOrDefaultAsync();

            if (applicantDetails != null)
            {
                entity.Applicant = new User
                {
                    UserId = applicantDetails.UserId,
                    EmailAddress = applicantDetails.Email,
                    FirstName = applicantDetails.Name,
                    Surname = applicantDetails.Surname,
                    Department = applicantDetails.Department
                };
            }
            else
            {
                int currUserId = entity.ApplicantUserStoreUserId != null ? int.Parse(entity.ApplicantUserStoreUserId.ToString()) : int.Parse(entity?.UserId.ToString());
                var legacyApplicantDetails = await _context.Users.Where(c => c.UserId == currUserId).FirstOrDefaultAsync();
                entity.Applicant = new User
                {
                    UserId = legacyApplicantDetails.UserId,
                    EmailAddress = legacyApplicantDetails.EmailAddress,
                    FirstName = legacyApplicantDetails.FirstName,
                    Surname = legacyApplicantDetails.Surname,
                    Department = legacyApplicantDetails.Department
                };
            }

            return entity;
        }


        private async Task<string> GetEmailByStaffNumber(string staffNumber)
        {
            if (string.IsNullOrEmpty(staffNumber)) return null;

            // CHECK 1: Try UserStore
            var user = await _userStore.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.HRPostNumber == staffNumber && u.IsActive);
            if (user != null) return user.Email;

            // CHECK 2: Try Legacy Users table
            var legacyUser = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.StaffNumber == staffNumber && u.IsActive);
            if (legacyUser != null) return legacyUser.EmailAddress;

            // CHECK 3: Try IntegrationCircle API
            try
            {
                var staffInfo = await _integrationCircleService.GetStaffInformationWithStaffNum(staffNumber);
                if (staffInfo != null && !string.IsNullOrEmpty(staffInfo.EMAIL_ADDRESS))
                {
                    return staffInfo.EMAIL_ADDRESS;
                }
            }
            catch { }

            return null;
        }
        private async Task<List<string>> AddTemporaryApproversToEmailListAsync(List<MessageRecipient> emailList, int applicationId, string temporaryRoleType, string functionName, string referenceNumber)
        {
            var tempUsers = await (
                from tur in _userStore.TemporaryUserRoles
                join role in _userStore.Roles on tur.RoleId equals role.RoleId
                join usr in _userStore.Users on tur.UserId equals usr.UserId
                where tur.ApplicationId == applicationId
                      && tur.IsActive
                      && usr.IsActive
                      && role.RoleType == temporaryRoleType
                select new
                {
                    usr.Email,
                    usr.Name,
                    usr.Surname
                }
            ).ToListAsync();

            var fullNames = new List<string>();

            foreach (var user in tempUsers)
            {
                if (!string.IsNullOrWhiteSpace(user.Email) &&
                    !emailList.Any(x => x.EmailAddress.Equals(user.Email, StringComparison.OrdinalIgnoreCase)))
                {
                    emailList.Add(new MessageRecipient { EmailAddress = user.Email });

                    var fullName = $"{user.Name} {user.Surname}".Trim();
                    if (!string.IsNullOrWhiteSpace(fullName))
                    {
                        fullNames.Add(fullName);
                    }

                    SaveEmailErrorLog(functionName, $"Temporary approver added: {fullName} ({user.Email})", referenceNumber);
                }
            }

            return fullNames;
        }

        public bool UserExistsInMec(string employeeNo)
        {
            if (string.IsNullOrEmpty(employeeNo))
                return false;

            return _context.MecMembers
                           .Any(m => m.EmployeeNo == employeeNo);
        }



         public async Task SendReallocationOfFundsApplicantEmail(List<int> lstAppsToSendEmail)
        {
            try
            {
                foreach (var a in lstAppsToSendEmail)
                {

                    var reminderValue = Array.Empty<string>();

                    var entity = await _context.Applications
                        .Include(c => c.Applicant)
                        .Include(c => c.FundingCalls)
                        .Include(c => c.ApplicationStatus)
                        .AsNoTracking()
                        .FirstOrDefaultAsync(f => f.Id == a);

                    if (entity != null)
                    {


                        string applicantEmail = null;

                        entity = await GetUpdateApplicantDetails(entity);

                        if (entity.Applicant != null)
                        {
                            applicantEmail = entity.Applicant.EmailAddress;
                        }

                        if (string.IsNullOrEmpty(applicantEmail) && entity.UserId.HasValue && entity.UserId.Value > 0)
                        {
                            var legacyUser = await _context.Users
                                .AsNoTracking()
                                .FirstOrDefaultAsync(u => u.UserId == entity.UserId.Value);

                            if (legacyUser != null && !string.IsNullOrEmpty(legacyUser.EmailAddress))
                            {
                                applicantEmail = legacyUser.EmailAddress;
                                SaveEmailErrorLog("SendReallocationOfFundsApplicantEmail", $"Found email from Legacy User: {applicantEmail}", a.ToString());
                            }
                        }

                        if (string.IsNullOrEmpty(applicantEmail) && entity.ApplicantUserStoreUserId.HasValue)
                        {
                            var userStoreUser = await _userStore.Users
                                .AsNoTracking()
                                .FirstOrDefaultAsync(u => u.UserId == entity.ApplicantUserStoreUserId.Value);

                            if (userStoreUser != null && !string.IsNullOrEmpty(userStoreUser.Email))
                            {
                                applicantEmail = userStoreUser.Email;
                                SaveEmailErrorLog("SendReallocationOfFundsApplicantEmail", $"Found email from UserStore: {applicantEmail}", a.ToString());
                            }
                        }

                        if (string.IsNullOrEmpty(applicantEmail))
                        {
                            SaveEmailErrorLog("SendReallocationOfFundsApplicantEmail", $"No email found from any source for application {entity.Id}", a.ToString());

                        }

                        var environ = _config.GetSection("AppSettings:Environment").Value;
                        var emailList = new List<MessageRecipient>();
                        var ucdgInbox = new List<MessageRecipient>();
                        var ucdgEmailAdddress = _config.GetSection("AppSettings:UCDGInbox").Value;
                        var testEmails = _config.GetSection("AppSettings:testEmails").Value;

                        switch (environ)
                        {
                            case "Test":
                                if (!string.IsNullOrEmpty(testEmails))
                                {
                                    testEmails.Split(";").ToList().ForEach(email =>
                                    {
                                        emailList.Add(new MessageRecipient() { EmailAddress = email });
                                    });
                                }

                                ucdgInbox = new List<MessageRecipient>
                            {
                                new MessageRecipient() { EmailAddress = _config.GetSection("AppSettings:ApplicationEmail").Value }
                            };
                                break;
                            case EnvironmentConstants.Production:
                                {
                                    if (!string.IsNullOrEmpty(applicantEmail))
                                    {
                                        emailList = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = applicantEmail }
                        };
                                    }

                                    if (!string.IsNullOrEmpty(ucdgEmailAdddress))
                                    {
                                        ucdgInbox = new List<MessageRecipient>
                        {
                            new MessageRecipient() { EmailAddress = ucdgEmailAdddress }
                        };
                                    }
                                    break;
                                }
                        }

                        var body = GetReallocationOfFundsApplicantEmailBody(entity);

                        // Use the passed parameter for subject
                        var subject = "Notification regarding UCDP award funding";

                        var msg = new NotificationResourceModel()
                        {
                            MessageBody = body,
                            Subject = subject,
                            Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                            ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                            MessageRecipient = emailList,
                            reminder = reminderValue
                        };

                        if (!UserExistsInMec(entity.Applicant.StaffNumber))
                        {
                            _notificationService.SendAsync(msg);
                        }

                        if (environ.Equals(EnvironmentConstants.Production))
                        {
                            var ucdgInboxmsg = new NotificationResourceModel()
                            {
                                MessageBody = body,
                                Subject = subject,
                                Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                                ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                                MessageRecipient = ucdgInbox,
                                reminder = reminderValue
                            };
                            _notificationService.SendAsync(ucdgInboxmsg);
                        }

                        SaveEmailErrorLog("SendReallocationOfFundsApplicantEmail", $"SUCCESS - Email sent to {applicantEmail}", "");
                    }
                }
            }
            catch (Exception ex)
            {
                SaveEmailErrorLog("SendReallocationOfFundsApplicantEmail", ex.Message, "");
               
            }
        } 

        private string GetReallocationOfFundsApplicantEmailBody(Applications entity)
        {

            var body = "";
            if (entity == null) return body;

            var ApplicationURL = _config.GetSection("AppSettings:ApplicationURL").Value;

            var file = Path.Combine(Environment.CurrentDirectory, @"Template\", "SendReallocationOfFundsApplicantEmail.html");
            if (string.IsNullOrEmpty(file)) return body;
            using (StreamReader reader = new StreamReader(file))
            {
                body = reader.ReadToEnd();
            }
            body = body.Replace("{ApplicantFullName}", (string)(entity.Applicant.FirstName + " " + entity.Applicant.Surname));
            body = body.Replace("{FundingCallName}", entity.FundingCalls.FundingCallName);
            body = body.Replace("{ReferenceNumber}", entity.ReferenceNumber != null ? entity.ReferenceNumber : "");
            body = body.Replace("{ApplicationEndDate}", entity.ApplicationEndDate != null ? entity.ApplicationEndDate.Value.ToShortDateString() : DateTime.Now.ToString(CultureInfo.InvariantCulture));
            body = body.Replace("{ApplicationURL}", (string)ApplicationURL);
            return body;
        }
    }
}


