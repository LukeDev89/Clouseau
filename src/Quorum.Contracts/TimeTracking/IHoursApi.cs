using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.TimeTracking;

/// <summary>
/// API of the TimeTracking module (routes under /api/hours). The web already registers it (by reflection of [QuorumApi]): the module
/// only adds methods here and its DTOs in this folder.
/// </summary>
[QuorumApi]
public interface IHoursApi
{
	// My week (grid)
	[Get("/api/hours/week")]
	Task<WeekGridDto> GetWeekAsync([Query(Format = "yyyy-MM-dd")] DateOnly weekStart, [Query] Guid? personId = null, CancellationToken cancellationToken = default);

	[Put("/api/hours/cells")]
	Task<SaveCellResponse> SaveCellAsync([Body] SaveCellRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/rows")]
	Task AddRowAsync([Body] WeekRowRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/rows/remove")]
	Task<WeekActionResult> RemoveRowAsync([Body] WeekRowRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/rows/pin")]
	Task PinRowAsync([Body] PinRowRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/week/copy-previous")]
	Task<WeekActionResult> CopyPreviousWeekAsync([Body] WeekRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/week/fill-day")]
	Task<SaveCellResponse> FillDayAsync([Body] FillDayRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/week/submit")]
	Task<WeekGridDto> SubmitWeekAsync([Body] WeekRequest request, CancellationToken cancellationToken = default);

	[Get("/api/hours/month")]
	Task<MonthCalendarDto> GetMonthAsync([Query] int year, [Query] int month, CancellationToken cancellationToken = default);

	/// <summary>Recent and pinned rows of the current person (the assigned tasks come from <c>/api/boards/my-tasks</c>).</summary>
	[Get("/api/hours/recent-rows")]
	Task<IReadOnlyList<RecentRowDto>> GetRecentRowsAsync([Query] string? search = null, CancellationToken cancellationToken = default);

	[Get("/api/hours/options")]
	Task<EntryOptionsDto> GetOptionsAsync(CancellationToken cancellationToken = default);

	// Timer
	[Get("/api/hours/timer")]
	Task<TimerStateDto> GetTimerAsync(CancellationToken cancellationToken = default);

	[Post("/api/hours/timer/start")]
	Task<TimerDto> StartTimerAsync([Body] StartTimerRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/timer/pause")]
	Task<TimerDto> PauseTimerAsync(CancellationToken cancellationToken = default);

	[Post("/api/hours/timer/resume")]
	Task<TimerDto> ResumeTimerAsync(CancellationToken cancellationToken = default);

	[Post("/api/hours/timer/stop")]
	Task<StopTimerResponse> StopTimerAsync([Body] StopTimerRequest request, CancellationToken cancellationToken = default);

	// Home
	[Get("/api/hours/home/my-week")]
	Task<MyWeekSummaryDto> GetMyWeekSummaryAsync(CancellationToken cancellationToken = default);

	[Get("/api/hours/home/pending-approvals")]
	Task<PendingApprovalsDto> GetPendingApprovalsAsync([Query] int take = 5, CancellationToken cancellationToken = default);

	// Approvals
	[Get("/api/hours/timesheets")]
	Task<PagedResult<TimesheetSummaryDto>> ListTimesheetsAsync([Query] TimesheetQuery query, CancellationToken cancellationToken = default);

	[Get("/api/hours/timesheets/{id}")]
	Task<WeekGridDto> GetTimesheetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/hours/timesheets/{id}/approve")]
	Task ApproveAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/hours/timesheets/{id}/reject")]
	Task RejectAsync(Guid id, [Body] RejectTimesheetRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/timesheets/approve")]
	Task<BatchDecisionResult> ApproveBatchAsync([Body] BatchDecisionRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/timesheets/reject")]
	Task<BatchDecisionResult> RejectBatchAsync([Body] BatchDecisionRequest request, CancellationToken cancellationToken = default);

	// Period close
	[Get("/api/hours/periods")]
	Task<IReadOnlyList<PeriodDto>> ListPeriodsAsync([Query] int year, CancellationToken cancellationToken = default);

	[Get("/api/hours/periods/{year}/{month}")]
	Task<PeriodSummaryDto> GetPeriodAsync(int year, int month, CancellationToken cancellationToken = default);

	[Post("/api/hours/periods/{year}/{month}/close")]
	Task<PeriodDto> ClosePeriodAsync(int year, int month, CancellationToken cancellationToken = default);

	[Post("/api/hours/periods/{year}/{month}/reopen")]
	Task<PeriodDto> ReopenPeriodAsync(int year, int month, CancellationToken cancellationToken = default);

	// Import
	[Post("/api/hours/import/preview")]
	Task<ImportResultDto> PreviewImportAsync([Body] ImportHoursRequest request, CancellationToken cancellationToken = default);

	[Post("/api/hours/import")]
	Task<ImportResultDto> ImportAsync([Body] ImportHoursRequest request, CancellationToken cancellationToken = default);
}
