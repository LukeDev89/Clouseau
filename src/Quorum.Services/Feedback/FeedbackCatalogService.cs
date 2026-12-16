using FluentValidation;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Feedback;
using Quorum.Model.Feedback;

namespace Quorum.Services.Feedback;

/// <summary>Catalog of categories and criteria evaluated in the reviews (Feedback.Configurar edits it; everybody with feedback reads it).</summary>
public interface IFeedbackCatalogService
{
	Task<IReadOnlyList<FeedbackCategoryDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default);
	Task<FeedbackCategoryDto> CreateCategoryAsync(SaveFeedbackCategoryRequest request, CancellationToken cancellationToken = default);
	Task<FeedbackCategoryDto> UpdateCategoryAsync(Guid id, SaveFeedbackCategoryRequest request, CancellationToken cancellationToken = default);
	Task DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default);
	Task<FeedbackCriterionDto> CreateCriterionAsync(Guid categoryId, SaveFeedbackCriterionRequest request, CancellationToken cancellationToken = default);
	Task<FeedbackCriterionDto> UpdateCriterionAsync(Guid id, SaveFeedbackCriterionRequest request, CancellationToken cancellationToken = default);
	Task DeleteCriterionAsync(Guid id, CancellationToken cancellationToken = default);

	/// <summary>Loads the suggested catalog when there is none (idempotent).</summary>
	Task<IReadOnlyList<FeedbackCategoryDto>> LoadDefaultsAsync(CancellationToken cancellationToken = default);
}

public sealed class SaveFeedbackCategoryRequestValidator : AbstractValidator<SaveFeedbackCategoryRequest>
{
	public SaveFeedbackCategoryRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
		RuleFor(x => x.Order).GreaterThanOrEqualTo(0);
	}
}

public sealed class SaveFeedbackCriterionRequestValidator : AbstractValidator<SaveFeedbackCriterionRequest>
{
	public SaveFeedbackCriterionRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
		RuleFor(x => x.Description).MaximumLength(1000);
		RuleFor(x => x.Order).GreaterThanOrEqualTo(0);
	}
}

public sealed class FeedbackCatalogService(QuorumDbContext db) : IFeedbackCatalogService
{
	/// <summary>Suggested catalog (based on the categories Clouseau used).</summary>
	internal static readonly (string Category, string[] Criteria)[] Defaults =
	[
		("Desempeño técnico", ["Calidad del trabajo", "Conocimiento técnico", "Resolución de problemas"]),
		("Compromiso", ["Responsabilidad", "Cumplimiento de plazos", "Proactividad"]),
		("Trabajo en equipo", ["Comunicación", "Colaboración", "Apertura al feedback"]),
		("Crecimiento", ["Aprendizaje continuo", "Autonomía"]),
	];

	public async Task<IReadOnlyList<FeedbackCategoryDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default)
	{
		var categories = await db.Set<FeedbackCategory>().AsNoTracking().Include(c => c.Criteria)
			.OrderBy(c => c.Order).ThenBy(c => c.Name).ToListAsync(cancellationToken);
		return categories.Select(c => ToDto(c, includeInactive)).ToList();
	}

	public async Task<FeedbackCategoryDto> CreateCategoryAsync(SaveFeedbackCategoryRequest request, CancellationToken cancellationToken = default)
	{
		var name = request.Name.Trim();
		await EnsureUniqueCategoryAsync(null, name, cancellationToken);
		var category = new FeedbackCategory { Name = name, Order = request.Order };
		db.Add(category);
		await db.SaveChangesAsync(cancellationToken);
		return ToDto(category, true);
	}

	public async Task<FeedbackCategoryDto> UpdateCategoryAsync(Guid id, SaveFeedbackCategoryRequest request, CancellationToken cancellationToken = default)
	{
		var category = await db.Set<FeedbackCategory>().Include(c => c.Criteria).FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró la categoría.");
		var name = request.Name.Trim();
		await EnsureUniqueCategoryAsync(id, name, cancellationToken);
		category.Name = name;
		category.Order = request.Order;
		await db.SaveChangesAsync(cancellationToken);
		return ToDto(category, true);
	}

	public async Task DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var category = await db.Set<FeedbackCategory>().FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró la categoría.");
		if (await db.Set<FeedbackScore>().AnyAsync(s => s.Criterion.CategoryId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.Feedback.CategoryInUse, "La categoría tiene criterios ya calificados: desactivá sus criterios en lugar de eliminarla.");
		db.Remove(category);
		await db.SaveChangesAsync(cancellationToken);
	}

	public async Task<FeedbackCriterionDto> CreateCriterionAsync(Guid categoryId, SaveFeedbackCriterionRequest request, CancellationToken cancellationToken = default)
	{
		if (!await db.Set<FeedbackCategory>().AnyAsync(c => c.Id == categoryId, cancellationToken))
			throw new NotFoundException("No se encontró la categoría.");
		var criterion = new FeedbackCriterion
		{
			CategoryId = categoryId,
			Name = request.Name.Trim(),
			Description = Clean(request.Description),
			Order = request.Order,
			IsActive = request.IsActive,
		};
		db.Add(criterion);
		await db.SaveChangesAsync(cancellationToken);
		return ToDto(criterion);
	}

	public async Task<FeedbackCriterionDto> UpdateCriterionAsync(Guid id, SaveFeedbackCriterionRequest request, CancellationToken cancellationToken = default)
	{
		var criterion = await db.Set<FeedbackCriterion>().FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró el criterio.");
		criterion.Name = request.Name.Trim();
		criterion.Description = Clean(request.Description);
		criterion.Order = request.Order;
		criterion.IsActive = request.IsActive;
		await db.SaveChangesAsync(cancellationToken);
		return ToDto(criterion);
	}

	public async Task DeleteCriterionAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var criterion = await db.Set<FeedbackCriterion>().FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró el criterio.");
		if (await db.Set<FeedbackScore>().AnyAsync(s => s.CriterionId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.Feedback.CriterionInUse, "El criterio ya tiene calificaciones: desactivalo en lugar de eliminarlo.");
		db.Remove(criterion);
		await db.SaveChangesAsync(cancellationToken);
	}

	public async Task<IReadOnlyList<FeedbackCategoryDto>> LoadDefaultsAsync(CancellationToken cancellationToken = default)
	{
		if (!await db.Set<FeedbackCategory>().AnyAsync(cancellationToken))
		{
			var order = 0;
			foreach (var (name, criteria) in Defaults)
			{
				var category = new FeedbackCategory { Name = name, Order = order++ };
				for (var i = 0; i < criteria.Length; i++)
					category.Criteria.Add(new FeedbackCriterion { Name = criteria[i], Order = i, IsActive = true });
				db.Add(category);
			}
			await db.SaveChangesAsync(cancellationToken);
		}
		return await ListAsync(true, cancellationToken);
	}

	private async Task EnsureUniqueCategoryAsync(Guid? id, string name, CancellationToken cancellationToken)
	{
		var upper = name.ToUpperInvariant();
		if (await db.Set<FeedbackCategory>().AnyAsync(c => c.Id != id && c.Name.ToUpper() == upper, cancellationToken))
			throw new QuorumException(ErrorCodes.Feedback.DuplicateName, "Ya existe una categoría con ese nombre.");
	}

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	internal static FeedbackCategoryDto ToDto(FeedbackCategory c, bool includeInactive) => new(
		c.Id, c.Name, c.Order,
		c.Criteria.Where(x => includeInactive || x.IsActive).OrderBy(x => x.Order).ThenBy(x => x.Name).Select(ToDto).ToList());

	internal static FeedbackCriterionDto ToDto(FeedbackCriterion c) => new(c.Id, c.CategoryId, c.Name, c.Description, c.Order, c.IsActive);
}
