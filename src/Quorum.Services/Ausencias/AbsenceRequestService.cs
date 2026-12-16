using System.Linq.Expressions;
using Quorum.Contracts.Ausencias;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Ausencias;
using Quorum.Model.Personas;
using Quorum.Model.Sistema;
using Quorum.Services.Notificaciones;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Ausencias;

/// <summary>Own requests and balances, approvals and attachments.</summary>
public interface IAbsenceRequestService
{
	Task<IReadOnlyList<AbsenceTypeDto>> TypesAsync(bool includeInactive, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<AbsenceBalanceSummaryDto>> MyBalancesAsync(DateOnly? date, CancellationToken cancellationToken = default);
	Task<PagedResult<AbsenceRequestDto>> MyRequestsAsync(AbsenceRequestQuery query, CancellationToken cancellationToken = default);
	Task<AbsenceHomeSummaryDto> HomeSummaryAsync(CancellationToken cancellationToken = default);
	Task<AbsencePreviewDto> PreviewAsync(AbsencePreviewRequest request, CancellationToken cancellationToken = default);
	Task<AbsenceRequestDto> CreateAsync(CreateAbsenceRequest request, CancellationToken cancellationToken = default);
	Task<AbsenceRequestDto> CancelAsync(Guid id, CancellationToken cancellationToken = default);
	Task<PagedResult<AbsenceApprovalItemDto>> ApprovalsAsync(AbsenceApprovalQuery query, CancellationToken cancellationToken = default);
	Task<AbsenceDecisionResultDto> DecideAsync(DecideAbsencesRequest request, CancellationToken cancellationToken = default);
	Task<UploadedFileDto> UploadAttachmentAsync(Stream content, string fileName, string? contentType, long length, CancellationToken cancellationToken = default);
	Task<StoredFile> GetAttachmentAsync(Guid requestId, CancellationToken cancellationToken = default);
}

public static class AbsenceAuditActions
{
	public const string RequestCreated = "absences.requestCreated";
	public const string RequestCancelled = "absences.requestCancelled";
	public const string RequestApproved = "absences.requestApproved";
	public const string RequestRejected = "absences.requestRejected";
	public const string TypeCreated = "absences.typeCreated";
	public const string TypeUpdated = "absences.typeUpdated";
	public const string TypeDeleted = "absences.typeDeleted";
	public const string AllowanceLoaded = "absences.allowanceLoaded";
	public const string YearClosed = "absences.yearClosed";
	public const string BalanceAdjusted = "absences.balanceAdjusted";
	public const string HolidaySaved = "absences.holidaySaved";
	public const string HolidayDeleted = "absences.holidayDeleted";
	public const string HolidaysImported = "absences.holidaysImported";
}

public static class AbsenceNotificationKinds
{
	public const string Requested = "absences.requested";
	public const string Decided = "absences.decided";
	public const string Cancelled = "absences.cancelled";
}

public sealed class AbsenceRequestService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IAbsenceAccess access,
	ICalendarioLaboral calendar,
	AbsenceBalanceCalculator balances,
	AbsenceApproverFinder approvers,
	INotifier notifier,
	IAuditLogger audit,
	TimeProvider clock) : IAbsenceRequestService
{
	public const long MaxAttachmentBytes = 5 * 1024 * 1024;
	private const string Link = "/ausencias";

	public async Task<IReadOnlyList<AbsenceTypeDto>> TypesAsync(bool includeInactive, CancellationToken cancellationToken = default)
	{
		var types = db.Set<AbsenceType>().AsNoTracking();
		if (!includeInactive)
			types = types.Where(t => t.IsActive);
		return await types.OrderBy(t => t.Name).Select(ToTypeDto).ToListAsync(cancellationToken);
	}

	public async Task<IReadOnlyList<AbsenceBalanceSummaryDto>> MyBalancesAsync(DateOnly? date, CancellationToken cancellationToken = default)
	{
		var personId = access.RequirePersonId();
		var day = date ?? await access.TodayAsync(cancellationToken);
		var types = await db.Set<AbsenceType>().AsNoTracking()
			.Where(t => t.IsActive && (t.AnnualAllowanceDays != null || t.MaxDaysPerYear != null))
			.OrderBy(t => t.Name).ToListAsync(cancellationToken);
		var result = new List<AbsenceBalanceSummaryDto>();
		foreach (var type in types)
		{
			var period = AbsenceRules.PeriodFor(day, type.AllowanceStartsMonth);
			var n = (await balances.ComputeAsync(type, period.Year, [personId], cancellationToken))[personId];
			result.Add(new AbsenceBalanceSummaryDto(type.Id, type.Name, type.Color, period.Year, period.Start, period.End,
				n.Allowance, n.Carried, n.Adjustments, n.Approved, n.Pending, n.Available));
		}
		return result;
	}

	public async Task<PagedResult<AbsenceRequestDto>> MyRequestsAsync(AbsenceRequestQuery query, CancellationToken cancellationToken = default)
	{
		var personId = access.RequirePersonId();
		var requests = db.Set<AbsenceRequest>().AsNoTracking().Where(r => r.PersonId == personId);
		if (ParseStatus(query.Status) is { } status)
			requests = requests.Where(r => r.Status == status);
		if (query.Year is { } year)
			requests = requests.Where(r => r.StartDate.Year == year || r.EndDate.Year == year);
		var page = await requests.OrderByDescending(r => r.StartDate).ThenByDescending(r => r.CreatedAt).Select(ToDto).ToPagedResultAsync(query, cancellationToken);
		var today = await access.TodayAsync(cancellationToken);
		return page with { Items = page.Items.Select(r => WithCanCancel(r, personId, today)).ToList() };
	}

	public async Task<AbsenceHomeSummaryDto> HomeSummaryAsync(CancellationToken cancellationToken = default)
	{
		var today = await access.TodayAsync(cancellationToken);
		var canApprove = currentUser.HasPermission(QuorumPermissions.Ausencias.Aprobar);
		var toApprove = canApprove
			? await (await access.ApprovableAsync(db.Set<AbsenceRequest>().AsNoTracking(), cancellationToken)).CountAsync(r => r.Status == AbsenceStatus.Pending, cancellationToken)
			: 0;
		if (currentUser.PersonId is not { } me)
			return new AbsenceHomeSummaryDto(toApprove, 0, null, canApprove);
		var mine = db.Set<AbsenceRequest>().AsNoTracking().Where(r => r.PersonId == me);
		var myPending = await mine.CountAsync(r => r.Status == AbsenceStatus.Pending, cancellationToken);
		var next = await mine.Where(r => r.Status == AbsenceStatus.Approved && r.EndDate >= today).OrderBy(r => r.StartDate).Select(ToDto).FirstOrDefaultAsync(cancellationToken);
		return new AbsenceHomeSummaryDto(toApprove, myPending, next is null ? null : WithCanCancel(next, me, today), canApprove);
	}

	public async Task<AbsencePreviewDto> PreviewAsync(AbsencePreviewRequest request, CancellationToken cancellationToken = default)
	{
		var personId = access.RequirePersonId();
		var type = await FindTypeAsync(request.AbsenceTypeId, cancellationToken);
		// The attachment is uploaded right before sending: the preview does not complain about it.
		var (facts, violation) = await EvaluateAsync(personId, type, request.StartDate, request.EndDate, request.HalfDay, hasAttachment: true, cancellationToken);
		return new AbsencePreviewDto(facts.Days, facts.Available, violation?.Code, violation?.Message,
			violation?.Args.Select(a => Convert.ToString(a, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty).ToList() ?? []);
	}

	public async Task<AbsenceRequestDto> CreateAsync(CreateAbsenceRequest request, CancellationToken cancellationToken = default)
	{
		var personId = access.RequirePersonId();
		var type = await FindTypeAsync(request.AbsenceTypeId, cancellationToken);
		StoredFile? file = null;
		if (request.AttachmentFileId is { } fileId)
		{
			file = await db.Set<StoredFile>().FirstOrDefaultAsync(f => f.Id == fileId, cancellationToken);
			var alreadyLinked = await db.Set<AbsenceRequest>().AnyAsync(r => r.AttachmentFileId == fileId, cancellationToken);
			if (file is null || file.CreatedBy != currentUser.UserId || alreadyLinked)
				throw new ValidationRuleException("El adjunto no es válido.", ErrorCodes.Absences.AttachmentInvalid);
		}

		var (facts, violation) = await EvaluateAsync(personId, type, request.StartDate, request.EndDate, request.HalfDay, file is not null, cancellationToken);
		if (violation is not null)
			throw violation.ToException();

		var entity = new AbsenceRequest
		{
			PersonId = personId,
			AbsenceTypeId = type.Id,
			StartDate = request.StartDate,
			EndDate = request.EndDate,
			HalfDay = request.HalfDay,
			Days = facts.Days,
			Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
			AttachmentFileId = file?.Id,
			Status = AbsenceStatus.Pending,
		};
		db.Add(entity);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.RequestCreated, nameof(AbsenceRequest), entity.Id.ToString(),
			new { type = type.Name, entity.StartDate, entity.EndDate, entity.Days }, cancellationToken);

		var personName = await PersonNameAsync(personId, cancellationToken);
		var today = await access.TodayAsync(cancellationToken);
		await notifier.NotifyAsync(await approvers.FindUserIdsAsync(personId, today, cancellationToken),
			new NotificationMessage(AbsenceNotificationKinds.Requested, $"{personName} pidió {type.Name}",
				$"{Range(entity)} ({entity.Days:0.#} días).", Link + "?tab=aprobaciones"), cancellationToken);
		return await GetDtoAsync(entity.Id, cancellationToken);
	}

	public async Task<AbsenceRequestDto> CancelAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var personId = access.RequirePersonId();
		var entity = await db.Set<AbsenceRequest>().Include(r => r.AbsenceType).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
		if (entity is null || entity.PersonId != personId)
			throw new NotFoundException("No se encontró la solicitud.");
		var today = await access.TodayAsync(cancellationToken);
		if (!AbsenceRules.CanCancel(entity.Status, entity.StartDate, today))
			throw new QuorumException(ErrorCodes.Absences.CannotCancel, "Solo se pueden cancelar solicitudes pendientes o aprobadas que todavía no empezaron.");

		// Decision: an approved absence that has not started is cancelled right away (no second approval). The days go back to the balance
		// and the approvers are notified so they can plan.
		var wasApproved = entity.Status == AbsenceStatus.Approved;
		entity.Status = AbsenceStatus.Cancelled;
		entity.CancelledAt = clock.GetUtcNow();
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.RequestCancelled, nameof(AbsenceRequest), entity.Id.ToString(), new { wasApproved }, cancellationToken);
		if (wasApproved)
		{
			var personName = await PersonNameAsync(personId, cancellationToken);
			await notifier.NotifyAsync(await approvers.FindUserIdsAsync(personId, today, cancellationToken),
				new NotificationMessage(AbsenceNotificationKinds.Cancelled, $"{personName} canceló {entity.AbsenceType.Name}", Range(entity), Link), cancellationToken);
		}
		return await GetDtoAsync(entity.Id, cancellationToken);
	}

	public async Task<PagedResult<AbsenceApprovalItemDto>> ApprovalsAsync(AbsenceApprovalQuery query, CancellationToken cancellationToken = default)
	{
		var requests = await access.ApprovableAsync(db.Set<AbsenceRequest>().AsNoTracking(), cancellationToken);
		AbsenceStatus? status = string.Equals(query.Status, "All", StringComparison.OrdinalIgnoreCase) ? null : ParseStatus(query.Status) ?? AbsenceStatus.Pending;
		if (status is { } s)
			requests = requests.Where(r => r.Status == s);
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			requests = requests.Where(r => EF.Functions.ILike(r.Person.FirstName + " " + r.Person.LastName, like) || EF.Functions.ILike(r.AbsenceType.Name, like));
		var ordered = status == AbsenceStatus.Pending
			? requests.OrderBy(r => r.StartDate).ThenBy(r => r.CreatedAt)
			: requests.OrderByDescending(r => r.StartDate);
		var page = await ordered.Select(ToDto).ToPagedResultAsync(query, cancellationToken);
		var overlaps = await TeamOverlapsAsync(page.Items, cancellationToken);
		var items = page.Items.Select(r => new AbsenceApprovalItemDto(r, overlaps.GetValueOrDefault(r.Id) ?? [])).ToList();
		return new PagedResult<AbsenceApprovalItemDto>(items, page.Total, page.Page, page.PageSize);
	}

	public async Task<AbsenceDecisionResultDto> DecideAsync(DecideAbsencesRequest request, CancellationToken cancellationToken = default)
	{
		var comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
		if (!request.Approve && comment is null)
			throw new ValidationRuleException("Indicá el motivo del rechazo.", ErrorCodes.Absences.RejectionCommentRequired);

		var ids = request.Ids.Distinct().ToList();
		var entities = await db.Set<AbsenceRequest>().Include(r => r.AbsenceType).Where(r => ids.Contains(r.Id)).ToListAsync(cancellationToken);
		var failures = new List<AbsenceDecisionFailureDto>();
		var decided = new List<AbsenceRequest>();
		var now = clock.GetUtcNow();
		foreach (var id in ids)
		{
			var entity = entities.FirstOrDefault(e => e.Id == id);
			if (entity is null || !await access.CanApproveAsync(entity.PersonId, cancellationToken))
			{
				failures.Add(new(id, entity is null ? ErrorCodes.NoEncontrado : ErrorCodes.SinPermiso,
					entity is null ? "No se encontró la solicitud." : "La persona no es de tu equipo o no tenés el permiso necesario."));
				continue;
			}
			if (entity.Status != AbsenceStatus.Pending)
			{
				failures.Add(new(id, ErrorCodes.Absences.NotPending, "La solicitud ya no está pendiente."));
				continue;
			}
			entity.Status = request.Approve ? AbsenceStatus.Approved : AbsenceStatus.Rejected;
			entity.DecidedById = currentUser.UserId;
			entity.DecidedAt = now;
			entity.DecisionComment = comment;
			decided.Add(entity);
		}
		await db.SaveChangesAsync(cancellationToken);

		foreach (var entity in decided)
		{
			await audit.LogAsync(request.Approve ? AbsenceAuditActions.RequestApproved : AbsenceAuditActions.RequestRejected,
				nameof(AbsenceRequest), entity.Id.ToString(), new { comment }, cancellationToken);
			if (await approvers.UserOfPersonAsync(entity.PersonId, cancellationToken) is { } userId)
			{
				var verb = request.Approve ? "aprobada" : "rechazada";
				await notifier.NotifyAsync(userId, new NotificationMessage(AbsenceNotificationKinds.Decided,
					$"{entity.AbsenceType.Name} {verb}", comment is null ? Range(entity) : $"{Range(entity)}. {comment}", Link), cancellationToken);
			}
		}
		return new AbsenceDecisionResultDto(decided.Count, failures);
	}

	public async Task<UploadedFileDto> UploadAttachmentAsync(Stream content, string fileName, string? contentType, long length, CancellationToken cancellationToken = default)
	{
		access.RequirePersonId();
		if (length > MaxAttachmentBytes)
			throw new ValidationRuleException("El adjunto supera los 5 MB.", ErrorCodes.Absences.AttachmentTooLarge);
		using var buffer = new MemoryStream();
		await content.CopyToAsync(buffer, cancellationToken);
		if (buffer.Length > MaxAttachmentBytes)
			throw new ValidationRuleException("El adjunto supera los 5 MB.", ErrorCodes.Absences.AttachmentTooLarge);
		var bytes = buffer.ToArray();
		var detected = AttachmentFormats.Detect(bytes);
		if (bytes.Length == 0 || detected is null)
			throw new ValidationRuleException("Solo se aceptan PDF o imágenes (PNG, JPG, GIF, WEBP).", ErrorCodes.Absences.AttachmentInvalid);

		var name = Path.GetFileName(string.IsNullOrWhiteSpace(fileName) ? "adjunto" : fileName.Trim());
		if (name.Length > 200)
			name = name[^200..];
		var file = new StoredFile
		{
			Name = name,
			ContentType = detected,
			Size = bytes.Length,
			Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant(),
			Content = bytes,
		};
		db.Add(file);
		await db.SaveChangesAsync(cancellationToken);
		return new UploadedFileDto(file.Id, file.Name, file.ContentType, file.Size);
	}

	public async Task<StoredFile> GetAttachmentAsync(Guid requestId, CancellationToken cancellationToken = default)
	{
		var request = await db.Set<AbsenceRequest>().AsNoTracking().Where(r => r.Id == requestId)
			.Select(r => new { r.PersonId, r.AttachmentFileId }).FirstOrDefaultAsync(cancellationToken)
			?? throw new NotFoundException("No se encontró la solicitud.");
		if (!await access.CanSeeAttachmentAsync(request.PersonId, cancellationToken))
			throw new ForbiddenException();
		if (request.AttachmentFileId is not { } fileId)
			throw new NotFoundException("La solicitud no tiene adjunto.");
		return await db.Set<StoredFile>().AsNoTracking().FirstOrDefaultAsync(f => f.Id == fileId, cancellationToken)
			?? throw new NotFoundException("No se encontró el adjunto.");
	}

	/// <summary>Counts the days and checks every rule (see <see cref="AbsenceRules.Validate"/>).</summary>
	private async Task<(AbsenceRequestFacts Facts, AbsenceRuleViolation? Violation)> EvaluateAsync(
		Guid personId, AbsenceType type, DateOnly start, DateOnly end, bool halfDay, bool hasAttachment, CancellationToken cancellationToken)
	{
		var today = await access.TodayAsync(cancellationToken);
		decimal days = 0;
		if (end >= start)
		{
			if (type.CountsWorkingDaysOnly)
			{
				var province = await db.Set<Person>().AsNoTracking().Where(p => p.Id == personId).Select(p => p.Province).FirstOrDefaultAsync(cancellationToken);
				days = await calendar.ContarDiasHabilesAsync(start, end, province, cancellationToken);
			}
			else
			{
				days = AbsenceRules.CalendarDays(start, end);
			}
			days = AbsenceRules.ApplyHalfDay(days, halfDay);
		}

		var period = AbsenceRules.PeriodFor(start, type.AllowanceStartsMonth);
		var numbers = (await balances.ComputeAsync(type, period.Year, [personId], cancellationToken))[personId];
		var used = numbers.Approved + numbers.Pending;
		decimal? available = type.AnnualAllowanceDays is null ? null : numbers.Available;
		var overlaps = await db.Set<AbsenceRequest>().AsNoTracking().AnyAsync(r => r.PersonId == personId
			&& (r.Status == AbsenceStatus.Pending || r.Status == AbsenceStatus.Approved)
			&& r.StartDate <= end && r.EndDate >= start, cancellationToken);
		var facts = new AbsenceRequestFacts(start, end, halfDay, today, days, used, available, overlaps, hasAttachment);
		return (facts, AbsenceRules.Validate(type, facts));
	}

	/// <summary>For each request, teammates (current members of the same teams) absent (pending or approved) on overlapping days.</summary>
	private async Task<Dictionary<Guid, List<AbsenceOverlapDto>>> TeamOverlapsAsync(IReadOnlyList<AbsenceRequestDto> requests, CancellationToken cancellationToken)
	{
		var result = new Dictionary<Guid, List<AbsenceOverlapDto>>();
		if (requests.Count == 0)
			return result;
		var today = await access.TodayAsync(cancellationToken);
		var personIds = requests.Select(r => r.PersonId).Distinct().ToList();
		var memberships = await db.Set<TeamMember>().AsNoTracking()
			.Where(m => m.From <= today && (m.To == null || m.To >= today) && m.Team.IsActive
				&& m.Team.Members.Any(x => personIds.Contains(x.PersonId) && x.From <= today && (x.To == null || x.To >= today)))
			.Select(m => new { m.TeamId, m.PersonId }).ToListAsync(cancellationToken);
		var mates = memberships.Select(m => m.PersonId).Distinct().ToList();
		var min = requests.Min(r => r.StartDate);
		var max = requests.Max(r => r.EndDate);
		var absences = await db.Set<AbsenceRequest>().AsNoTracking()
			.Where(r => mates.Contains(r.PersonId) && (r.Status == AbsenceStatus.Pending || r.Status == AbsenceStatus.Approved) && r.StartDate <= max && r.EndDate >= min)
			.Select(r => new { r.Id, r.PersonId, Name = r.Person.FirstName + " " + r.Person.LastName, Type = r.AbsenceType.Name, r.StartDate, r.EndDate, r.Status })
			.ToListAsync(cancellationToken);

		foreach (var request in requests)
		{
			var teams = memberships.Where(m => m.PersonId == request.PersonId).Select(m => m.TeamId).ToHashSet();
			var teammates = memberships.Where(m => teams.Contains(m.TeamId) && m.PersonId != request.PersonId).Select(m => m.PersonId).ToHashSet();
			result[request.Id] = absences
				.Where(a => a.Id != request.Id && teammates.Contains(a.PersonId) && a.StartDate <= request.EndDate && a.EndDate >= request.StartDate)
				.OrderBy(a => a.StartDate)
				.Select(a => new AbsenceOverlapDto(a.PersonId, a.Name, a.Type, a.StartDate, a.EndDate, a.Status.ToString()))
				.ToList();
		}
		return result;
	}

	private async Task<AbsenceType> FindTypeAsync(Guid id, CancellationToken cancellationToken) =>
		await db.Set<AbsenceType>().AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
		?? throw new NotFoundException("No se encontró el tipo de ausencia.");

	private async Task<string> PersonNameAsync(Guid personId, CancellationToken cancellationToken) =>
		await db.Set<Person>().AsNoTracking().Where(p => p.Id == personId).Select(p => p.FirstName + " " + p.LastName).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

	private async Task<AbsenceRequestDto> GetDtoAsync(Guid id, CancellationToken cancellationToken)
	{
		var dto = await db.Set<AbsenceRequest>().AsNoTracking().Where(r => r.Id == id).Select(ToDto).FirstAsync(cancellationToken);
		return WithCanCancel(dto, currentUser.PersonId, await access.TodayAsync(cancellationToken));
	}

	private static AbsenceRequestDto WithCanCancel(AbsenceRequestDto dto, Guid? personId, DateOnly today) =>
		dto with { CanCancel = dto.PersonId == personId && Enum.TryParse<AbsenceStatus>(dto.Status, out var s) && AbsenceRules.CanCancel(s, dto.StartDate, today) };

	private static string Range(AbsenceRequest r)
	{
		if (r.StartDate != r.EndDate)
			return $"{r.StartDate:dd/MM/yyyy} al {r.EndDate:dd/MM/yyyy}";
		return r.StartDate.ToString("dd/MM/yyyy") + (r.HalfDay ? " (medio día)" : string.Empty);
	}

	internal static AbsenceStatus? ParseStatus(string? status) =>
		Enum.TryParse<AbsenceStatus>(status, ignoreCase: true, out var s) && Enum.IsDefined(s) ? s : null;

	internal static readonly Expression<Func<AbsenceType, AbsenceTypeDto>> ToTypeDto = t => new AbsenceTypeDto
	{
		Id = t.Id,
		Name = t.Name,
		IsPaid = t.IsPaid,
		RequiresAttachment = t.RequiresAttachment,
		MaxConsecutiveDays = t.MaxConsecutiveDays,
		MaxDaysPerYear = t.MaxDaysPerYear,
		AnnualAllowanceDays = t.AnnualAllowanceDays,
		AllowanceStartsMonth = t.AllowanceStartsMonth,
		CountsWorkingDaysOnly = t.CountsWorkingDaysOnly,
		AllowHalfDay = t.AllowHalfDay,
		AllowPastDates = t.AllowPastDates,
		HelperMessage = t.HelperMessage,
		Color = t.Color,
		IsActive = t.IsActive,
	};

	internal static readonly Expression<Func<AbsenceRequest, AbsenceRequestDto>> ToDto = r => new AbsenceRequestDto(
		r.Id,
		r.PersonId,
		r.Person.FirstName + " " + r.Person.LastName,
		r.AbsenceTypeId,
		r.AbsenceType.Name,
		r.AbsenceType.Color,
		r.StartDate,
		r.EndDate,
		r.HalfDay,
		r.Days,
		r.Comment,
		r.AttachmentFileId,
		r.AttachmentFile != null ? r.AttachmentFile.Name : null,
		r.Status.ToString(),
		r.DecidedBy != null ? r.DecidedBy.DisplayName : null,
		r.DecidedAt,
		r.DecisionComment,
		r.CreatedAt,
		false);
}

/// <summary>Accepted attachment formats, detected by their first bytes (the declared content type is not trusted).</summary>
public static class AttachmentFormats
{
	public static string? Detect(ReadOnlySpan<byte> bytes)
	{
		if (bytes.StartsWith("%PDF-"u8))
			return "application/pdf";
		if (bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
			return "image/png";
		if (bytes.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }))
			return "image/jpeg";
		if (bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8))
			return "image/gif";
		if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
			return "image/webp";
		return null;
	}
}
