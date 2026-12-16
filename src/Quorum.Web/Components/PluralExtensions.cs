using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Quorum.Web.Components;

/// <summary>
/// Singular or plural text from the resx: one key for 1 ("1 día", may have {0}) and a format with {0} for the rest ("{0} días").
/// The number goes in the current culture (thousands separator, decimal comma). Use: <c>L.Plural(n, "DaysOneFmt", "DaysFmt")</c>.
/// </summary>
public static class PluralExtensions
{
	public static string Plural(this IStringLocalizer localizer, decimal n, string oneKey, string otherKey) =>
		Plural(n, localizer[oneKey], localizer[otherKey]);

	public static string Plural(decimal n, LocalizedString one, LocalizedString other) =>
		string.Format(CultureInfo.CurrentCulture, (n == 1 ? one : other).Value, Number(n));

	/// <summary>Whole numbers with thousands separator ("1.599"), the rest with at most one decimal ("2,5").</summary>
	public static string Number(decimal n) =>
		n % 1 == 0 ? n.ToString("N0", CultureInfo.CurrentCulture) : n.ToString("#,0.#", CultureInfo.CurrentCulture);
}
