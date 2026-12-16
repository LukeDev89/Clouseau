using Quorum.Contracts.Comunicacion;
using Quorum.Contracts.Notificaciones;
using Quorum.Model.Comunicacion;

namespace Quorum.Services.Comunicacion;

/// <summary>Notification preferences of the current user, by kind (in app / e-mail), plus the daily digest switch.</summary>
public interface INotificationPreferencesService
{
	Task<NotificationPreferencesDto> GetAsync(CancellationToken cancellationToken = default);
	Task<NotificationPreferencesDto> UpdateAsync(NotificationPreferencesDto request, CancellationToken cancellationToken = default);
}

public sealed class NotificationPreferencesService(QuorumDbContext db, IWallAccess access) : INotificationPreferencesService
{
	/// <summary>Kinds always offered; the ones of other modules show up once the user received or configured them.</summary>
	public static readonly IReadOnlyList<string> KnownKinds = [.. WallNotificationKinds.All, NotificationKinds.Sistema];

	public async Task<NotificationPreferencesDto> GetAsync(CancellationToken cancellationToken = default)
	{
		var me = (await access.CurrentAsync(cancellationToken)).UserId;
		var prefs = await db.Set<NotificationPreference>().AsNoTracking().Where(p => p.UserId == me).ToListAsync(cancellationToken);
		var received = await db.Set<Notification>().AsNoTracking().Where(n => n.UserId == me).Select(n => n.Kind).Distinct().ToListAsync(cancellationToken);
		var kinds = KnownKinds.Concat(received).Concat(prefs.Select(p => p.Kind))
			.Where(k => k != WallNotificationKinds.DailyDigest && k != NotificationKinds.Bienvenida)
			.Distinct(StringComparer.Ordinal).ToList();
		var byKind = prefs.ToDictionary(p => p.Kind, StringComparer.Ordinal);
		return new NotificationPreferencesDto
		{
			Items = kinds.Select(k => byKind.TryGetValue(k, out var p) ? new NotificationPreferenceDto(k, p.InApp, p.Email) : new NotificationPreferenceDto(k, true, false)).ToList(),
			DailyDigest = byKind.TryGetValue(WallNotificationKinds.DailyDigest, out var digest) && digest.Email,
		};
	}

	public async Task<NotificationPreferencesDto> UpdateAsync(NotificationPreferencesDto request, CancellationToken cancellationToken = default)
	{
		var me = (await access.CurrentAsync(cancellationToken)).UserId;
		var prefs = await db.Set<NotificationPreference>().Where(p => p.UserId == me).ToDictionaryAsync(p => p.Kind, StringComparer.Ordinal, cancellationToken);
		var wanted = request.Items
			.Where(i => !string.IsNullOrWhiteSpace(i.Kind) && i.Kind.Length <= 100 && i.Kind != WallNotificationKinds.DailyDigest)
			.GroupBy(i => i.Kind, StringComparer.Ordinal).Select(g => g.Last())
			.Append(new NotificationPreferenceDto(WallNotificationKinds.DailyDigest, false, request.DailyDigest));
		foreach (var item in wanted)
		{
			if (!prefs.TryGetValue(item.Kind, out var pref))
			{
				pref = new NotificationPreference { UserId = me, Kind = item.Kind };
				db.Add(pref);
			}
			pref.InApp = item.InApp;
			pref.Email = item.Email;
		}
		await db.SaveChangesAsync(cancellationToken);
		return await GetAsync(cancellationToken);
	}
}
