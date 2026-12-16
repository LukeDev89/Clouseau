using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using Quorum.Model.Common;
using Quorum.Persistence.Context;

namespace Quorum.Persistence;

public static class PersistenceServiceCollectionExtensions
{
	/// <summary>Registra <see cref="QuorumDbContext"/> sobre PostgreSQL with el interceptor de auditoría.</summary>
	public static IServiceCollection AddQuorumPersistence(this IServiceCollection services, string connectionString)
	{
		services.TryAddSingleton(TimeProvider.System);
		services.TryAddScoped<ICurrentUser>(_ => SystemUser.Instance);
		services.AddScoped<AuditableEntityInterceptor>();
		services.AddDbContext<QuorumDbContext>((sp, options) => options
			.UseNpgsql(connectionString, ConfigureNpgsql)
			.AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>()));
		return services;
	}

	internal static void ConfigureNpgsql(NpgsqlDbContextOptionsBuilder npgsql)
	{
		npgsql.MigrationsHistoryTable("__EFMigrationsHistory");
		npgsql.EnableRetryOnFailure(3);
	}
}
