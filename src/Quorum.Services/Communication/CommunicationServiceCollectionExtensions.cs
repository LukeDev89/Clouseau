using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quorum.Services.Communication.Realtime;
using Quorum.Services.Notifications;

namespace Quorum.Services.Communication;

public static class CommunicationServiceCollectionExtensions
{
	/// <summary>
	/// Services del módulo Communication. Ya lo invoca Quorum.Api/Program.cs: el módulo registra acá sus services (y workers en la API) sin tocar
	/// archivos compartidos. Los validadores de FluentValidation se registran solos (AddQuorumCore).
	/// The hub endpoint is mapped with <see cref="RealtimeEndpoints.MapQuorumCommunication"/> (app.MapQuorumCommunication() in Program.cs).
	/// </summary>
	public static IServiceCollection AddQuorumCommunication(this IServiceCollection services)
	{
		services.AddScoped<IWallAccess, WallAccess>();
		services.AddScoped<IChannelService, ChannelService>();
		services.AddScoped<IWallService, WallService>();
		services.AddScoped<IAttachmentService, AttachmentService>();
		services.AddScoped<INotificationPreferencesService, NotificationPreferencesService>();
		services.AddScoped<IDailyDigestService, DailyDigestService>();
		services.AddScoped<IWallPublisher, WallPublisher>();
		services.AddHostedService<DailyDigestWorker>();

		// Real time: SignalR hub (/hubs/notifications), JWT from the query string for WebSockets and push of the notifications.
		services.AddSignalR();
		services.TryAddSingleton<HubMappingMarker>();
		services.AddSingleton<IWallRealtime, SignalRWallRealtime>();
		services.Replace(ServiceDescriptor.Singleton<INotificationRealtime, SignalRNotificationRealtime>());
		services.AddTransient<IStartupFilter, HubAccessTokenStartupFilter>();
		return services;
	}
}
