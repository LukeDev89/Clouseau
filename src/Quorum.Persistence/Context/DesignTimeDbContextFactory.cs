using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Quorum.Persistence.Context;

/// <summary>
/// Para <c>dotnet ef</c>. La cadena sale, en orden, de QUORUM_DESIGN_CONNECTION, de ConnectionStrings__DefaultConnection o de los
/// user-secrets de Quorum.Api (id <see cref="UserSecretsId"/>, la base de desarrollo). <c>migrations add</c> no se conecta: sin cadena usa
/// una ficticia; <c>database update</c> necesita una real.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<QuorumDbContext>
{
	/// <summary>El mismo UserSecretsId de Quorum.Api.csproj.</summary>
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
