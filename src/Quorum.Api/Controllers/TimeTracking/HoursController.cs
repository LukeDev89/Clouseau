using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Common;
using Quorum.Contracts.TimeTracking;
using Quorum.Services.TimeTracking;

namespace Quorum.Api.Controllers.TimeTracking;

/// <summary>
/// Point de entrada del módulo TimeTracking (rutas bajo /api/hours). Se pueden add más controladores en isOn carpeta. Each acción declara su
/// permission with [HasPermission(QuorumPermissions...)] y applies la visibility with IVisibilityService.
/// </summary>
/// <remarks>"My hours": the weekly grid, rows, month calendar, my tasks, timer and home summaries of the current user.</remarks>
[Route("api/hours")]
[Authorize]
public sealed class HoursController(ITimesheetService timesheets, ITimerService timer, IApprovalService approvals) : QuorumControllerBase
{
	/// <summary>Week of the user, or of a person of their team (TimeTracking.ViewTeam / TimeTracking.Approve, read only).</summary>
	[HttpGet("week")]
	public async Task<ActionResult<WeekGridDto>> GetWeek([FromQuery] DateOnly weekStart, [FromQuery] Guid? personId, CancellationToken cancellationToken) =>
		Ok(await timesheets.GetWeekAsync(weekStart, personId, cancellationToken));

	[HttpPut("cells")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<SaveCellResponse>> SaveCell([FromBody] SaveCellRequest request, CancellationToken cancellationToken) =>
		Ok(await timesheets.SaveCellAsync(request, cancellationToken));

	[HttpPost("rows")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<IActionResult> AddRow([FromBody] WeekRowRequest request, CancellationToken cancellationToken)
	{
		await timesheets.AddRowAsync(request, cancellationToken);
		return NoContent();
	}

	[HttpPost("rows/remove")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<WeekActionResult>> RemoveRow([FromBody] WeekRowRequest request, CancellationToken cancellationToken) =>
		Ok(await timesheets.RemoveRowAsync(request, cancellationToken));

	[HttpPost("rows/pin")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<IActionResult> PinRow([FromBody] PinRowRequest request, CancellationToken cancellationToken)
	{
		await timesheets.PinRowAsync(request, cancellationToken);
		return NoContent();
	}

	[HttpPost("week/copy-previous")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<WeekActionResult>> CopyPreviousWeek([FromBody] WeekRequest request, CancellationToken cancellationToken) =>
		Ok(await timesheets.CopyPreviousWeekAsync(request, cancellationToken));

	[HttpPost("week/fill-day")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<SaveCellResponse>> FillDay([FromBody] FillDayRequest request, CancellationToken cancellationToken) =>
		Ok(await timesheets.FillDayAsync(request, cancellationToken));

	[HttpPost("week/submit")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<WeekGridDto>> SubmitWeek([FromBody] WeekRequest request, CancellationToken cancellationToken) =>
		Ok(await timesheets.SubmitAsync(request, cancellationToken));

	[HttpGet("month")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<MonthCalendarDto>> GetMonth([FromQuery] int year, [FromQuery] int month, CancellationToken cancellationToken) =>
		Ok(await timesheets.GetMonthAsync(year, month, cancellationToken));

	[HttpGet("recent-rows")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<IReadOnlyList<RecentRowDto>>> GetRecentRows([FromQuery] string? search, CancellationToken cancellationToken) =>
		Ok(await timesheets.GetRecentRowsAsync(search, cancellationToken));

	[HttpGet("options")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<EntryOptionsDto>> GetOptions(CancellationToken cancellationToken) =>
		Ok(await timesheets.GetOptionsAsync(cancellationToken));

	[HttpGet("timer")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<TimerStateDto>> GetTimer(CancellationToken cancellationToken) => Ok(await timer.GetAsync(cancellationToken));

	[HttpPost("timer/start")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<TimerDto>> StartTimer([FromBody] StartTimerRequest request, CancellationToken cancellationToken) =>
		Ok(await timer.StartAsync(request, cancellationToken));

	[HttpPost("timer/pause")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<TimerDto>> PauseTimer(CancellationToken cancellationToken) => Ok(await timer.PauseAsync(cancellationToken));

	[HttpPost("timer/resume")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<TimerDto>> ResumeTimer(CancellationToken cancellationToken) => Ok(await timer.ResumeAsync(cancellationToken));

	[HttpPost("timer/stop")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<StopTimerResponse>> StopTimer([FromBody] StopTimerRequest request, CancellationToken cancellationToken) =>
		Ok(await timer.StopAsync(request, cancellationToken));

	[HttpGet("home/my-week")]
	[HasPermission(QuorumPermissions.TimeTracking.Log)]
	public async Task<ActionResult<MyWeekSummaryDto>> GetMyWeekSummary(CancellationToken cancellationToken) =>
		Ok(await timesheets.GetMyWeekSummaryAsync(cancellationToken));

	/// <summary>Weeks waiting for the user's approval (empty without TimeTracking.Approve).</summary>
	[HttpGet("home/pending-approvals")]
	public async Task<ActionResult<PendingApprovalsDto>> GetPendingApprovals([FromQuery] int take, CancellationToken cancellationToken) =>
		Ok(await approvals.PendingAsync(take <= 0 ? 5 : take, cancellationToken));
}
