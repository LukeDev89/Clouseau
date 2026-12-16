using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quorum.Services.Notificaciones;
using Quorum.Services.Seguridad;
using Quorum.Services.Sistema;

namespace Quorum.Services;

public static class QuorumCoreServiceCollectionExtensions
{
	/// <summary>
	/// Núcleo de Quorum: helpers compartidos (Comun), seguridad, sistema y notificaciones. Registra además todos los validadores de FluentValidation
	/// del ensamblado (también los de los módulos). Los módulos se registran aparte con AddQuorum&lt;Modulo&gt;().
	/// </summary>
	public static IServiceCollection AddQuorumCore(this IServiceCollection services, IConfiguration configuration)
	{
		services.TryAddSingleton(TimeProvider.System);
		services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
		services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
		services.AddValidatorsFromAssembly(typeof(QuorumCoreServiceCollectionExtensions).Assembly, includeInternalTypes: true);

		// Comun
		services.AddScoped<ICalendarioLaboral, CalendarioLaboral>();
		services.AddScoped<ICostoHora, CostoHora>();
		services.AddScoped<IConversorMoneda, ConversorMoneda>();
		services.AddScoped<ILookupService, LookupService>();

		// Seguridad
		services.AddScoped<IVisibilityService, VisibilityService>();
		services.AddScoped<IAuditLogger, AuditLogger>();
		services.AddScoped<IAuthService, AuthService>();
		services.AddScoped<IUserAdminService, UserAdminService>();
		services.AddScoped<IRoleService, RoleService>();

		// Sistema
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

		// Notificaciones
		services.AddScoped<NotificationService>();
		services.AddScoped<INotifier>(sp => sp.GetRequiredService<NotificationService>());
		services.AddScoped<INotificationService>(sp => sp.GetRequiredService<NotificationService>());
		services.TryAddSingleton<INotificationRealtime, NoRealtime>();
		return services;
	}
}
