using System.Globalization;
using Microsoft.Extensions.Localization;
using MudBlazor;
using Quorum.Contracts.TimeTracking;
using Quorum.Web.Services;

namespace Quorum.Web.Pages.TimeTracking.Components;

/// <summary>Helpers shared by the hours screens: formats and tones.</summary>
public static class HoursUi
{
	/// <summary>Monday of the week of <paramref name="date"/>.</summary>
	public static DateOnly WeekStartOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

	/// <summary>"7,5" or "1.599" style (current culture: decimal comma and thousands separator in es-AR).</summary>
	public static string Hours(decimal hours) => hours.ToString("#,##0.##", CultureInfo.CurrentCulture);

	public static string StatusTone(string status) => status switch
	{
		TimesheetStates.Approved => "success",
		TimesheetStates.Submitted => "info",
		TimesheetStates.Rejected => "error",
		TimesheetStates.Missing => "warning",
		_ => "default",
	};

	/// <summary>"20 al 26 de jul. de 2026" style range.</summary>
	public static string WeekRange(DateOnly weekStart, IStringLocalizer hours)
	{
		var end = weekStart.AddDays(6);
		var culture = CultureInfo.CurrentCulture;
		var from = weekStart.Month == end.Month ? weekStart.Day.ToString(culture) : weekStart.ToString("d MMM", culture);
		return string.Format(culture, hours["RangeWeekFmt"].Value, from, end.ToString("d MMM yyyy", culture));
	}

	public static string MonthName(int year, int month) =>
		CultureInfo.CurrentCulture.TextInfo.ToTitleCase(new DateOnly(year, month, 1).ToString("MMMM yyyy", CultureInfo.CurrentCulture));

	public static string DayShort(DateOnly date) =>
		CultureInfo.CurrentCulture.TextInfo.ToTitleCase(date.ToString("ddd", CultureInfo.CurrentCulture).TrimEnd('.'));

	/// <summary>Row label: work item (key and title), activity or the project alone.</summary>
	public static string RowTitle(WeekRowDto row, IStringLocalizer hours) => Title(row.WorkItemKey, row.WorkItemTitle, row.ActivityName, hours);

	public static string Title(string? key, string? title, string? activity, IStringLocalizer hours)
	{
		if (title is null)
			return activity ?? hours["NoTask"].Value;
		return key is null ? title : key + " · " + title;
	}

	/// <summary>Brand color of the board of a work item.</summary>
	public static string SourceColor(string source) => source switch
	{
		"Jira" => "#2684FF",
		"AzureDevOps" => "#0078D4",
		_ => "#9ca3af",
	};

	public static bool SameRow(TimeRowKey key, Guid projectId, Guid? workItemId, Guid? activityTypeId) =>
		key.ProjectId == projectId && key.WorkItemId == workItemId && key.ActivityTypeId == activityTypeId;
}
