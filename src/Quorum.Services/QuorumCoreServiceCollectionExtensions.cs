using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quorum.Services.Notifications;
using Quorum.Services.Security;
using Quorum.Services.Settings;

namespace Quorum.Services;

public static class QuorumCoreServiceCollectionExtensions
{
	/// <summary>
	/// Quorum core: shared helpers (Common), security, system and notifications. Also registers every FluentValidation validator
	/// of the assembly (including those of the modules). Modules register separately with AddQuorum&lt;Module&gt;().
	/// </summary>
	public static IServiceCollection AddQuorumCore(this IServiceCollection services, IConfiguration configuration)
	{
		services.TryAddSingleton(TimeProvider.System);
		services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
		services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
		services.AddValidatorsFromAssembly(typeof(QuorumCoreServiceCollectionExtensions).Assembly, includeInternalTypes: true);

		// Common
		services.AddScoped<IWorkCalendar, WorkCalendar>();
		services.AddScoped<IHourlyCost, HourlyCost>();
		services.AddScoped<ICurrencyConverter, CurrencyConverter>();
		services.AddScoped<ILookupService, LookupService>();

		// Security
		services.AddScoped<IVisibilityService, VisibilityService>();
		services.AddScoped<IAuditLogger, AuditLogger>();
		services.AddScoped<IAuthService, AuthService>();
		services.AddScoped<IUserAdminService, UserAdminService>();
		services.AddScoped<IRoleService, RoleService>();

		// Settings
		services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();
		services.AddScoped<ICompanyService, CompanyService>();
		services.AddScoped<IAuditQueryService, AuditQueryService>();
		services.AddScoped<IMailQueue, MailQueue>();
		services.AddScoped<IFileStorage, FileStorage>();
		services.AddSingleton<IMailSecretProtector, MailSecretProtector>();
		services.AddScoped<IQuorumMailTransport, BasslineMailTransport>();
		services.AddScoped<IMailOutboxProcessor, MailOutboxProcessor>();
		services.AddScoped<IMailSettingsService, MailSettingsService>();
		services.AddScoped<ICurrencyRateService, CurrencyRateService>();
		var exchange = ExchangeRateSettings.From(configuration);
		services.AddHttpClient<IExchangeRateProvider, DolarApiExchangeRateProvider>(c =>
		{
			c.BaseAddress = exchange.ProviderUrl;
			c.Timeout = TimeSpan.FromSeconds(8);
		});

		// Notifications
		services.AddScoped<NotificationService>();
		services.AddScoped<INotifier>(sp => sp.GetRequiredService<NotificationService>());
		services.AddScoped<INotificationService>(sp => sp.GetRequiredService<NotificationService>());
		services.TryAddSingleton<INotificationRealtime, NoRealtime>();
		return services;
	}
}
