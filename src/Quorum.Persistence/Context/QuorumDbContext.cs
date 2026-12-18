using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Quorum.Persistence.Context;

/// <summary>
/// Quorum context on PostgreSQL. It declares no mandatory DbSets: use <c>Set&lt;T&gt;()</c> or a partial file per module
/// (QuorumDbContext.&lt;Module&gt;.cs) to avoid conflicts. The configurations (one per entity) are taken from the assembly.
/// Conventions: decimals (18,2) unless the configuration says otherwise, enums as text, instants always in UTC.
/// </summary>
public partial class QuorumDbContext(DbContextOptions<QuorumDbContext> options) : DbContext(options)
{
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);
		modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuorumDbContext).Assembly);

		// Ids (Guid v7) are assigned by the entity when constructed. Without this, EF treats a new entity with an already assigned Id
		// that shows up through a navigation (user.UserRoles.Add(...)) as existing (Modified) and the UPDATE fails with DbUpdateConcurrencyException.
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

/// <summary>PostgreSQL (timestamptz) only accepts instants with offset 0: normalized to UTC on save.</summary>
public sealed class UtcDateTimeOffsetConverter() : ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v.ToUniversalTime());
