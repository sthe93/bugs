using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UCDG.Persistence.Enums;
using UDCG.Application.Feature.ApplicationsAdmin.Interface;
using UDCG.Application.Feature.ApplicationsDashboard.Interface;
using UDCG.Application.Feature.ApplicationsDashboard.Resources;

[ApiController]
[Authorize]
[Route("api/applications")]
public class ApplicationsDashboardController : ControllerBase
{
    private readonly IApplicationsDashboardRepository _repo;
    private readonly IApproverRefreshService _refresh;

    public ApplicationsDashboardController(IApplicationsDashboardRepository applications, IApproverRefreshService refreshService)
    {
          _refresh = refreshService;
            _repo = applications;
    }
    private MeContext GetMe()
    {
        var userIdStr = User.FindFirst("userId")?.Value?.Trim();
        var staffNumber = User.FindFirst("staffNumber")?.Value?.Trim();
        var username = User.Identity?.Name;

        if (!int.TryParse(userIdStr, out var userStoreUserId))
            throw new UnauthorizedAccessException("Missing/invalid userId claim.");

        if (string.IsNullOrWhiteSpace(staffNumber))
            throw new UnauthorizedAccessException("Missing staffNumber claim.");

        return new MeContext(userStoreUserId, staffNumber, username);
    }

    private sealed record MeContext(int UserStoreUserId, string StaffNumber, string? Username);


    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var me = GetMe();
        var isFundAdmin = User.IsInRole("Fund Administrator");
        var isSiaDirector = User.IsInRole("SIA Director");

        var caps = await _repo.GetDashboardCapsAsync(me.UserStoreUserId, me.StaffNumber, isFundAdmin, isSiaDirector);

        return Ok(new
        {
            userId = me.UserStoreUserId,
            staffNumber = me.StaffNumber,
            username = me.Username,
            isFundAdmin,
            isSiaDirector,
            caps.HasInbox,
            caps.HasTempAssignments,
            caps.HasTeamHistory,
            caps.ShowApproverTabs,
            caps.CanApply
        });
    }


    [HttpGet("inbox")]
    public async Task<IActionResult> Inbox()
    {
        var me = GetMe();
        return Ok(await _repo.GetInboxAsync(me.StaffNumber, me.UserStoreUserId));
    }

    [HttpGet("my")]
    public async Task<IActionResult> My()
    {
        var me = GetMe();
        return Ok(await _repo.GetMyApplicationsAsync(me.StaffNumber, me.UserStoreUserId));
    }

    [HttpGet("processed")]
    public async Task<IActionResult> Processed([FromQuery] ProcessedViewMode mode = ProcessedViewMode.IProcessed)
    {
        var me = GetMe();
        return Ok();
    }

    [HttpPost("admin/refresh-approvers")]
    [Authorize(Roles = "Fund Administrator")]
    public async Task<IActionResult> RefreshApprovers()
    {
        var actorUserStoreUserId = int.Parse(User.FindFirst("userId")!.Value);
        var result = await _refresh.RefreshActiveApproverAssignmentsAsync(actorUserStoreUserId);
        return Ok(result);
    }

    [HttpGet("history/myteam")]
    public async Task<IActionResult> HistoryMyTeam()
    {
        var me = GetMe();
        var isFundAdmin = User.IsInRole("Fund Administrator");
        var isSiaDirector = User.IsInRole("SIA Director");
        return Ok(await _repo.GetMyTeamAsync(me.StaffNumber, isFundAdmin, isSiaDirector));
    }

}
