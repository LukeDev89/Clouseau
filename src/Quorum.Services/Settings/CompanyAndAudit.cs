using FluentValidation;
using Quorum.Contracts.Common;
using Quorum.Contracts.Settings;
using Quorum.Model.Security;
using Quorum.Model.Settings;
using Quorum.Services.Security;
using Quorum.Contracts.Errors;
using Quorum.Services.Common;

namespace Quorum.Services.Settings;

/// <summary>Configuration &gt; Company (CompanyProfile, a single row).</summary>
public interface ICompanyService
{
	Task<CompanyProfileDto> GetAsync(CancellationToken cancellationToken = default);
	Task<CompanyProfileDto> UpdateAsync(CompanyProfileDto request, CancellationToken cancellationToken = default);

	/// <summary>Company entity (read only) for other services.</summary>
	Task<CompanyProfile> GetEntityAsync(CancellationToken cancellationToken = default);
}

public sealed class CompanyProfileDtoValidator : AbstractValidator<CompanyProfileDto>
{
	public CompanyProfileDtoValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
		RuleFor(x => x.LegalName).MaximumLength(200);
		RuleFor(x => x.TaxId).MaximumLength(20);
		RuleFor(x => x.DefaultCurrency).Must(Currencies.IsValid).WithError(ErrorCodes.Input.InvalidCurrency);
		RuleFor(x => x.ReportingCurrency).Must(Currencies.IsValid).WithError(ErrorCodes.Input.InvalidCurrency);
		RuleFor(x => x.WorkdayHours).InclusiveBetween(1, 24);
		RuleFor(x => x.MaxHoursPerDay).InclusiveBetween(1, 24);
		RuleFor(x => x.WorkWeek).NotEmpty().WithError(ErrorCodes.Input.WorkingDayRequired);
		RuleFor(x => x.Timezone).NotEmpty().MaximumLength(64);
	}
}

public sealed class CompanyService(QuorumDbContext db, IAuditLogger audit) : ICompanyService
{
	public async Task<CompanyProfile> GetEntityAsync(CancellationToken cancellationToken = default) =>
		await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(cancellationToken) ?? new CompanyProfile();

	public async Task<CompanyProfileDto> GetAsync(CancellationToken cancellationToken = default) => ToDto(await GetEntityAsync(cancellationToken));

	public async Task<CompanyProfileDto> UpdateAsync(CompanyProfileDto request, CancellationToken cancellationToken = default)
	{
		var c = await db.Set<CompanyProfile>().FirstOrDefaultAsync(cancellationToken);
		if (c is null)
		{
			c = new CompanyProfile();
			db.Set<CompanyProfile>().Add(c);
		}
		c.Name = request.Name.Trim();
		c.LegalName = request.LegalName?.Trim();
		c.TaxId = request.TaxId?.Trim();
		c.LogoFileId = request.LogoFileId;
		c.DefaultCurrency = request.DefaultCurrency.ToUpperInvariant();
		c.ReportingCurrency = request.ReportingCurrency.ToUpperInvariant();
		c.WorkdayHours = request.WorkdayHours;
		c.WorkWeek = request.WorkWeek.Aggregate(WorkDays.None, (acc, d) => acc | d.ToWorkDay());
		c.WeekStartsOn = request.WeekStartsOn;
		c.Timezone = request.Timezone.Trim();
		c.TimeEntryRules.AllowFutureDays = request.AllowFutureDays;
		c.TimeEntryRules.MaxHoursPerDay = request.MaxHoursPerDay;
		c.TimeEntryRules.RequireCommentOnOvertime = request.RequireCommentOnOvertime;
		c.TimeEntryRules.LockAfterApproval = request.LockAfterApproval;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.CompanyUpdated, nameof(CompanyProfile), c.Id.ToString(), request, cancellationToken);
		return ToDto(c);
	}

	public static CompanyProfileDto ToDto(CompanyProfile c) => new()
	{
		Name = c.Name,
		LegalName = c.LegalName,
		TaxId = c.TaxId,
		LogoFileId = c.LogoFileId,
		DefaultCurrency = c.DefaultCurrency,
		ReportingCurrency = c.ReportingCurrency,
		WorkdayHours = c.WorkdayHours,
		WorkWeek = Enum.GetValues<DayOfWeek>().Where(d => c.WorkWeek.Includes(d)).OrderBy(d => ((int)d + 6) % 7).ToList(),
		WeekStartsOn = c.WeekStartsOn,
		Timezone = c.Timezone,
		AllowFutureDays = c.TimeEntryRules.AllowFutureDays,
		MaxHoursPerDay = c.TimeEntryRules.MaxHoursPerDay,
		RequireCommentOnOvertime = c.TimeEntryRules.RequireCommentOnOvertime,
		LockAfterApproval = c.TimeEntryRules.LockAfterApproval,
	};
}

/// <summary>Configuration &gt; Audit (query).</summary>
public interface IAuditQueryService
{
	Task<PagedResult<AuditLogDto>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken = default);
}

public sealed class AuditQueryService(QuorumDbContext db) : IAuditQueryService
{
	public async Task<PagedResult<AuditLogDto>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken = default)
	{
		var logs = db.Set<AuditLog>().AsNoTracking();
		if (query.UserId is { } userId)
			logs = logs.Where(l => l.UserId == userId);
		if (!string.IsNullOrWhiteSpace(query.Action))
			logs = logs.Where(l => l.Action.StartsWith(query.Action));
		if (!string.IsNullOrWhiteSpace(query.EntityType))
			logs = logs.Where(l => l.EntityType == query.EntityType);
		if (query.From is { } from)
		{
			var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
			logs = logs.Where(l => l.At >= start);
		}
		if (query.To is { } to)
		{
			var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
			logs = logs.Where(l => l.At < end);
		}
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			logs = logs.Where(l => EF.Functions.ILike(l.Action, like) || (l.UserName != null && EF.Functions.ILike(l.UserName, like)) || (l.EntityId != null && EF.Functions.ILike(l.EntityId, like)));

		logs = query.Desc || string.IsNullOrEmpty(query.Sort) ? logs.OrderByDescending(l => l.At) : logs.OrderBy(l => l.At);
		return await logs
			.Select(l => new AuditLogDto(l.Id, l.At, l.UserId, l.UserName, l.Action, l.EntityType, l.EntityId, l.Data, l.IpAddress))
			.ToPagedResultAsync(query, cancellationToken);
	}
}
