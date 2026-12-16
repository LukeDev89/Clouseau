using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Ausencias;

/// <summary>
/// Absences module API: own requests and balances, approvals, team calendar and attachments (routes under /api/absences).
/// </summary>
[QuorumApi]
public interface IAusenciasApi
{
	[Get("/api/absences/types")]
	Task<IReadOnlyList<AbsenceTypeDto>> TypesAsync([Query] bool includeInactive = false, CancellationToken cancellationToken = default);

	[Get("/api/absences/me/balances")]
	Task<IReadOnlyList<AbsenceBalanceSummaryDto>> MyBalancesAsync([Query] DateOnly? date = null, CancellationToken cancellationToken = default);

	[Get("/api/absences/me/requests")]
	Task<PagedResult<AbsenceRequestDto>> MyRequestsAsync([Query] AbsenceRequestQuery query, CancellationToken cancellationToken = default);

	[Get("/api/absences/me/summary")]
	Task<AbsenceHomeSummaryDto> HomeSummaryAsync(CancellationToken cancellationToken = default);

	[Post("/api/absences/preview")]
	Task<AbsencePreviewDto> PreviewAsync([Body] AbsencePreviewRequest request, CancellationToken cancellationToken = default);

	[Post("/api/absences/requests")]
	Task<AbsenceRequestDto> CreateAsync([Body] CreateAbsenceRequest request, CancellationToken cancellationToken = default);

	[Post("/api/absences/requests/{id}/cancel")]
	Task<AbsenceRequestDto> CancelAsync(Guid id, CancellationToken cancellationToken = default);

	[Multipart]
	[Post("/api/absences/attachments")]
	Task<UploadedFileDto> UploadAttachmentAsync([AliasAs("file")] StreamPart file, CancellationToken cancellationToken = default);

	/// <summary>Attachment of a request (owner, their approvers and HR). Returns the raw response: the caller checks the status.</summary>
	[Get("/api/absences/requests/{id}/attachment")]
	Task<HttpResponseMessage> DownloadAttachmentAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/absences/approvals")]
	Task<PagedResult<AbsenceApprovalItemDto>> ApprovalsAsync([Query] AbsenceApprovalQuery query, CancellationToken cancellationToken = default);

	[Post("/api/absences/approvals/decide")]
	Task<AbsenceDecisionResultDto> DecideAsync([Body] DecideAbsencesRequest request, CancellationToken cancellationToken = default);

	[Get("/api/absences/calendar")]
	Task<TeamCalendarDto> CalendarAsync([Query] int year, [Query] int month, [Query] Guid? teamId = null, CancellationToken cancellationToken = default);
}

/// <summary>Configuration > Absence types and balances (Ausencias.Configurar).</summary>
[QuorumApi]
public interface IAbsenceConfigurationApi
{
	[Post("/api/absences/types")]
	Task<AbsenceTypeDto> CreateTypeAsync([Body] AbsenceTypeDto request, CancellationToken cancellationToken = default);

	[Put("/api/absences/types/{id}")]
	Task<AbsenceTypeDto> UpdateTypeAsync(Guid id, [Body] AbsenceTypeDto request, CancellationToken cancellationToken = default);

	[Delete("/api/absences/types/{id}")]
	Task DeleteTypeAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/absences/balances")]
	Task<PagedResult<AbsenceBalanceRowDto>> BalancesAsync([Query] AbsenceBalanceQuery query, CancellationToken cancellationToken = default);

	[Post("/api/absences/balances/bulk")]
	Task<BulkOperationResultDto> BulkAllowanceAsync([Body] BulkAllowanceRequest request, CancellationToken cancellationToken = default);

	[Post("/api/absences/balances/carry-over")]
	Task<BulkOperationResultDto> CarryOverAsync([Body] CarryOverRequest request, CancellationToken cancellationToken = default);

	[Post("/api/absences/balances/adjust")]
	Task<AbsenceBalanceRowDto> AdjustAsync([Body] BalanceAdjustmentRequest request, CancellationToken cancellationToken = default);

	[Get("/api/absences/balances/adjustments")]
	Task<IReadOnlyList<BalanceAdjustmentDto>> AdjustmentsAsync([Query] Guid personId, [Query] Guid absenceTypeId, [Query] int year, CancellationToken cancellationToken = default);
}

/// <summary>Configuration > Holidays. Reading is open to any user (calendars); editing requires Ausencias.Configurar.</summary>
[QuorumApi]
public interface IHolidaysApi
{
	[Get("/api/absences/holidays")]
	Task<IReadOnlyList<HolidayDto>> ListAsync([Query] int year, [Query] string? province = null, CancellationToken cancellationToken = default);

	[Post("/api/absences/holidays")]
	Task<HolidayDto> CreateAsync([Body] HolidayDto request, CancellationToken cancellationToken = default);

	[Put("/api/absences/holidays/{id}")]
	Task<HolidayDto> UpdateAsync(Guid id, [Body] HolidayDto request, CancellationToken cancellationToken = default);

	[Delete("/api/absences/holidays/{id}")]
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

	/// <summary>Years with a built-in list of Argentine national holidays.</summary>
	[Get("/api/absences/holidays/importable-years")]
	Task<IReadOnlyList<int>> ImportableYearsAsync(CancellationToken cancellationToken = default);

	[Post("/api/absences/holidays/import/{year}")]
	Task<HolidayImportResultDto> ImportAsync(int year, CancellationToken cancellationToken = default);
}
