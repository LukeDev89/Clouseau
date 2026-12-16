using System.Globalization;
using Microsoft.Extensions.Localization;
using Quorum.Contracts.Ausencias;

namespace Quorum.Web.Pages.Ausencias.Components;

/// <summary>
/// Error texts for the Absences module: looks up the code in Resources/Ausencias first (the module's own codes, "absences.*") and then in
/// the shared Resources/Errores. Pass it to <c>Snackbar.Show(ex, errors)</c> instead of the shared localizer.
/// </summary>
public sealed class AbsenceErrorLocalizer(IStringLocalizer module, IStringLocalizer shared) : IStringLocalizer
{
	public LocalizedString this[string name]
	{
		get
		{
			var own = module[name];
			return own.ResourceNotFound ? shared[name] : own;
		}
	}

	public LocalizedString this[string name, params object[] arguments]
	{
		get
		{
			var own = module[name, arguments];
			return own.ResourceNotFound ? shared[name, arguments] : own;
		}
	}

	public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
		module.GetAllStrings(includeParentCultures).Concat(shared.GetAllStrings(includeParentCultures));
}

/// <summary>Formatting helpers shared by the Absences pages.</summary>
public static class AbsenceUi
{
	public const string DefaultColor = "#6b7280";

	public static string Color(string? color) => string.IsNullOrWhiteSpace(color) ? DefaultColor : color;

	public static string Days(decimal days) => days.ToString("0.#", CultureInfo.CurrentCulture);

	public static string Date(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);

	public static string Range(DateOnly start, DateOnly end, bool halfDay, IStringLocalizer l)
	{
		if (start == end)
			return Date(start) + (halfDay ? " · " + l["MedioDia"] : string.Empty);
		return string.Format(CultureInfo.CurrentCulture, l["RangoFmt"].Value, Date(start), Date(end));
	}

	public static string StatusTone(string status) => status switch
	{
		AbsenceStatuses.Approved => "success",
		AbsenceStatuses.Pending => "warning",
		AbsenceStatuses.Rejected => "error",
		_ => "default",
	};

	public static string StatusText(string status, IStringLocalizer l) => l["Estado" + status];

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
