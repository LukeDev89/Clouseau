using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Quorum.Web.Pages.Comunicacion.Componentes;

/// <summary>"hace 5 min", "ayer 14:30" or the date: the times of the wall.</summary>
public static class TimeAgo
{
	public static string Format(DateTimeOffset at, IStringLocalizer l, DateTimeOffset? now = null)
	{
		var current = now ?? DateTimeOffset.Now;
		var local = at.ToLocalTime();
		var elapsed = current - at;
		if (elapsed < TimeSpan.FromMinutes(1))
			return l["JustNow"];
		if (elapsed < TimeSpan.FromHours(1))
			return string.Format(CultureInfo.CurrentCulture, l["MinutesAgoFmt"].Value, (int)elapsed.TotalMinutes);
		if (elapsed < TimeSpan.FromHours(24) && local.Date == current.ToLocalTime().Date)
			return string.Format(CultureInfo.CurrentCulture, l["HoursAgoFmt"].Value, (int)elapsed.TotalHours);
		if (local.Date == current.ToLocalTime().Date.AddDays(-1))
			return string.Format(CultureInfo.CurrentCulture, l["YesterdayFmt"].Value, local.ToString("t", CultureInfo.CurrentCulture));
		return local.ToString(local.Year == current.Year ? "d MMM, HH:mm" : "d MMM yyyy", CultureInfo.CurrentCulture);
	}
}
