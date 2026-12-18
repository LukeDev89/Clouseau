using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Notifications;

public sealed record NotificationDto(Guid Id, string Kind, string Title, string? Body, string? Link, bool IsRead, DateTimeOffset CreatedAt);

public sealed record NotificationSummaryDto(int Unread, IReadOnlyList<NotificationDto> Latest);

/// <summary>
/// Known notification kinds (column Notification.Kind). It is free text: each module can use its own with the module prefix
/// (for example "hours.weekRejected").
/// </summary>
public static class NotificationKinds
{
	public const string System = "system";
	public const string Welcome = "system.welcome";
}

/// <summary>Notification bell (api/notifications). Real time (SignalR /hubs/notifications) is added separately.</summary>
[QuorumApi]
public interface INotificationsApi
{
	[Get("/api/notifications/summary")]
	Task<NotificationSummaryDto> SummaryAsync([Query] int take = 10, CancellationToken cancellationToken = default);

	[Get("/api/notifications")]
	Task<PagedResult<NotificationDto>> ListAsync([Query] PageQuery query, [Query] bool? unreadOnly = null, CancellationToken cancellationToken = default);

	[Post("/api/notifications/{id}/read")]
	Task MarkReadAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/notifications/read-all")]
	Task MarkAllReadAsync(CancellationToken cancellationToken = default);
}
