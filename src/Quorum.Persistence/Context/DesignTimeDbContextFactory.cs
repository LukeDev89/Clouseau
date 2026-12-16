using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Quorum.Persistence.Context;

/// <summary>
/// For <c>dotnet ef</c>. The connection string comes, in order, from QUORUM_DESIGN_CONNECTION, from ConnectionStrings__DefaultConnection or from the
/// Quorum.Api user-secrets (id <see cref="UserSecretsId"/>, the development database). <c>migrations add</c> does not connect: without a string it uses
/// a dummy one; <c>database update</c> needs a real one.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<QuorumDbContext>
{
	/// <summary>The same UserSecretsId as Quorum.Api.csproj.</summary>
	public const string UserSecretsId = "quorum-api-dev";

	public QuorumDbContext CreateDbContext(string[] args)
	{
		var configuration = new ConfigurationBuilder()
			.AddUserSecrets(UserSecretsId)
			.AddEnvironmentVariables()
			.Build();
		var connection = Environment.GetEnvironmentVariable("QUORUM_DESIGN_CONNECTION")
			?? configuration.GetConnectionString("DefaultConnection")
			?? "Host=localhost;Database=quorum_design;Username=quorum";
		var options = new DbContextOptionsBuilder<QuorumDbContext>()
			.UseNpgsql(connection, PersistenceServiceCollectionExtensions.ConfigureNpgsql)
			.Options;
		return new QuorumDbContext(options);
	}
}
