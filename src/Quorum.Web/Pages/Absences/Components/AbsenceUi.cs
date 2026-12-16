using System.Globalization;
using Microsoft.Extensions.Localization;
using Quorum.Contracts.Absences;

namespace Quorum.Web.Pages.Absences.Components;

/// <summary>Formatting helpers shared by the Absences pages.</summary>
public static class AbsenceUi
{
	public const string DefaultColor = "#6b7280";

	public static string Color(string? color) => string.IsNullOrWhiteSpace(color) ? DefaultColor : color;

	public static string Days(decimal days) => days.ToString("0.#", CultureInfo.CurrentCulture);

	/// <summary>Singular text for 1, otherwise the format with the number ("1 día" / "3 días").</summary>
	public static string Plural(decimal n, LocalizedString one, LocalizedString format)
	{
		if (n == 1)
			return one.Value;
		var number = n % 1 == 0 ? n.ToString("N0", CultureInfo.CurrentCulture) : Days(n);
		return string.Format(CultureInfo.CurrentCulture, format.Value, number);
	}

	public static string Date(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);

	public static string Range(DateOnly start, DateOnly end, bool halfDay, IStringLocalizer l)
	{
		if (start == end)
			return Date(start) + (halfDay ? " · " + l["HalfDay"] : string.Empty);
		return string.Format(CultureInfo.CurrentCulture, l["RangeFmt"].Value, Date(start), Date(end));
	}

	public static string StatusTone(string status) => status switch
	{
		AbsenceStatuses.Approved => "success",
		AbsenceStatuses.Pending => "warning",
		AbsenceStatuses.Rejected => "error",
		_ => "default",
	};

	public static string StatusText(string status, IStringLocalizer l) => l["Status" + status];

	/// <summary>Text of a rule broken in the live preview (code + args from the API).</summary>
	public static string PreviewError(AbsencePreviewDto preview, IStringLocalizer l)
	{
		if (preview.ErrorCode is null)
			return string.Empty;
		var text = l[preview.ErrorCode];
		if (text.ResourceNotFound)
			return preview.ErrorMessage ?? preview.ErrorCode;
		var args = preview.ErrorArgs.Select(a => decimal.TryParse(a, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? (object)Days(d) : a).ToArray();
		try
		{
			return string.Format(CultureInfo.CurrentCulture, text.Value, args);
		}
		catch (FormatException)
		{
			return text.Value;
		}
	}
}
