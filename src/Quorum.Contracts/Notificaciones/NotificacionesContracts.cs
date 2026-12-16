using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Notificaciones;

public sealed record NotificationDto(Guid Id, string Kind, string Title, string? Body, string? Link, bool IsRead, DateTimeOffset CreatedAt);

public sealed record NotificationSummaryDto(int Unread, IReadOnlyList<NotificationDto> Latest);

/// <summary>
/// Tipos de aviso conocidos (columna Notification.Kind). Es texto libre: cada módulo puede usar los suyos con el prefijo del módulo
/// (por ejemplo "horas.semanaRechazada").
/// </summary>
public static class NotificationKinds
{
	public const string Sistema = "sistema";
	public const string Bienvenida = "sistema.bienvenida";
}

/// <summary>Campana de avisos (api/notificaciones). El tiempo real (SignalR /hubs/notificaciones) se suma aparte.</summary>
[QuorumApi]
public interface INotificacionesApi
{
	[Get("/api/notificaciones/resumen")]
	Task<NotificationSummaryDto> SummaryAsync([Query] int take = 10, CancellationToken cancellationToken = default);

	[Get("/api/notificaciones")]
	Task<PagedResult<NotificationDto>> ListAsync([Query] PageQuery query, [Query] bool? unreadOnly = null, CancellationToken cancellationToken = default);

	[Post("/api/notificaciones/{id}/leida")]
	Task MarkReadAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/notificaciones/leidas")]
	Task MarkAllReadAsync(CancellationToken cancellationToken = default);
}
