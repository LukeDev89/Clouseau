using System.Globalization;

namespace Quorum.Web.Pages.Reports.Components;

/// <summary>Number formats of the reports (current culture).</summary>
public static class ReportFormat
{
	public static string Hours(decimal value) => value.ToString("N1", CultureInfo.CurrentCulture);

	public static string Money(decimal value) => value.ToString("N0", CultureInfo.CurrentCulture);

	public static string Money(decimal value, string currency) => $"{currency} {Money(value)}";

	public static string Percent(decimal? value) => value is { } v ? v.ToString("N1", CultureInfo.CurrentCulture) + " %" : "-";

	public static string Points(decimal? value)
	{
		if (value is not { } v)
			return "-";
		var sign = v > 0 ? "+" : string.Empty;
		return sign + v.ToString("N1", CultureInfo.CurrentCulture) + " pp";
	}

	public static string Month(DateOnly month) => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(month.ToString("MMM yyyy", CultureInfo.CurrentCulture));

	/// <summary>Month and year in words ("diciembre de 2026"), for titles.</summary>
	public static string MonthLong(DateOnly month) => month.ToString(CultureInfo.CurrentCulture.DateTimeFormat.YearMonthPattern, CultureInfo.CurrentCulture);

	public static string Count(int value) => value.ToString("N0", CultureInfo.CurrentCulture);

	public static string Date(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);

	public static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

	public static DateOnly MonthStart(DateOnly date) => new(date.Year, date.Month, 1);

	public static DateOnly MonthEnd(DateOnly date) => MonthStart(date).AddMonths(1).AddDays(-1);

	public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

	public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

	/// <summary>Tone of QStatusChip for a margin %.</summary>
	public static string MarginTone(decimal? percent) => percent switch
	{
		null => "default",
		< 10 => "error",
		< 20 => "warning",
		_ => "success",
	};
}
