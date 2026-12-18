using System.Globalization;

namespace Quorum.Contracts.TimeTracking;

/// <summary>
/// Hours as people type them: "1.5", "1,5", "1:30", "1h30", "1h", "90m". Shared by the grid (web) and the CSV import (API) so both read
/// the same thing.
/// </summary>
public static class HoursFormat
{
	/// <summary>Quarter of an hour: hours are logged in multiples of 0.25.</summary>
	public const decimal Step = 0.25m;

	/// <summary>Empty text = 0. False if it cannot be read as hours.</summary>
	public static bool TryParse(string? text, out decimal hours)
	{
		hours = 0;
		if (string.IsNullOrWhiteSpace(text))
			return true;
		var s = text.Trim().ToLowerInvariant().Replace(" ", string.Empty, StringComparison.Ordinal);
		if (s.EndsWith('m') && int.TryParse(s[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var onlyMinutes))
		{
			hours = Math.Round(onlyMinutes / 60m, 4);
			return true;
		}
		var separator = s.IndexOfAny([':', 'h']);
		if (separator >= 0)
		{
			var h = s[..separator];
			var m = s[(separator + 1)..].TrimEnd('m');
			if (!int.TryParse(h.Length == 0 ? "0" : h, NumberStyles.None, CultureInfo.InvariantCulture, out var wholeHours))
				return false;
			var minutes = 0;
			if (m.Length > 0 && (!int.TryParse(m, NumberStyles.None, CultureInfo.InvariantCulture, out minutes) || minutes >= 60))
				return false;
			hours = wholeHours + Math.Round(minutes / 60m, 4);
			return true;
		}
		return decimal.TryParse(s.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out hours);
	}

	/// <summary>Positive, at most 24 and a multiple of 0.25.</summary>
	public static bool IsValid(decimal hours) => hours > 0 && hours <= 24 && hours % Step == 0;

	/// <summary>"1,5" style (current culture), without trailing zeros; empty for 0.</summary>
	public static string Format(decimal hours, IFormatProvider? culture = null) =>
		hours == 0 ? string.Empty : hours.ToString("0.##", culture ?? CultureInfo.CurrentCulture);

	/// <summary>"1:30" style.</summary>
	public static string FormatClock(decimal hours)
	{
		var totalMinutes = (int)Math.Round(hours * 60m, MidpointRounding.AwayFromZero);
		return $"{totalMinutes / 60}:{totalMinutes % 60:00}";
	}
}
