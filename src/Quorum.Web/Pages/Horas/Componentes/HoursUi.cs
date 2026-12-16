using System.Globalization;
using Microsoft.Extensions.Localization;
using MudBlazor;
using Quorum.Contracts.Horas;
using Quorum.Web.Servicios;

namespace Quorum.Web.Pages.Horas.Componentes;

/// <summary>Helpers shared by the hours screens: error texts (codes of the module live in Resources/Horas.resx), formats and tones.</summary>
public static class HoursUi
{
	/// <summary>Text of an API error: the hours resx first (module codes and validation codes), then the common errors.</summary>
	public static ApiError Error(Exception exception, IStringLocalizer errors, IStringLocalizer hours)
	{
		var error = ApiErrors.From(exception, errors);
		if (error.Errors.Count > 0)
		{
			var texts = error.Errors.Values.SelectMany(v => v).Distinct().Select(m => Translate(m, hours) ?? m);
			return error with { Message = string.Join(" ", texts) };
		}
		return Translate(error.Code, hours) is { } text ? error with { Message = text } : error;
	}

	public static ApiError Show(this ISnackbar snackbar, Exception exception, IStringLocalizer errors, IStringLocalizer hours)
	{
		var error = Error(exception, errors, hours);
		snackbar.Add(error.Message, Severity.Error);
		return error;
	}

	public static string? Translate(string? code, IStringLocalizer hours)
	{
		if (string.IsNullOrEmpty(code))
			return null;
		var text = hours[code];
		return text.ResourceNotFound ? null : text.Value;
	}

	/// <summary>Monday of the week of <paramref name="date"/>.</summary>
	public static DateOnly WeekStartOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

	public static string Hours(decimal hours) => hours.ToString("0.##", CultureInfo.CurrentCulture);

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
		return string.Format(culture, hours["RangoSemanaFmt"].Value, from, end.ToString("d MMM yyyy", culture));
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
			return activity ?? hours["SinTarea"].Value;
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
