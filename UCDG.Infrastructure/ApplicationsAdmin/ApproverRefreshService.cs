using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UCDG.Domain.Entities;
using UCDG.Persistence;
using UDCG.Application.Common.Constants;
using UDCG.Application.Feature.ApplicationsAdmin.Interface;
using UDCG.Application.Feature.ApplicationsAdmin.Resources;
using UDCG.Application.Feature.ApplicationsDashboard.Interface;
using UDCG.Application.Feature.ApplicationsDashboard.Resources;
using UDCG.Application.Feature.Roles.Interfaces;
using static System.Net.Mime.MediaTypeNames;

namespace UCDG.Infrastructure.ApplicationsAdmin
{
    public class ApproverRefreshService : IApproverRefreshService
    {
        private readonly UCDGDbContext _ucdg;
        private readonly UserStoreDbContext _userStore;
        private readonly IApproverResolver _resolver;

        private readonly IStaffAd _staffAd;
        public ApproverRefreshService(UCDGDbContext ucdg, UserStoreDbContext userStore, IStaffAd staffAd, IApproverResolver approverResolver)
        {
            _ucdg = ucdg;
            _userStore = userStore;
            _staffAd = staffAd;
            _resolver = approverResolver;
        }

        public async Task<ApproverRefreshResult> RefreshActiveApproverAssignmentsAsync(int actorUserStoreUserId)
        {
            var nowUtc = DateTime.UtcNow;

            // 1) Role owners (single owners) - HRPostNumber is the employee/staff number
            var fundAdminStaffNo = (await GetSingleOwnerStaffNumberByRoleTypeAsync("Fund Administrator"))?.Trim();
            var siaDirectorStaffNo = (await GetSingleOwnerStaffNumberByRoleTypeAsync("SIA Director"))?.Trim();

            // 2) MEC set
            var mecList = await _ucdg.MecMembers.AsNoTracking()
                .Select(m => m.EmployeeNo)
                .Where(x => x != null && x != "")
                .ToListAsync();

            var mecSet = new HashSet<string>(mecList, StringComparer.OrdinalIgnoreCase);

            // 3) Active workflow status texts
            var activeStatusTexts = new[]
            {
        "Returned for Info",
        "Pending Approval",
        "Pending Approval By HOD",
        "Pending Approval by UCDG_VICE_DEAN",
        "Pending Approval by UCDG_Fund_Admin",
        "Pending Approval by UCDG_SIA_Director",

        // DEV / legacy in-flight markers
        "Approved by UCDG_HOD",
        "Approved by UCDG_VICE_DEAN",
        "Approved by UCDG_Fund_Admin",
        "Approved by UCDG_SIA_Director"
    };

            var activeStatusIds = await _ucdg.ApplicationStatus.AsNoTracking()
                .Where(s => s.Status != null && activeStatusTexts.Contains(s.Status))
                .Select(s => s.ApplicationStatusId)
                .ToListAsync();

            if (activeStatusIds.Count == 0)
                return new ApproverRefreshResult();

            // 4) Pull active apps (minimal shape)
            var activeApps = await _ucdg.Applications.AsNoTracking()
                .Where(a => activeStatusIds.Contains(a.ApplicationStatusId))
                .Select(a => new
                {
                    a.Id,
                    a.ReferenceNumber,
                    LegacyApplicantUserId = a.UserId,
                    a.ApplicantUserStoreUserId,
                    a.ApplicationStatusId,
                    a.CurrentApproverStaffNumber
                })
                .ToListAsync();

            if (activeApps.Count == 0)
                return new ApproverRefreshResult();

            var candidates = activeApps;

            // 5) Reference numbers for failures
            var refByAppId = candidates.ToDictionary(x => x.Id, x => x.ReferenceNumber ?? "");

            // 6) Status text map for candidates
            var usedStatusIds = candidates.Select(c => c.ApplicationStatusId).Distinct().ToList();
            var statusTextById = await _ucdg.ApplicationStatus.AsNoTracking()
                .Where(s => usedStatusIds.Contains(s.ApplicationStatusId))
                .Select(s => new { s.ApplicationStatusId, s.Status })
                .ToDictionaryAsync(x => x.ApplicationStatusId, x => x.Status ?? "");

            // 7) Legacy applicants (ONLY to get applicant staff no and fallback fields)
            var legacyApplicantIds = candidates.Select(c => c.LegacyApplicantUserId).Distinct().ToList();

            var legacyApplicants = legacyApplicantIds.Count == 0
                ? new List<LegacyApplicantOrg>()
                : await _ucdg.Users.AsNoTracking()
                    .Where(u => legacyApplicantIds.Contains(u.UserId))
                    .Select(u => new LegacyApplicantOrg
                    {
                        UserId = u.UserId,
                        StaffNumber = u.StaffNumber,
                        HodStaffNumber = u.HODStaffNUmber,
                        ViceDeanStaffNumber = u.ViceDeanStaffNUmber
                    })
                    .ToListAsync();

            var legacyById = legacyApplicants.ToDictionary(x => x.UserId);

            // 8) UserStore applicants (ONLY to get staff no when legacy missing)
            var applicantUserStoreIds = candidates
                .Where(x => x.ApplicantUserStoreUserId.HasValue)
                .Select(x => x.ApplicantUserStoreUserId!.Value)
                .Distinct()
                .ToList();

            var userStoreOrgByUserId = applicantUserStoreIds.Count == 0 ? new Dictionary<int, OracleOrgSnapshot>()
                : await _userStore.Users.AsNoTracking()
                .Where(u => applicantUserStoreIds.Contains(u.UserId))
                .Where(u => u.HRPostNumber != null && u.HRPostNumber.Trim() != "")
                .Select(u => new
                {
                    u.UserId,
                    u.HRPostNumber,
                    u.LineManagerStaffNumber,
                    u.ViceDeanStaffNumber
                })
                .ToDictionaryAsync(
                    x => x.UserId,
                    x => new OracleOrgSnapshot
                    {
                        StaffNo = x.HRPostNumber.Trim(),
                        LineManagerStaffNo = x.LineManagerStaffNumber != null ? x.LineManagerStaffNumber.Trim() : null,
                        ViceDeanStaffNo = x.ViceDeanStaffNumber != null ? x.ViceDeanStaffNumber.Trim() : null
                    });

            // 9) Build applicant staff numbers (must exist to query Oracle)
            var applicantStaffNos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var app in candidates)
            {
                try
                {
                    string? staffNo = null;

                    if (app.ApplicantUserStoreUserId.HasValue && userStoreOrgByUserId.TryGetValue(app.ApplicantUserStoreUserId.Value, out var usStaff))
                    {
                        staffNo = usStaff.StaffNo;
                    }
                    else if (app.LegacyApplicantUserId.HasValue && legacyById.TryGetValue(app.LegacyApplicantUserId.Value, out var legacy))
                    {
                        staffNo = legacy.StaffNumber?.Trim();
                    }

                    if (!string.IsNullOrWhiteSpace(staffNo))
                        applicantStaffNos.Add(staffNo);
                }
                catch (Exception ex)
                {
                    SaveErrorLog("RefreshActiveApproverAssignmentsAsync", $"refresh approver failed: {ex.Message}", app.ReferenceNumber);
                }
            }

            // 10) Oracle org snapshots (PRIMARY source of HOD/VD)
            Dictionary<string, OracleOrgSnapshot> oracleApplicantByStaffNo;
            try
            {
                oracleApplicantByStaffNo = applicantStaffNos.Count == 0
                    ? new Dictionary<string, OracleOrgSnapshot>(StringComparer.OrdinalIgnoreCase)
                    : await _staffAd.GetOrgHierarchyByStaffNumbersAsync(applicantStaffNos);
            }
            catch
            {
                oracleApplicantByStaffNo = new Dictionary<string, OracleOrgSnapshot>(StringComparer.OrdinalIgnoreCase);
            }

            // 11) Oracle org for applicant HODs (needed for: "HOD reports to MEC -> Fund Admin")
            var hodStaffNos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var snap in oracleApplicantByStaffNo.Values)
            {
                var hod = snap.LineManagerStaffNo?.Trim();
                if (!string.IsNullOrWhiteSpace(hod))
                    hodStaffNos.Add(hod);
            }

            Dictionary<string, OracleOrgSnapshot> oracleHodByStaffNo;
            try
            {
                oracleHodByStaffNo = hodStaffNos.Count == 0
                    ? new Dictionary<string, OracleOrgSnapshot>(StringComparer.OrdinalIgnoreCase)
                    : await _staffAd.GetOrgHierarchyByStaffNumbersAsync(hodStaffNos);
            }
            catch
            {
                oracleHodByStaffNo = new Dictionary<string, OracleOrgSnapshot>(StringComparer.OrdinalIgnoreCase);
            }

            // 12) Resolve desired owner per app
            var desiredByAppId = new Dictionary<int, string?>();
            var stageByAppId = new Dictionary<int, AwaitingStage>();

            var allDesiredStaffNos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fundAdminOrSiaDesiredStaffNos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var app in candidates)
            {
                try
                {
                    statusTextById.TryGetValue(app.ApplicationStatusId, out var statusText);
                    statusText ??= "";

                    // Resolve applicant staff number (must exist)
                    string? applicantStaffNo = null;

                    if (app.ApplicantUserStoreUserId.HasValue &&
                        userStoreOrgByUserId.TryGetValue(app.ApplicantUserStoreUserId.Value, out var usStaff))
                    {
                        applicantStaffNo = usStaff?.StaffNo?.Trim();
                    }

                    if (string.IsNullOrWhiteSpace(applicantStaffNo) && app.LegacyApplicantUserId.HasValue &&
                        legacyById.TryGetValue(app.LegacyApplicantUserId.Value, out var legacy))
                    {
                        applicantStaffNo = legacy.StaffNumber?.Trim();
                    }

                    if (string.IsNullOrWhiteSpace(applicantStaffNo))
                    {
                        desiredByAppId[app.Id] = null;
                        stageByAppId[app.Id] = AwaitingStage.Unknown;
                        continue;
                    }

                    // Legacy fallback fields (ONLY if Oracle missing)
                    LegacyApplicantOrg? legacyForResolver = null;

                    if (!app.ApplicantUserStoreUserId.HasValue && app.LegacyApplicantUserId.HasValue)
                        legacyById.TryGetValue(app.LegacyApplicantUserId.Value, out legacyForResolver);

                    legacyForResolver ??= new LegacyApplicantOrg
                    {
                        UserId = app.LegacyApplicantUserId ?? 0,
                        StaffNumber = applicantStaffNo,
                        HodStaffNumber = null,
                        ViceDeanStaffNumber = null
                    };
                    // Oracle snapshots
                    OracleOrgSnapshot? applicantOrg = null;

                    if (app.ApplicantUserStoreUserId.HasValue)
                    {
                        userStoreOrgByUserId.TryGetValue(
                            app.ApplicantUserStoreUserId.Value,
                            out applicantOrg
                        );
                    }

                    oracleApplicantByStaffNo.TryGetValue(applicantStaffNo, out var oracleOrg);

                    applicantOrg = new OracleOrgSnapshot
                    {
                        StaffNo = applicantOrg?.StaffNo ?? oracleOrg?.StaffNo ?? applicantStaffNo,

                        LineManagerStaffNo = applicantOrg?.LineManagerStaffNo ?? oracleOrg?.LineManagerStaffNo,

                        ViceDeanStaffNo = applicantOrg?.ViceDeanStaffNo ?? oracleOrg?.ViceDeanStaffNo
                    };

                    OracleOrgSnapshot? hodOrg = null;
                    var hodNo = applicantOrg?.LineManagerStaffNo?.Trim();
                    if (!string.IsNullOrWhiteSpace(hodNo))
                        oracleHodByStaffNo.TryGetValue(hodNo, out hodOrg);

                    var (desiredStaff, stage) = _resolver.Resolve(
                        statusText,
                        applicantOrg,
                        hodOrg,
                        legacyForResolver,
                        applicantStaffNo,
                        fundAdminStaffNo,
                        siaDirectorStaffNo,
                        mecSet
                    );

                    var desired = desiredStaff?.Trim();
                    desiredByAppId[app.Id] = desired;
                    stageByAppId[app.Id] = stage;

                    if (!string.IsNullOrWhiteSpace(desired))
                    {
                        allDesiredStaffNos.Add(desired);

                        // Validate only role-owner stages against UserStore
                        if (stage == AwaitingStage.FundAdmin || stage == AwaitingStage.SiaDirector)
                            fundAdminOrSiaDesiredStaffNos.Add(desired);
                    }
                }
                catch (Exception ex)
                {
                    SaveErrorLog("RefreshActiveApproverAssignmentsAsync", $"refresh approver failed: {ex.Message}", app.ReferenceNumber);
                }
            }


            // 13) Oracle names (single batch call) - nicer failure display
            var nameByStaffNo = allDesiredStaffNos.Count == 0
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : await _staffAd.GetEmployeeNamesByStaffNumbersAsync(allDesiredStaffNos);

            // 14) Validate ONLY FundAdmin/SIA desired owners exist/active/unlocked in UserStore
            Dictionary<string, (bool IsActive, bool IsLocked)> stateByStaff;

            if (fundAdminOrSiaDesiredStaffNos.Count == 0)
            {
                stateByStaff = new Dictionary<string, (bool IsActive, bool IsLocked)>(StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                var desiredApproverStates = await _userStore.Users.AsNoTracking()
                    .Where(u => u.HRPostNumber != null && fundAdminOrSiaDesiredStaffNos.Contains(u.HRPostNumber))
                    .Select(u => new
                    {
                        StaffNo = u.HRPostNumber!,
                        u.IsActive,
                        u.IsLocked
                    })
                    .ToListAsync();

                stateByStaff = desiredApproverStates
                    .Where(x => !string.IsNullOrWhiteSpace(x.StaffNo))
                    .ToDictionary(
                        x => x.StaffNo.Trim(),
                        x => (x.IsActive, x.IsLocked),
                        StringComparer.OrdinalIgnoreCase
                    );
            }

            // 15) Load entities for update
            var candidateIds = candidates.Select(c => c.Id).ToList();
            var appsToUpdate = await _ucdg.Applications
                .Where(a => candidateIds.Contains(a.Id))
                .ToListAsync();

            int updated = 0, stillStuck = 0;
            var failureCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var failures = new List<ApproverRefreshFailure>();

            foreach (var entity in appsToUpdate)
            {
                var referenceNumber = refByAppId.TryGetValue(entity.Id, out var rn) ? rn : "";

                statusTextById.TryGetValue(entity.ApplicationStatusId, out var statusText);
                statusText ??= "";

                var desired = desiredByAppId.TryGetValue(entity.Id, out var d) ? Norm(d) : "";
                var stage = stageByAppId.TryGetValue(entity.Id, out var stg) ? stg : AwaitingStage.Unknown;

                var desiredName =
                    (!string.IsNullOrWhiteSpace(desired) && nameByStaffNo.TryGetValue(desired, out var nm))
                        ? nm
                        : null;

                string? newOwner = null;

                if (string.IsNullOrWhiteSpace(desired))
                {
                    AddFail(failureCounts, failures, entity.Id, referenceNumber, statusText,
                        "DESIRED_OWNER_NULL", null, null,
                        "Resolver returned null/empty (missing org info, missing role owners, or status not handled).");
                }
                else
                {
                    if (stage == AwaitingStage.FirstLineManager ||
                        stage == AwaitingStage.SecondLineManager ||
                        stage == AwaitingStage.ApplicantAwardDecisionOrInfo ||
                        stage == AwaitingStage.ApplicantReturnedForInfo)
                    {
                        newOwner = desired;
                    }
                    else if (stage == AwaitingStage.FundAdmin || stage == AwaitingStage.SiaDirector)
                    {
                        if (!stateByStaff.TryGetValue(desired, out var st))
                        {
                            AddFail(failureCounts, failures, entity.Id, referenceNumber, statusText,
                                "DESIRED_OWNER_NOT_IN_USERSTORE", desired, desiredName,
                                "Role owner staff no not found in UserStore.Users by HRPostNumber.");
                        }
                        else if (!st.IsActive)
                        {
                            AddFail(failureCounts, failures, entity.Id, referenceNumber, statusText,
                                "DESIRED_OWNER_INACTIVE", desired, desiredName,
                                "UserStore user exists but IsActive=false.");
                        }
                        else if (st.IsLocked)
                        {
                            AddFail(failureCounts, failures, entity.Id, referenceNumber, statusText,
                                "DESIRED_OWNER_LOCKED", desired, desiredName,
                                "UserStore user exists but IsLocked=true.");
                        }
                        else
                        {
                            newOwner = desired;
                        }
                    }
                    else
                    {
                        AddFail(failureCounts, failures, entity.Id, referenceNumber, statusText,
                            "STAGE_UNKNOWN", desired, desiredName,
                            "Resolver stage unknown/not handled.");
                    }
                }

                // IMPORTANT CHANGE:
                // We do NOT clear CurrentApprover when resolver fails (newOwner == null).
                // That would "lose" the last known owner and break oversight/inbox.
                if (!string.IsNullOrWhiteSpace(newOwner) &&
                    !string.Equals(entity.CurrentApproverStaffNumber, newOwner, StringComparison.OrdinalIgnoreCase))
                {
                    entity.CurrentApproverStaffNumber = newOwner;
                    updated++;
                }

                if (string.IsNullOrWhiteSpace(newOwner))
                    stillStuck++;

                entity.LastApproverRefreshDateUtc = nowUtc;
                entity.LastApproverRefreshByUserStoreUserId = actorUserStoreUserId;
            }

            await _ucdg.SaveChangesAsync();

            return new ApproverRefreshResult
            {
                Considered = activeApps.Count,
                Updated = updated,
                StillStuck = stillStuck,
                FailureCounts = failureCounts,
                Failures = failures
            };
        }

        public void SaveErrorLog(string functionality, string applicationError, string parameterValue)
        {
            var errorDetails = new ErrorLogs
            {
                Functionality = functionality,
                ApplicationError = applicationError,
                DateCreated = DateTime.Now,

            };

            _ucdg.ErrorLogs.Add(errorDetails);
            _ucdg.SaveChanges();
        }

        private static string Norm(string? s) => string.IsNullOrWhiteSpace(s) ? "" : s.Trim();

        private static void AddFail(Dictionary<string, int> counts, List<ApproverRefreshFailure> list, int appId, string referenceNumber, string statusText, string reason,
            string? desiredOwnerStaffNumber, string? desiredOwnerName, string? detail, int max = 100)
        {
            counts[reason] = counts.TryGetValue(reason, out var c) ? c + 1 : 1;

            if (list.Count >= max) return;

            list.Add(new ApproverRefreshFailure
            {
                ApplicationId = appId,
                ReferenceNumber = referenceNumber ?? "",
                StatusText = statusText ?? "",
                Reason = reason,
                DesiredOwnerStaffNumber = desiredOwnerStaffNumber,
                DesiredOwnerName = desiredOwnerName ?? (string.IsNullOrWhiteSpace(desiredOwnerStaffNumber) ? null : "Name not found in Oracle"),
                Detail = detail
            });
        }

        private async Task<string> GetSingleOwnerStaffNumberByRoleTypeAsync(string roleType)
        {
            var staffNo = await (
                from ur in _userStore.UserRoles.AsNoTracking()
                join r in _userStore.Roles.AsNoTracking() on ur.RoleId equals r.RoleId
                join u in _userStore.Users.AsNoTracking() on ur.UserId equals u.UserId
                where ur.IsActive
                      && r.IsActive
                      && u.IsActive
                      && !u.IsLocked
                       && !(r.IsTemporary ?? false)
                      && r.RoleType == roleType
                      && !string.IsNullOrWhiteSpace(u.HRPostNumber)
                orderby u.UserId
                select u.HRPostNumber.Trim()
            ).FirstOrDefaultAsync();

            return staffNo;
        }

        public async Task<(string? FundAdminStaffNo, string? SiaDirectorStaffNo)> GetCurrentRoleOwnersAsync()
        {
            var fundAdminStaffNo = (await GetSingleOwnerStaffNumberByRoleTypeAsync("Fund Administrator"))?.Trim();
            var siaDirectorStaffNo = (await GetSingleOwnerStaffNumberByRoleTypeAsync("SIA Director"))?.Trim();

            return (fundAdminStaffNo, siaDirectorStaffNo);
        }

        private static bool MatchesStatus(string status, string statusName, string expected)
        {
            if (string.IsNullOrWhiteSpace(expected))
                return false;

            var normalizedExpected = expected.Trim();

            return
                (!string.IsNullOrWhiteSpace(status) &&
                 status.Trim().Equals(normalizedExpected, StringComparison.CurrentCultureIgnoreCase))
                ||
                (!string.IsNullOrWhiteSpace(statusName) &&
                 statusName.Trim().Equals(normalizedExpected, StringComparison.CurrentCultureIgnoreCase));
        }

        public async Task<bool> RefreshSingleCurrentApproverFromStatusAsync(int applicationId, int actorUserStoreUserId)
        {
            var nowUtc = DateTime.UtcNow;

            var application = await _ucdg.Applications
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == applicationId);

            if (application == null)
                return false;

            var applicationStatus = await _ucdg.ApplicationStatus
                .AsNoTracking()
                .Where(s => s.ApplicationStatusId == application.ApplicationStatusId)
                .Select(s => new
                {
                    s.Status,
                    s.StatusName
                })
                .FirstOrDefaultAsync();

            if (applicationStatus == null)
                return false;

            // Prefer Status first because resolver is built around DB-style workflow text.
            var statusText = !string.IsNullOrWhiteSpace(applicationStatus.Status)
                ? applicationStatus.Status.Trim()
                : applicationStatus.StatusName?.Trim();

            if (string.IsNullOrWhiteSpace(statusText))
                return false;

            string applicantStaffNo = null;
            string hodStaffNo = null;
            string viceDeanStaffNo = null;

            OracleOrgSnapshot applicantOrg = null;
            OracleOrgSnapshot hodOrg = null;

            var legacy = new LegacyApplicantOrg();

            if (application.ApplicantUserStoreUserId.HasValue)
            {
                var applicantUser = await _userStore.Users
                    .AsNoTracking()
                    .Where(u => u.UserId == application.ApplicantUserStoreUserId.Value)
                    .Select(u => new
                    {
                        u.HRPostNumber,
                        u.LineManagerStaffNumber,
                        u.ViceDeanStaffNumber
                    })
                    .FirstOrDefaultAsync();

                if (applicantUser != null)
                {
                    applicantStaffNo = applicantUser.HRPostNumber?.Trim();
                    hodStaffNo = applicantUser.LineManagerStaffNumber?.Trim();
                    viceDeanStaffNo = applicantUser.ViceDeanStaffNumber?.Trim();

                    applicantOrg = new OracleOrgSnapshot
                    {
                        StaffNo = applicantStaffNo,
                        LineManagerStaffNo = hodStaffNo,
                        ViceDeanStaffNo = viceDeanStaffNo
                    };
                }
            }

            else if (application.UserId.HasValue)
            {
                var legacyUser = await _ucdg.Users
                    .AsNoTracking()
                    .Where(u => u.UserId == application.UserId.Value)
                    .Select(u => new
                    {
                        u.StaffNumber
                    })
                    .FirstOrDefaultAsync();

                if (legacyUser != null)
                {
                    applicantStaffNo = legacyUser.StaffNumber?.Trim();

                    legacy = new LegacyApplicantOrg
                    {
                        StaffNumber = applicantStaffNo
                    };
                }
            }

            OracleOrgSnapshot? oracleApplicantOrg = null;

            if (!string.IsNullOrWhiteSpace(applicantStaffNo))
            {
                try
                {
                    var map = await _staffAd.GetOrgHierarchyByStaffNumbersAsync(
                        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                        {     applicantStaffNo
                        });

                    map.TryGetValue(applicantStaffNo, out oracleApplicantOrg);
                }
                catch
                {
                    oracleApplicantOrg = null;
                }
            }

            applicantOrg = new OracleOrgSnapshot
            {
                StaffNo = applicantOrg?.StaffNo ?? oracleApplicantOrg?.StaffNo ?? applicantStaffNo,

                LineManagerStaffNo = applicantOrg?.LineManagerStaffNo ?? oracleApplicantOrg?.LineManagerStaffNo,

                ViceDeanStaffNo = applicantOrg?.ViceDeanStaffNo ?? oracleApplicantOrg?.ViceDeanStaffNo
            };

            hodStaffNo = applicantOrg?.LineManagerStaffNo?.Trim();
            viceDeanStaffNo = applicantOrg?.ViceDeanStaffNo?.Trim();

            // Fetch HOD org snapshot so resolver can determine whether HOD reports to MEC
            if (!string.IsNullOrWhiteSpace(hodStaffNo))
            {
                var hodUser = await _userStore.Users
                    .AsNoTracking()
                    .Where(u => u.HRPostNumber == hodStaffNo)
                    .Select(u => new
                    {
                        u.HRPostNumber,
                        u.LineManagerStaffNumber,
                        u.ViceDeanStaffNumber
                    })
                    .FirstOrDefaultAsync();

                if (hodUser != null)
                {
                    hodOrg = new OracleOrgSnapshot
                    {
                        StaffNo = hodUser.HRPostNumber?.Trim(),
                        LineManagerStaffNo = hodUser.LineManagerStaffNumber?.Trim(),
                        ViceDeanStaffNo = hodUser.ViceDeanStaffNumber?.Trim()
                    };
                }
            }

            var fundAdminStaffNo = await _userStore.UserRoles
                .AsNoTracking()
                .Where(ur => ur.IsActive && ur.Role.RoleType == "Fund Administrator")
                .Select(ur => ur.User.HRPostNumber)
                .FirstOrDefaultAsync();

            fundAdminStaffNo = fundAdminStaffNo?.Trim();

            var siaDirectorStaffNo = await _userStore.UserRoles
                .AsNoTracking()
                .Where(ur => ur.IsActive && ur.Role.RoleType == "SIA Director")
                .Select(ur => ur.User.HRPostNumber)
                .FirstOrDefaultAsync();

            siaDirectorStaffNo = siaDirectorStaffNo?.Trim();

            var mecStaffNumbers = await _ucdg.MecMembers.AsNoTracking()
         .Select(m => m.EmployeeNo)
         .Where(x => x != null && x != "")
         .ToListAsync();

            var mecSet = new HashSet<string>(mecStaffNumbers, StringComparer.OrdinalIgnoreCase);

            var resolution = _resolver.Resolve(
                statusText,
                applicantOrg,
                hodOrg,
                legacy,
                applicantStaffNo,
                fundAdminStaffNo,
                siaDirectorStaffNo,
                mecSet);

            if (resolution == null || string.IsNullOrWhiteSpace(resolution.StaffNumber))
                return false;

            var trackedApplication = await _ucdg.Applications
                .FirstOrDefaultAsync(a => a.Id == applicationId);

            if (trackedApplication == null)
                return false;

            trackedApplication.CurrentApproverStaffNumber = resolution.StaffNumber.Trim();
            trackedApplication.LastApproverRefreshDateUtc = nowUtc;
            trackedApplication.LastApproverRefreshByUserStoreUserId = actorUserStoreUserId;

            await _ucdg.SaveChangesAsync();
            return true;
        }

    }
}
