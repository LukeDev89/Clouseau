using System.Globalization;
using System.Resources;
using Quorum.Contracts.Resources;

namespace Quorum.Contracts.Errors;

/// <summary>Text of an error code in the current UI culture (Spanish by default, English with en).</summary>
public static class ErrorTexts
{
	private static readonly ResourceManager Resources = new(typeof(ErrorMessages));

	/// <summary>The text of the code or null if the code has none.</summary>
	public static string? Find(string? code) =>
		string.IsNullOrEmpty(code) ? null : Resources.GetString(code, CultureInfo.CurrentUICulture);

	/// <summary>The text of the code with its args (formatted with the current culture); the code itself if it has no text.</summary>
	public static string Format(string code, params object?[]? args)
	{
		var text = Find(code);
		if (text is null)
			return code;
		if (args is not { Length: > 0 })
			return text;
		try
		{
			return string.Format(CultureInfo.CurrentCulture, text, args);
		}
		catch (FormatException)
		{
			return text;
		}
	}
}
