using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quorum.Services.Comunicacion.Realtime;
using Quorum.Services.Notificaciones;

namespace Quorum.Services.Comunicacion;

public static class ComunicacionServiceCollectionExtensions
{
	/// <summary>
	/// Servicios del módulo Comunicacion. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus servicios (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// The hub endpoint is mapped with <see cref="RealtimeEndpoints.MapQuorumComunicacion"/> (app.MapQuorumComunicacion() in Program.cs).
	/// </summary>
	public static IServiceCollection AddQuorumComunicacion(this IServiceCollection services)
	{
		services.AddScoped<IWallAccess, WallAccess>();
		services.AddScoped<IChannelService, ChannelService>();
		services.AddScoped<IWallService, WallService>();
		services.AddScoped<IAttachmentService, AttachmentService>();
		services.AddScoped<INotificationPreferencesService, NotificationPreferencesService>();
		services.AddScoped<IDailyDigestService, DailyDigestService>();
		services.AddScoped<IPublicadorEnMuro, WallPublisher>();
		services.AddHostedService<DailyDigestWorker>();

		// Real time: SignalR hub (/hubs/notificaciones), JWT from the query string for WebSockets and push of the notifications.
		services.AddSignalR();
		services.TryAddSingleton<HubMappingMarker>();
		services.AddSingleton<IWallRealtime, SignalRWallRealtime>();
		services.Replace(ServiceDescriptor.Singleton<INotificationRealtime, SignalRNotificationRealtime>());
		services.AddTransient<IStartupFilter, HubAccessTokenStartupFilter>();
		return services;
	}
}
