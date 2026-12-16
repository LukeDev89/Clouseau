using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Horas;

/// <summary>
/// API del módulo Horas (rutas bajo /api/horas). La web ya la registra (por reflexión de [QuorumApi]): el módulo solo agrega
/// métodos acá y sus DTOs en esta carpeta.
/// </summary>
[QuorumApi]
public interface IHorasApi
{
	// My week (grid)
	[Get("/api/horas/week")]
	Task<WeekGridDto> GetWeekAsync([Query(Format = "yyyy-MM-dd")] DateOnly weekStart, [Query] Guid? personId = null, CancellationToken cancellationToken = default);

	[Put("/api/horas/cells")]
	Task<SaveCellResponse> SaveCellAsync([Body] SaveCellRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/rows")]
	Task AddRowAsync([Body] WeekRowRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/rows/remove")]
	Task<WeekActionResult> RemoveRowAsync([Body] WeekRowRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/rows/pin")]
	Task PinRowAsync([Body] PinRowRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/week/copy-previous")]
	Task<WeekActionResult> CopyPreviousWeekAsync([Body] WeekRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/week/fill-day")]
	Task<SaveCellResponse> FillDayAsync([Body] FillDayRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/week/submit")]
	Task<WeekGridDto> SubmitWeekAsync([Body] WeekRequest request, CancellationToken cancellationToken = default);

	[Get("/api/horas/month")]
	Task<MonthCalendarDto> GetMonthAsync([Query] int year, [Query] int month, CancellationToken cancellationToken = default);

	/// <summary>Recent and pinned rows of the current person (the assigned tasks come from <c>/api/boards/my-tasks</c>).</summary>
	[Get("/api/horas/recent-rows")]
	Task<IReadOnlyList<RecentRowDto>> GetRecentRowsAsync([Query] string? search = null, CancellationToken cancellationToken = default);

	[Get("/api/horas/options")]
	Task<EntryOptionsDto> GetOptionsAsync(CancellationToken cancellationToken = default);

	// Timer
	[Get("/api/horas/timer")]
	Task<TimerStateDto> GetTimerAsync(CancellationToken cancellationToken = default);

	[Post("/api/horas/timer/start")]
	Task<TimerDto> StartTimerAsync([Body] StartTimerRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/timer/pause")]
	Task<TimerDto> PauseTimerAsync(CancellationToken cancellationToken = default);

	[Post("/api/horas/timer/resume")]
	Task<TimerDto> ResumeTimerAsync(CancellationToken cancellationToken = default);

	[Post("/api/horas/timer/stop")]
	Task<StopTimerResponse> StopTimerAsync([Body] StopTimerRequest request, CancellationToken cancellationToken = default);

	// Home
	[Get("/api/horas/home/my-week")]
	Task<MyWeekSummaryDto> GetMyWeekSummaryAsync(CancellationToken cancellationToken = default);

	[Get("/api/horas/home/pending-approvals")]
	Task<PendingApprovalsDto> GetPendingApprovalsAsync([Query] int take = 5, CancellationToken cancellationToken = default);

	// Approvals
	[Get("/api/horas/timesheets")]
	Task<PagedResult<TimesheetSummaryDto>> ListTimesheetsAsync([Query] TimesheetQuery query, CancellationToken cancellationToken = default);

	[Get("/api/horas/timesheets/{id}")]
	Task<WeekGridDto> GetTimesheetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/horas/timesheets/{id}/approve")]
	Task ApproveAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/horas/timesheets/{id}/reject")]
	Task RejectAsync(Guid id, [Body] RejectTimesheetRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/timesheets/approve")]
	Task<BatchDecisionResult> ApproveBatchAsync([Body] BatchDecisionRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/timesheets/reject")]
	Task<BatchDecisionResult> RejectBatchAsync([Body] BatchDecisionRequest request, CancellationToken cancellationToken = default);

	// Period close
	[Get("/api/horas/periods")]
	Task<IReadOnlyList<PeriodDto>> ListPeriodsAsync([Query] int year, CancellationToken cancellationToken = default);

	[Get("/api/horas/periods/{year}/{month}")]
	Task<PeriodSummaryDto> GetPeriodAsync(int year, int month, CancellationToken cancellationToken = default);

	[Post("/api/horas/periods/{year}/{month}/close")]
	Task<PeriodDto> ClosePeriodAsync(int year, int month, CancellationToken cancellationToken = default);

	[Post("/api/horas/periods/{year}/{month}/reopen")]
	Task<PeriodDto> ReopenPeriodAsync(int year, int month, CancellationToken cancellationToken = default);

	// Import
	[Post("/api/horas/import/preview")]
	Task<ImportResultDto> PreviewImportAsync([Body] ImportHoursRequest request, CancellationToken cancellationToken = default);

	[Post("/api/horas/import")]
	Task<ImportResultDto> ImportAsync([Body] ImportHoursRequest request, CancellationToken cancellationToken = default);
}
