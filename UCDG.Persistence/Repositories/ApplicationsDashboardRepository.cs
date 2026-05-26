using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UCDG.Domain.Entities;
using UCDG.Persistence;
using UCDG.Persistence.Enums;
using UDCG.Application.Feature.ApplicationsAdmin.Resources;
using UDCG.Application.Feature.ApplicationsDashboard.Interface;
using UDCG.Application.Feature.ApplicationsDashboard.Resources;
using UDCG.Application.Feature.Roles.Interfaces;

public class ApplicationsDashboardRepository : IApplicationsDashboardRepository
{
    private readonly UCDGDbContext _ucdg;
    private readonly UserStoreDbContext _userStore;
    private readonly IApproverResolver _resolver;
    private readonly IStaffAd _staffAd;


    public ApplicationsDashboardRepository(UCDGDbContext ucdg, UserStoreDbContext userStore, IApproverResolver resolver, IStaffAd staffAd)
    {
        _ucdg = ucdg;
        _userStore = userStore;
        _resolver = resolver;
        _staffAd = staffAd;
    }


    public async Task<DashboardCapsDto> GetDashboardCapsAsync(int userStoreUserId, string staffNumber, bool isFundAdmin, bool isSiaDirector)
    {
        staffNumber = (staffNumber ?? "").Trim();

        var hasTempAssignments = await _userStore.TemporaryUserRoles.AnyAsync(t => t.UserId == userStoreUserId && t.IsActive);

        var hasInbox = hasTempAssignments || await _ucdg.Applications.AnyAsync(a =>
            a.ReferenceNumber != null &&
            a.CurrentApproverStaffNumber != null &&
            a.CurrentApproverStaffNumber.Trim() == staffNumber);

        var processedActionTypes = new[] { "Approved", "Declined", "Returned", "Routed" };

        var hasProcessedTeamHistory = await _ucdg.ApplicationActions.AnyAsync(x =>
            x.ApplicantLineManagerStaffNumberAtAction == staffNumber &&
            processedActionTypes.Contains(x.ActionType));

        var hasUserStoreTeam = await _userStore.Users.AnyAsync(u =>
            u.HRPostNumber != null &&
            u.HRPostNumber.Trim() != "" &&
            (
                (u.LineManagerStaffNumber != null && u.LineManagerStaffNumber.Trim() == staffNumber) ||
                (u.ViceDeanStaffNumber != null && u.ViceDeanStaffNumber.Trim() == staffNumber)
            ));

        var hasLegacyTeam = await _ucdg.Users.AnyAsync(u =>
            u.HODStaffNUmber == staffNumber ||
            u.ViceDeanStaffNUmber == staffNumber);

        var hasTeam = hasProcessedTeamHistory || hasUserStoreTeam || hasLegacyTeam;

        var isApproverOnly = isFundAdmin || isSiaDirector;

        var isPermanentApprover = isApproverOnly || hasUserStoreTeam || hasLegacyTeam;

        var canApply = !isApproverOnly;

        // Show "Needs My Attention"
        var showApproverTabs = isPermanentApprover || hasTempAssignments;

        // Show "History"
        var showHistoryTab = isPermanentApprover || hasTeam;

        return new DashboardCapsDto
        {
            HasInbox = hasInbox,
            HasTempAssignments = hasTempAssignments,
            HasTeamHistory = showHistoryTab,
            ShowApproverTabs = showApproverTabs,
            CanApply = canApply
        };
    }

    public async Task<List<ApplicationRowDto>> GetMyApplicationsAsync(string staffNumber, int? userStoreUserId)
    {
        staffNumber = (staffNumber ?? "").Trim();

        IQueryable<Applications> qNew = _ucdg.Applications.AsNoTracking().Where(a => false);

        var legacyUserId = await _ucdg.Users.AsNoTracking()
            .Where(u => u.StaffNumber != null && u.StaffNumber.Trim() == staffNumber)
            .Select(u => (int?)u.UserId)
            .FirstOrDefaultAsync();

        // NEW world: ApplicantUserStoreUserId match
        if (userStoreUserId.HasValue)
        {
            qNew = _ucdg.Applications.AsNoTracking()
                .Where(a => a.ApplicantUserStoreUserId == userStoreUserId.Value);
        }

        // LEGACY: rows still linked through old Users table
        var qLegacy =
            from a in _ucdg.Applications.AsNoTracking()
            join u in _ucdg.Users.AsNoTracking() on a.UserId equals u.UserId
            where a.ApplicantUserStoreUserId == null
                  && u.StaffNumber != null
                  && u.StaffNumber.Trim() == staffNumber
            select a;

        var rows = await qNew
            .Union(qLegacy)
            .OrderByDescending(a => a.Id)
            .Select(ToRowDtoProjection())
            .ToListAsync();

        await AddProjectsAsync(rows);
        await AddDocCountsAsync(rows);
        await AddSignOffsAsync(rows, userStoreUserId, legacyUserId);
        await AddProgressReportInfoAsync(rows);
        await AddOutstandingPreviousReportBlockAsync(rows, staffNumber, userStoreUserId);
        await EnrichAwaitingAsync(rows);

        return rows;
    }

    private static bool IsApproverInboxStage(string? statusText)
    {
        var status = (statusText ?? "").Trim();

        return status.Equals("Pending Approval", StringComparison.OrdinalIgnoreCase) ||
               status.Equals("Pending Approval By HOD", StringComparison.OrdinalIgnoreCase) ||
               status.Equals("Pending Approval by UCDG_VICE_DEAN", StringComparison.OrdinalIgnoreCase) ||
               status.Equals("Pending Approval by UCDG_Fund_Admin", StringComparison.OrdinalIgnoreCase) ||
               status.Equals("Pending Approval by UCDG_SIA_Director", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<List<ApplicationRowDto>> GetInboxAsync(string staffNumber, int? userStoreUserId)
    {
        staffNumber = (staffNumber ?? "").Trim();

        var activeFundingCallIds = await (
            from fc in _ucdg.FundingCalls.AsNoTracking()
            join fcp in _ucdg.FundingCallsProjects.AsNoTracking()
                on fc.Id equals fcp.FundingCallsId
            join p in _ucdg.Projects.AsNoTracking()
                on fcp.ProjectsId equals p.Id
            join pc in _ucdg.ProjectCycles.AsNoTracking()
                on p.ProjectCycles.Id equals pc.Id
            where pc.IsActive
                  && (fc.FundingCallStatus.FundingCallStatusId == 1 || fc.FundingCallStatus.FundingCallStatusId == 2)
            select fc.Id
        ).Distinct().ToListAsync();

        if (activeFundingCallIds.Count == 0)
            return new List<ApplicationRowDto>();

        var activeFundingCallIdSet = activeFundingCallIds.ToHashSet();

        // 0) Temp assignments for THIS logged-in user (acting approver)
        var tempAppIds = new List<int>();
        if (userStoreUserId != null)
        {
            tempAppIds = await _userStore.TemporaryUserRoles.AsNoTracking()
                .Where(t => t.IsActive && t.UserId == userStoreUserId)
                .Select(t => t.ApplicationId)
                .ToListAsync();
        }

        var tempSet = new HashSet<int>(tempAppIds);

        // 1) Candidate workflow statuses
        var inboxCandidateStatusTexts = new[]
        {
        "Pending Approval",
        "Pending Approval By HOD",
        "Pending Approval by UCDG_VICE_DEAN",
        "Pending Approval by UCDG_Fund_Admin",
        "Pending Approval by UCDG_SIA_Director"
    };

        var excludedStatusIds = await GetExcludedManagerStatusIdsAsync();

        var inboxCandidateStatusIds = await _ucdg.ApplicationStatus.AsNoTracking()
            .Where(s => s.Status != null && inboxCandidateStatusTexts.Contains(s.Status))
            .Select(s => s.ApplicationStatusId)
            .ToListAsync();

        if (inboxCandidateStatusIds.Count == 0 && tempAppIds.Count == 0)
            return new List<ApplicationRowDto>();

        // 2) Pull minimal candidate info - current cycle only
        var candidates = await _ucdg.Applications.AsNoTracking()
            .Where(a =>
                a.ReferenceNumber != null &&
                a.FundingCallsId != 0 &&
                activeFundingCallIdSet.Contains(a.FundingCallsId) &&
                !excludedStatusIds.Contains(a.ApplicationStatus.ApplicationStatusId) &&
                (inboxCandidateStatusIds.Contains(a.ApplicationStatus.ApplicationStatusId) || tempSet.Contains(a.Id))
            )
            .Select(a => new
            {
                a.Id,
                a.UserId,
                a.FundingCallsId,
                StatusText = a.ApplicationStatus.Status,
                a.CurrentApproverStaffNumber
            })
            .ToListAsync();

        if (candidates.Count == 0)
            return new List<ApplicationRowDto>();

        var candidateIds = candidates.Select(c => c.Id).ToList();

        // 3) Temp assignments for ALL candidate apps
        var tempAssignments = await _userStore.TemporaryUserRoles.AsNoTracking()
            .Where(t => t.IsActive && candidateIds.Contains(t.ApplicationId))
            .Select(t => new { t.ApplicationId, t.UserId })
            .ToListAsync();

        var tempUserIds = tempAssignments
            .Select(x => x.UserId)
            .Distinct()
            .ToList();

        var staffNoByTempUserId = tempUserIds.Count == 0
            ? new Dictionary<int, string>()
            : await _userStore.Users.AsNoTracking()
                .Where(u => tempUserIds.Contains(u.UserId))
                .Where(u => u.HRPostNumber != null && u.HRPostNumber.Trim() != "")
                .Select(u => new
                {
                    u.UserId,
                    StaffNo = u.HRPostNumber!
                })
                .ToDictionaryAsync(x => x.UserId, x => x.StaffNo.Trim());

        var tempStaffNosByAppId = tempAssignments
            .GroupBy(x => x.ApplicationId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => staffNoByTempUserId.TryGetValue(x.UserId, out var s) ? s : null)
                      .Where(s => !string.IsNullOrWhiteSpace(s))
                      .Distinct(StringComparer.OrdinalIgnoreCase)
                      .ToList()
            );

        // 4) Determine attention ids
        var attentionIds = new HashSet<int>();

        foreach (var c in candidates)
        {
            var isActionableStage = IsApproverInboxStage(c.StatusText);

            if (!isActionableStage)
                continue;

            if (tempSet.Contains(c.Id))
            {
                attentionIds.Add(c.Id);
                continue;
            }

            var currentOwner = (c.CurrentApproverStaffNumber ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(currentOwner) &&
                currentOwner.Equals(staffNumber, StringComparison.OrdinalIgnoreCase))
            {
                attentionIds.Add(c.Id);
            }
        }

        if (attentionIds.Count == 0)
            return new List<ApplicationRowDto>();

        // 5) Fetch final rows - current cycle only
        var rows = await _ucdg.Applications.AsNoTracking()
            .Where(a => attentionIds.Contains(a.Id))
            .Where(a => a.FundingCallsId != 0 && activeFundingCallIdSet.Contains(a.FundingCallsId))
            .OrderBy(a => a.ApplicationEndDate)
            .Select(ToRowDtoProjection())
            .ToListAsync();

        if (rows.Count == 0)
            return rows;

        await AddProjectsAsync(rows);

        // 6) Enrich rows with temporary approver display
        var tempNamesNeeded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var r in rows)
        {
            if (tempStaffNosByAppId.TryGetValue(r.Id, out var tempStaffNos) && tempStaffNos.Count > 0)
            {
                r.HasTemporaryApprover = true;
                r.IsTemporaryApproverForThis = tempSet.Contains(r.Id);
                r.TemporaryApproverStaffNumber = tempStaffNos[0];

                tempNamesNeeded.Add(tempStaffNos[0]);
            }
        }

        var tempServiceUp = true;
        Dictionary<string, string> tempNameByStaffNo;

        try
        {
            tempNameByStaffNo = tempNamesNeeded.Count == 0
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : await _staffAd.GetEmployeeNamesByStaffNumbersAsync(tempNamesNeeded);
        }
        catch
        {
            tempServiceUp = false;
            tempNameByStaffNo = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        foreach (var r in rows)
        {
            if (!r.HasTemporaryApprover)
                continue;

            var s = r.TemporaryApproverStaffNumber?.Trim();
            if (!string.IsNullOrWhiteSpace(s) && tempNameByStaffNo.TryGetValue(s, out var nm))
                r.TemporaryApproverName = nm;

            if (r.IsTemporaryApproverForThis)
            {
                r.TemporaryApproverDisplay = "You are the temporary approver";
            }
            else
            {
                if (!tempServiceUp || string.IsNullOrWhiteSpace(r.TemporaryApproverName))
                {
                    r.TemporaryApproverStaffNumber = null;
                    r.TemporaryApproverDisplay = "Temporary approver assigned";
                }
                else
                {
                    r.TemporaryApproverDisplay = $"Temporary approver assigned: {r.TemporaryApproverName}";
                }
            }
        }

        var legacyUserId = await _ucdg.Users.AsNoTracking()
            .Where(u => u.StaffNumber != null && u.StaffNumber.Trim() == staffNumber)
            .Select(u => (int?)u.UserId)
            .FirstOrDefaultAsync();

        await AddDocCountsAsync(rows);
        await AddSignOffsAsync(rows, userStoreUserId, legacyUserId);
        await AddProgressReportInfoAsync(rows);
        await EnrichAwaitingAsync(rows);

        return rows;
    }

    public async Task<List<ApplicationRowDto>> GetMyTeamAsync(string staffNumber, bool canViewAllApplications, bool isSiaDirector)
    {
        staffNumber = (staffNumber ?? "").Trim();

        // 0) Status text -> id map (env safe, no hard-coded IDs)
        var statusPairs = await _ucdg.ApplicationStatus.AsNoTracking()
            .Where(s => s.Status != null && s.Status.Trim() != "")
            .Select(s => new { Text = s.Status!.Trim(), s.ApplicationStatusId })
            .ToListAsync();

        var statusIdByText = statusPairs.ToDictionary(x => x.Text, x => x.ApplicationStatusId, StringComparer.OrdinalIgnoreCase);

        HashSet<int> Map(params string[] statuses)
        {
            var set = new HashSet<int>();
            foreach (var st in statuses)
            {
                if (statusIdByText.TryGetValue(st, out var id))
                    set.Add(id);
            }
            return set;
        }

        // Drafts
        var excludedStatusIds = Map("Incomplete");

        // “Needs action” (your UI can hide these when showing History)
        var needsActionStatusIds = Map(
            "Pending Approval",
            "Pending Approval By HOD",
            "Pending Approval by UCDG_VICE_DEAN",
            "Pending Approval by UCDG_Fund_Admin",
            "Pending Approval by UCDG_SIA_Director",
            "Returned for Info" // optional: include/exclude depending on your meaning of "needs action"
        );

        // SIA lane / outcomes (SIA wants both current + historical touched)
        var siaLaneStatusIds = Map(
            "Pending Approval by UCDG_SIA_Director",
            "Approved by UCDG_Fund_Admin",
            "Approved by UCDG_SIA_Director",
            "Award Letter Accepted",
            "Award Letter Declined"
        );

        // 1) Fund Admin "all applications"
        if (canViewAllApplications)
        {
            var all = await _ucdg.Applications.AsNoTracking()
                .Where(a =>
                    a.ReferenceNumber != null &&
                    !excludedStatusIds.Contains(a.ApplicationStatusId))
                .OrderByDescending(a => a.ReferenceNumber)
                .Select(ToRowDtoProjection())
                .ToListAsync();

            // Flags not meaningful for FA "all"
            foreach (var r in all)
            {
                r.IsInMyCurrentTeam = false;
                r.IsActionedByMe = false;
                r.IsInSiaLaneHistory = false;
            }

            await AddProjectsAsync(all);
            await EnrichAwaitingAsync(all);
            return all;
        }

        // 2) Actioned-by-me app ids (old HOD keeps these forever)
        var processedActionTypes = new[] { "Approved", "Declined", "Returned", "Routed" };

        var actionedByMeIds = await _ucdg.ApplicationActions.AsNoTracking()
            .Where(x =>
                processedActionTypes.Contains(x.ActionType) &&
                (
                    (x.ActorStaffNumber != null && x.ActorStaffNumber.Trim() == staffNumber) ||
                    (x.ActingForStaffNumber != null && x.ActingForStaffNumber.Trim() == staffNumber) ||
                    (x.ApplicantLineManagerStaffNumberAtAction != null && x.ApplicantLineManagerStaffNumberAtAction.Trim() == staffNumber)
                ))
            .Select(x => x.ApplicationId)
            .Distinct()
            .ToListAsync();

        var actionedByMeSet = actionedByMeIds.ToHashSet();

        // 3) Current team app ids (new HOD sees their current team)
        var (teamUserStoreIds, teamStaffSet) = await GetMyTeamKeysAsync(staffNumber);

        IQueryable<Applications> qTeamNew = _ucdg.Applications.AsNoTracking().Where(a => false);
        if (teamUserStoreIds.Count > 0)
        {
            qTeamNew = _ucdg.Applications.AsNoTracking()
                .Where(a =>
                    a.ReferenceNumber != null &&
                    a.ApplicantUserStoreUserId != null &&
                    teamUserStoreIds.Contains(a.ApplicantUserStoreUserId.Value));
        }

        var qTeamLegacy =
            from a in _ucdg.Applications.AsNoTracking()
            join u in _ucdg.Users.AsNoTracking() on a.UserId equals u.UserId
            where a.ReferenceNumber != null
                  && a.ApplicantUserStoreUserId == null
                  && u.StaffNumber != null
                  && teamStaffSet.Contains(u.StaffNumber.Trim())
            select a;

        var qCurrentTeamApps = qTeamNew.Union(qTeamLegacy);

        var currentTeamIds = await qCurrentTeamApps
            .Where(a => !excludedStatusIds.Contains(a.ApplicationStatusId))
            .Select(a => a.Id)
            .Distinct()
            .ToListAsync();

        var currentTeamIdSet = currentTeamIds.ToHashSet();

        // 4) SIA historical “touched lane” app ids (previous directors too)
        HashSet<int> siaTouchedSet = new HashSet<int>();
        HashSet<int> siaCurrentStatusSet = new HashSet<int>();
        HashSet<int> siaRfiCommentSet = new HashSet<int>();

        if (isSiaDirector)
        {
            // a) Anything currently in SIA lane/outcomes by status
            if (siaLaneStatusIds.Count > 0)
            {
                var ids = await _ucdg.Applications.AsNoTracking()
                    .Where(a =>
                        a.ReferenceNumber != null &&
                        !excludedStatusIds.Contains(a.ApplicationStatusId) &&
                        siaLaneStatusIds.Contains(a.ApplicationStatusId))
                    .Select(a => a.Id)
                    .Distinct()
                    .ToListAsync();

                siaCurrentStatusSet = ids.ToHashSet();
            }

            // b) Anything that ever transitioned through SIA statuses
            if (siaLaneStatusIds.Count > 0)
            {
                var touched = await _ucdg.ApplicationActions.AsNoTracking()
                    .Where(act =>
                        (act.FromStatusId != null && siaLaneStatusIds.Contains(act.FromStatusId.Value)) ||
                        (act.ToStatusId != null && siaLaneStatusIds.Contains(act.ToStatusId.Value))
                    )
                    .Select(act => act.ApplicationId)
                    .Distinct()
                    .ToListAsync();

                siaTouchedSet = touched.ToHashSet();
            }
            // c) Apps currently in RFI that were commented on by this SIA director
            if (statusIdByText.TryGetValue("Returned for Info", out var rfiStatusId))
            {
                var siaStaffNo = staffNumber;

                // Step 1: resolve matching userstore ids separately
                var matchingUserStoreIds = await _userStore.Users.AsNoTracking()
                    .Where(u => u.HRPostNumber != null && u.HRPostNumber.Trim() == siaStaffNo)
                    .Select(u => u.UserId)
                    .ToListAsync();

                // Step 2: query UCDG only
                var siaRfiIds = await (
                    from a in _ucdg.Applications.AsNoTracking()
                    join c in _ucdg.Comments.AsNoTracking() on a.Id equals c.ApplicationsId
                    join lu in _ucdg.Users.AsNoTracking()
                        on c.UserId equals lu.UserId into legacyUsers
                    from lu in legacyUsers.DefaultIfEmpty()
                    where a.ReferenceNumber != null
                          && !excludedStatusIds.Contains(a.ApplicationStatusId)
                          && a.ApplicationStatusId == rfiStatusId
                          && c.Comment != null
                          && c.Comment.Trim() != ""
                          && (
                                (lu != null && lu.StaffNumber != null && lu.StaffNumber.Trim() == siaStaffNo)
                                || (c.UserStoreUserId != null && matchingUserStoreIds.Contains(c.UserStoreUserId.Value))
                             )
                    select a.Id
                )
                .Distinct()
                .ToListAsync();

                siaRfiCommentSet = siaRfiIds.ToHashSet();
            }
        }

        // 5) SUPerset ids (single fetch)
        var supersetIds = new HashSet<int>();

        foreach (var id in currentTeamIdSet) supersetIds.Add(id);
        foreach (var id in actionedByMeSet) supersetIds.Add(id);

        if (isSiaDirector)
        {
            foreach (var id in siaCurrentStatusSet) supersetIds.Add(id);
            foreach (var id in siaTouchedSet) supersetIds.Add(id);
            foreach (var id in siaRfiCommentSet) supersetIds.Add(id);
        }

        if (supersetIds.Count == 0)
            return new List<ApplicationRowDto>();

        // 6) Fetch rows once
        var rows = await _ucdg.Applications.AsNoTracking()
            .Where(a => supersetIds.Contains(a.Id))
            .Where(a => a.ReferenceNumber != null)
            .Where(a => !excludedStatusIds.Contains(a.ApplicationStatusId))
            .OrderByDescending(a => a.ReferenceNumber)
            .Select(ToRowDtoProjection())
            .ToListAsync();

        // 7) Enrich flags (frontend dropdown uses these)
        foreach (var r in rows)
        {
            r.IsInMyCurrentTeam = currentTeamIdSet.Contains(r.Id);
            r.IsActionedByMe = actionedByMeSet.Contains(r.Id);

            // SIA history flag = current SIA lane/outcome OR RFI'd by SIA
            r.IsInSiaLaneHistory = isSiaDirector &&
                (
                    siaCurrentStatusSet.Contains(r.Id) ||
                    siaTouchedSet.Contains(r.Id) ||
                    siaRfiCommentSet.Contains(r.Id)
                );
        }

        await AddProjectsAsync(rows);
        await AddProgressReportInfoAsync(rows);
        await EnrichAwaitingAsync(rows);
        return rows;
    }



    private async Task<(List<int> TeamUserStoreIds, HashSet<string> TeamStaffNos)> GetMyTeamKeysAsync(string staffNumber)
    {
        var mgr = (staffNumber ?? "").Trim();

        // 1) UserStore team (best source when rows exist)
        var usTeam = await _userStore.Users
            .Where(u =>
                u.HRPostNumber != null && u.HRPostNumber.Trim() != "" &&
                (
                    (u.LineManagerStaffNumber != null && u.LineManagerStaffNumber.Trim() == mgr) ||
                    (u.ViceDeanStaffNumber != null && u.ViceDeanStaffNumber.Trim() == mgr)
                ))
            .Select(u => new { u.UserId, StaffNo = u.HRPostNumber })
            .ToListAsync();

        var teamUserStoreIds = usTeam.Select(x => x.UserId).Distinct().ToList();

        var teamStaffNos = new HashSet<string>(
            usTeam.Select(x => x.StaffNo!.Trim()).Where(x => x != ""),
            StringComparer.OrdinalIgnoreCase
        );

        // 2) Legacy fallback team (covers people not yet in UserStore)
        // NOTE: legacy org might be stale, but it’s better than "missing people completely".
        var legacyTeamStaffNos = await _ucdg.Users
            .Where(u =>
                u.StaffNumber != null && u.StaffNumber.Trim() != "" &&
                (u.HODStaffNUmber == mgr || u.ViceDeanStaffNUmber == mgr))
            .Select(u => u.StaffNumber)
            .ToListAsync();

        foreach (var s in legacyTeamStaffNos)
        {
            var sn = s?.Trim();
            if (!string.IsNullOrWhiteSpace(sn))
                teamStaffNos.Add(sn);
        }

        return (teamUserStoreIds, teamStaffNos);
    }

    private async Task<List<int>> GetExcludedManagerStatusIdsAsync()
    {
        var excludedTexts = new[]
        {
            "Incomplete",
            "NULL" // only if you literally have Status="NULL" rows used by apps
        };

        return await _ucdg.ApplicationStatus
            .Where(s => s.Status != null && excludedTexts.Contains(s.Status))
            .Select(s => s.ApplicationStatusId)
            .ToListAsync();
    }


    private static Expression<Func<Applications, ApplicationRowDto>> ToRowDtoProjection() =>
    a => new ApplicationRowDto
    {
        Id = a.Id,
        ReferenceNumber = a.ReferenceNumber,
        FundingCallName = a.FundingCalls.FundingCallName,
        FundingCallId = a.FundingCallsId,
        FundingEndDate = a.FundingEndDate,
        DHETRequestedAmount = a.DHETFundsRequested,
        DHETApprovedAmount = a.ApprovedAmount,
        SubmittedBy = a.Username,
        SubmittedDate = a.SubmittedDate,
        StatusId = a.ApplicationStatus.ApplicationStatusId,
        StatusText = a.ApplicationStatus.Status,
        EndDate = a.ApplicationEndDate,
        CurrentApproverStaffNumber = a.CurrentApproverStaffNumber,
        ApplicantUserStoreUserId = a.ApplicantUserStoreUserId,
        LegacyApplicantUserId = a.UserId,
        UserId = a.ApplicantUserStoreUserId ?? a.UserId,
        Project = ""

    };
    private async Task AddProjectsAsync(List<ApplicationRowDto> rows)
    {
        if (rows == null || rows.Count == 0) return;

        var appIds = rows.Select(r => r.Id).Distinct().ToList();
        if (appIds.Count == 0) return;

        var projectPairs = await (
            from ap in _ucdg.ApplicationsProjects.AsNoTracking()
            join p in _ucdg.Projects.AsNoTracking() on ap.ProjectsId equals p.Id
            where appIds.Contains(ap.ApplicationsId)
            select new { ap.ApplicationsId, ProjectName = p.ProjectName }
        ).ToListAsync();

        var projMap = projectPairs
            .Where(x => !string.IsNullOrWhiteSpace(x.ProjectName))
            .GroupBy(x => x.ApplicationsId)
            .ToDictionary(
                g => g.Key,
                g => string.Join("<br/>",
                    g.Select(x => x.ProjectName!.Trim())
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(n => n))
            );

        foreach (var r in rows)
            r.Project = projMap.TryGetValue(r.Id, out var html) ? html : "";
    }

    private async Task EnrichAwaitingAsync(List<ApplicationRowDto> rows)
    {
        if (rows == null || rows.Count == 0) return;

        static AwaitingStage MapStage(string? statusText)
        {
            var status = (statusText ?? "").Trim();

            if (status.Equals("Returned for Info", StringComparison.OrdinalIgnoreCase))
                return AwaitingStage.ApplicantReturnedForInfo;

            if (status.Equals("Approved by UCDG_SIA_Director", StringComparison.OrdinalIgnoreCase))
                return AwaitingStage.ApplicantAwardDecisionOrInfo;

            if (status.Equals("Pending Approval", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Pending Approval By HOD", StringComparison.OrdinalIgnoreCase))
                return AwaitingStage.FirstLineManager;

            if (status.Equals("Approved by UCDG_HOD", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Pending Approval by UCDG_VICE_DEAN", StringComparison.OrdinalIgnoreCase))
                return AwaitingStage.SecondLineManager;

            if (status.Equals("Approved by UCDG_VICE_DEAN", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Pending Approval by UCDG_Fund_Admin", StringComparison.OrdinalIgnoreCase))
                return AwaitingStage.FundAdmin;

            if (status.Equals("Approved by UCDG_Fund_Admin", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Pending Approval by UCDG_SIA_Director", StringComparison.OrdinalIgnoreCase))
                return AwaitingStage.SiaDirector;

            return AwaitingStage.Unknown;
        }

        var staffNosToName = rows
            .Select(r => r.CurrentApproverStaffNumber?.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var staffServiceUp = true;
        Dictionary<string, string> nameByStaffNo;

        try
        {
            nameByStaffNo = staffNosToName.Count == 0
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : await _staffAd.GetEmployeeNamesByStaffNumbersAsync(staffNosToName);

            var missingStaffNos = staffNosToName
                .Where(s => !nameByStaffNo.ContainsKey(s)).ToList();

            if (missingStaffNos.Any())
            {
                var userStoreNames = await _userStore.Users.AsNoTracking()
                    .Where(u => u.HRPostNumber != null && missingStaffNos.Contains(u.HRPostNumber.Trim()))
                    .Select(u => new
                    {
                        StaffNo = u.HRPostNumber.Trim(),
                        Name = ((u.Name ?? "") + " " + (u.Surname ?? "")).Trim()
                    })
                    .ToListAsync();

                foreach (var u in userStoreNames)
                {
                    if (!string.IsNullOrWhiteSpace(u.Name))
                        nameByStaffNo[u.StaffNo] = u.Name;
                }
            }
        }
        catch
        {
            staffServiceUp = false;
            nameByStaffNo = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        foreach (var r in rows)
        {
            var statusText = (r.StatusText ?? "").Trim();
            var stage = MapStage(statusText);

            if (stage == AwaitingStage.Unknown)
            {
                r.AwaitingStage = null;
                r.AwaitingStaffNumber = null;
                r.AwaitingName = null;
                r.AwaitingDisplay = statusText;
                continue;
            }

            if (stage == AwaitingStage.ApplicantReturnedForInfo ||
                stage == AwaitingStage.ApplicantAwardDecisionOrInfo)
            {
                r.AwaitingStage = stage.ToString();
                r.AwaitingStaffNumber = null;
                r.AwaitingName = null;

                if (stage == AwaitingStage.ApplicantReturnedForInfo)
                    r.AwaitingDisplay = "Awaiting applicant (Returned for info)";
                else
                    r.AwaitingDisplay = "Awaiting applicant (Award letter decision)";

                continue;
            }

            var staffNo = r.CurrentApproverStaffNumber?.Trim();
            r.AwaitingStage = stage.ToString();

            if (string.IsNullOrWhiteSpace(staffNo))
            {
                var stageLabelNoOwner = StageLabel(stage);
                r.AwaitingStaffNumber = null;
                r.AwaitingName = null;
                r.AwaitingDisplay = string.IsNullOrWhiteSpace(stageLabelNoOwner)
                    ? "Awaiting approver"
                    : $"Awaiting {stageLabelNoOwner}";
                continue;
            }

            r.AwaitingStaffNumber = staffNo;
            r.AwaitingName = nameByStaffNo.TryGetValue(staffNo, out var nm) ? nm : null;

            var stageLabel = StageLabel(stage);
            var hasName = !string.IsNullOrWhiteSpace(r.AwaitingName);
            var hideStaffNo = !staffServiceUp || !hasName;

            if (hideStaffNo)
            {
                r.AwaitingStaffNumber = null;
                r.AwaitingDisplay = string.IsNullOrWhiteSpace(stageLabel)
                    ? "Awaiting approver"
                    : $"Awaiting {stageLabel}";
            }
            else
            {
                r.AwaitingDisplay = string.IsNullOrWhiteSpace(stageLabel)
                    ? $"Awaiting {r.AwaitingName}"
                    : $"Awaiting {r.AwaitingName} ({stageLabel})";
            }
        }
    }

    private static string StageLabel(AwaitingStage stage) => stage switch
    {
        AwaitingStage.FirstLineManager => "First line manager",
        AwaitingStage.SecondLineManager => "Second line manager",
        AwaitingStage.FundAdmin => "Fund Administrator",
        AwaitingStage.SiaDirector => "SIA Director",
        AwaitingStage.ApplicantReturnedForInfo => "Applicant",
        AwaitingStage.ApplicantAwardDecisionOrInfo => "Applicant",
        _ => ""
    };

    private async Task AddDocCountsAsync(List<ApplicationRowDto> rows)
    {
        if (rows == null || rows.Count == 0) return;

        var appIds = rows.Select(r => r.Id).Distinct().ToList();

        var counts = await _ucdg.Documents.AsNoTracking()
            .Where(d => appIds.Contains(d.ApplicationsId))
            .GroupBy(d => d.ApplicationsId)
            .Select(g => new { AppId = g.Key, Cnt = g.Count() })
            .ToDictionaryAsync(x => x.AppId, x => x.Cnt);

        foreach (var r in rows)
            r.NumberOfDocuments = counts.TryGetValue(r.Id, out var c) ? c : 0;
    }

    private async Task AddSignOffsAsync(List<ApplicationRowDto> rows, int? userStoreUserId, int? legacyUserId)
    {
        if (rows == null || rows.Count == 0) return;

        var appIds = rows.Select(r => r.Id).Distinct().ToList();

        var query = _ucdg.DocumentSignOffs.AsNoTracking()
            .Where(x => appIds.Contains(x.ApplicationsId));

        // ✅ Union/OR semantics: match either new user OR legacy user
        if (userStoreUserId.HasValue && legacyUserId.HasValue)
        {
            query = query.Where(x =>
                x.UserId == legacyUserId.Value
                || x.UserStoreUserId == userStoreUserId.Value
            );
        }
        else if (legacyUserId.HasValue)
        {
            query = query.Where(x => x.UserId == legacyUserId.Value);
        }
        else if (userStoreUserId.HasValue)
        {
            query = query.Where(x => x.UserStoreUserId == userStoreUserId.Value);
        }
        else
        {
            return;
        }

        var signedSet = (await query
            .Select(x => x.ApplicationsId)
            .Distinct()
            .ToListAsync())
            .ToHashSet();

        foreach (var r in rows)
            r.IsAcknowledge = signedSet.Contains(r.Id);
    }

    private async Task AddProgressReportInfoAsync(List<ApplicationRowDto> rows)
    {
        if (rows == null || rows.Count == 0) return;

        var appIds = rows.Select(r => r.Id).Distinct().ToList();

        var reports = await _ucdg.ProgressReports.AsNoTracking()
            .Where(p => appIds.Contains(p.ApplicationId))
            .Select(p => new
            {
                ApplicationId = p.ApplicationId,
                ReportId = p.Id,
                IsComplete = p.IsComplete,
                StatusId = p.ProgressReportStatus != null ? (int?)p.ProgressReportStatus.ProgressReportStatusId : null,
                StatusText = p.ProgressReportStatus != null ? p.ProgressReportStatus.Status : null
            }).ToListAsync();

        var byApp = reports.GroupBy(x => x.ApplicationId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ReportId).First());

        foreach (var r in rows)
        {
            if (byApp.TryGetValue(r.Id, out var rep))
            {
                r.ReportId = rep.ReportId;
                r.ProgressReportComplete = rep.IsComplete;
                r.ProgressReportStatusId = rep.StatusId;
                r.ProgressReportStatus = rep.StatusText;
            }
            else
            {
                r.ReportId = null;
                r.ProgressReportComplete = false;
                r.ProgressReportStatusId = null;
                r.ProgressReportStatus = null;
            }
        }
    }

    private async Task AddOutstandingPreviousReportBlockAsync(List<ApplicationRowDto> rows, string staffNumber, int? userStoreUserId)
    {
        if (rows == null || rows.Count == 0) return;

        staffNumber = (staffNumber ?? "").Trim();

        //var legacyUserId = await _ucdg.Users.AsNoTracking()
        //    .Where(u => u.StaffNumber != null && u.StaffNumber.Trim() == staffNumber)
        //    .Select(u => (int?)u.UserId)
        //    .FirstOrDefaultAsync(); Mr T solved it


        IQueryable<Applications> qNew = _ucdg.Applications.AsNoTracking().Where(a => false);

        if (userStoreUserId.HasValue)
        {
            qNew = _ucdg.Applications.AsNoTracking()
                .Where(a => a.ApplicantUserStoreUserId == userStoreUserId.Value);
        }

        var qLegacy =
            from a in _ucdg.Applications.AsNoTracking()
            join u in _ucdg.Users.AsNoTracking() on a.UserId equals u.UserId
            where a.ApplicantUserStoreUserId == null
                  && u.StaffNumber != null
                  && u.StaffNumber.Trim() == staffNumber
            select a;

        var applicantApps = await qNew
            .Union(qLegacy)
            .Select(a => new
            {
                a.Id,
                a.FundingStartDate,
                FundingCallId = a.FundingCalls.Id,
                ApplicationStatusId = a.ApplicationStatus.ApplicationStatusId
            })
            .ToListAsync();

        var latestFundedApp = applicantApps
            .Where(a => a.ApplicationStatusId == 28)
            .OrderByDescending(a => a.FundingStartDate)
            .FirstOrDefault();

        if (latestFundedApp == null)
        {
            foreach (var row in rows)
            {
                row.HasOutstandingPreviousReport = false;
                row.OutstandingPreviousReportApplicationId = null;
                row.OutstandingPreviousReportFundingCallId = 0;
            }
            return;
        }

        var latestReport = await _ucdg.ProgressReports.AsNoTracking()
            .Where(p => p.ApplicationId == latestFundedApp.Id)
            .Select(p => new
            {
                p.Id,
                p.ApplicationId,
                p.IsComplete,
                StatusId = p.ProgressReportStatus != null
                    ? (int?)p.ProgressReportStatus.ProgressReportStatusId
                    : null
            })
            .OrderByDescending(p => p.Id)
            .FirstOrDefaultAsync();

        var statusId = latestReport?.StatusId ?? 0;
        var hasOutstanding = latestReport == null || (latestReport.IsComplete == false && statusId != 3);

        foreach (var row in rows)
        {
            row.HasOutstandingPreviousReport = hasOutstanding;
            row.OutstandingPreviousReportApplicationId = hasOutstanding ? latestFundedApp.Id : null;
            row.OutstandingPreviousReportFundingCallId = hasOutstanding ? latestFundedApp.FundingCallId : 0;
        }
    }

}
