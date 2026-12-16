using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Quorum.Persistence.Context;

/// <summary>
/// Contexto de Quorum sobre PostgreSQL. No declara DbSet obligatorios: se usa <c>Set&lt;T&gt;()</c> o un file parcial por módulo
/// (QuorumDbContext.&lt;Modulo&gt;.cs) para no pisarse. Las configuraciones (una por entidad) se toman del ensamblado.
/// Convenciones: decimales (18,2) salvo que la configuración diga otra cosa, enums como text, instantes siempre en UTC.
/// </summary>
public partial class QuorumDbContext(DbContextOptions<QuorumDbContext> options) : DbContext(options)
{
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);
		modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuorumDbContext).Assembly);

		// Los Id (Guid v7) los asigna la entidad al construirse. Sin esto EF toma como existente (Modified) a una entidad new with Id ya
		// assigned que aparece por una navegación (user.UserRoles.Add(...)) y el UPDATE falla with DbUpdateConcurrencyException.
		foreach (var entityType in modelBuilder.Model.GetEntityTypes())
		{
			if (entityType.FindPrimaryKey() is { Properties: [{ Name: nameof(Quorum.Model.Common.Entity.Id), ClrType: var type } key] } && type == typeof(Guid))
				key.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
		}
	}

	protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
	{
		base.ConfigureConventions(configurationBuilder);
		configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
		configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
		configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
	}
}

/// <summary>PostgreSQL (timestamptz) only acepta instantes with offset 0: se normaliza a UTC al save.</summary>
public sealed class UtcDateTimeOffsetConverter() : ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v.ToUniversalTime());
