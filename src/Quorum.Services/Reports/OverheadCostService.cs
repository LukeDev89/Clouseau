using FluentValidation;
using Quorum.Contracts.Common;
using Quorum.Contracts.Reports;
using Quorum.Model.Projects;
using Quorum.Model.Reports;
using Quorum.Services.Reports.Calculation;
using Quorum.Services.Security;
using Quorum.Contracts.Errors;
using Quorum.Services.Common;

namespace Quorum.Services.Reports;

/// <summary>Monthly operating costs (general or of a project).</summary>
public interface IOverheadCostService
{
	Task<PagedResult<OverheadCostDto>> ListAsync(OverheadCostQuery query, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<OverheadCostDto>> AllAsync(OverheadCostQuery query, CancellationToken cancellationToken = default);
	Task<OverheadCostDto> CreateAsync(SaveOverheadCostRequest request, CancellationToken cancellationToken = default);
	Task<OverheadCostDto> UpdateAsync(Guid id, SaveOverheadCostRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class SaveOverheadCostRequestValidator : AbstractValidator<SaveOverheadCostRequest>
{
	public SaveOverheadCostRequestValidator()
	{
		RuleFor(x => x.Month).NotEmpty().WithError(ErrorCodes.Input.MonthRequired);
		RuleFor(x => x.Category).NotEmpty().WithError(ErrorCodes.Input.CategoryRequired).MaximumLength(100).WithError(ErrorCodes.Input.CategoryTooLong, 100);
		RuleFor(x => x.Description).MaximumLength(500).WithError(ErrorCodes.Input.DescriptionTooLong, 500);
		RuleFor(x => x.Amount).GreaterThan(0).WithError(ErrorCodes.Input.AmountMustBePositive);
		RuleFor(x => x.Currency).Must(c => Currencies.IsValid(c?.Trim().ToUpperInvariant())).WithError(ErrorCodes.Input.InvalidCurrency);
	}
}

public sealed class OverheadCostService(QuorumDbContext db, IAuditLogger audit) : IOverheadCostService
{
	public async Task<PagedResult<OverheadCostDto>> ListAsync(OverheadCostQuery query, CancellationToken cancellationToken = default) =>
		await Project(Filter(query), query).ToPagedResultAsync(query, cancellationToken);

	public async Task<IReadOnlyList<OverheadCostDto>> AllAsync(OverheadCostQuery query, CancellationToken cancellationToken = default) =>
		await Project(Filter(query), query).ToListAsync(cancellationToken);

	public async Task<OverheadCostDto> CreateAsync(SaveOverheadCostRequest request, CancellationToken cancellationToken = default)
	{
		var cost = new OverheadCost();
		await ApplyAsync(cost, request, cancellationToken);
		db.Set<OverheadCost>().Add(cost);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("reports.overhead.create", nameof(OverheadCost), cost.Id.ToString(), request, cancellationToken);
		return await GetAsync(cost.Id, cancellationToken);
	}

	public async Task<OverheadCostDto> UpdateAsync(Guid id, SaveOverheadCostRequest request, CancellationToken cancellationToken = default)
	{
		var cost = await db.Set<OverheadCost>().FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw new NotFoundException();
		await ApplyAsync(cost, request, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("reports.overhead.update", nameof(OverheadCost), cost.Id.ToString(), request, cancellationToken);
		return await GetAsync(cost.Id, cancellationToken);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var cost = await db.Set<OverheadCost>().FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw new NotFoundException();
		db.Remove(cost);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync("reports.overhead.delete", nameof(OverheadCost), id.ToString(), new { cost.Month, cost.Category, cost.Amount, cost.Currency, cost.ProjectId }, cancellationToken);
	}

	private async Task ApplyAsync(OverheadCost cost, SaveOverheadCostRequest request, CancellationToken cancellationToken)
	{
		if (request.ProjectId is { } projectId && !await db.Set<Project>().AnyAsync(p => p.Id == projectId, cancellationToken))
			throw new NotFoundException();
		cost.Month = ProfitabilityCalculator.MonthStart(request.Month);
		cost.Category = request.Category.Trim();
		cost.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
		cost.Amount = request.Amount;
		cost.Currency = request.Currency.Trim().ToUpperInvariant();
		cost.ProjectId = request.ProjectId;
	}

	private async Task<OverheadCostDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
		await Project(db.Set<OverheadCost>().AsNoTracking().Where(c => c.Id == id), new OverheadCostQuery()).FirstAsync(cancellationToken);

	private IQueryable<OverheadCost> Filter(OverheadCostQuery query)
	{
		var costs = db.Set<OverheadCost>().AsNoTracking();
		if (query.From is { } from)
			costs = costs.Where(c => c.Month >= ProfitabilityCalculator.MonthStart(from));
		if (query.To is { } to)
			costs = costs.Where(c => c.Month <= to);
		if (query.ProjectId is { } projectId)
			costs = costs.Where(c => c.ProjectId == projectId);
		if (query.General is true)
			costs = costs.Where(c => c.ProjectId == null);
		else if (query.General is false)
			costs = costs.Where(c => c.ProjectId != null);
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			costs = costs.Where(c => EF.Functions.ILike(c.Category, like) || (c.Description != null && EF.Functions.ILike(c.Description, like))
				|| (c.Project != null && EF.Functions.ILike(c.Project.Name, like)));
		return costs;
	}

	private static IQueryable<OverheadCostDto> Project(IQueryable<OverheadCost> costs, OverheadCostQuery query)
	{
		var ordered = (query.Sort, query.Desc) switch
		{
			("Category", false) => costs.OrderBy(c => c.Category).ThenByDescending(c => c.Month),
			("Category", true) => costs.OrderByDescending(c => c.Category).ThenByDescending(c => c.Month),
			("Amount", false) => costs.OrderBy(c => c.Amount),
			("Amount", true) => costs.OrderByDescending(c => c.Amount),
			("Month", false) => costs.OrderBy(c => c.Month).ThenBy(c => c.Category),
			_ => costs.OrderByDescending(c => c.Month).ThenBy(c => c.Category),
		};
		return ordered.Select(c => new OverheadCostDto(c.Id, c.Month, c.Category, c.Description, c.Amount, c.Currency, c.ProjectId,
			c.Project != null ? c.Project.Code + " · " + c.Project.Name : null));
	}
}
