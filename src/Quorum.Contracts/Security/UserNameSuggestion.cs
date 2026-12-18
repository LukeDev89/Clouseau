using System.Globalization;
using System.Text;

namespace Quorum.Contracts.Security;

/// <summary>User name suggested when giving access to a person: <c>first.last</c>, lowercase, without accents or spaces.</summary>
public static class UserNameSuggestion
{
	public static string From(string? firstName, string? lastName)
	{
		var parts = new[] { Clean(firstName), Clean(lastName) }.Where(p => p.Length > 0);
		var name = string.Join('.', parts);
		return name.Length > 100 ? name[..100].TrimEnd('.') : name;
	}

	private static string Clean(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
			return string.Empty;
		var builder = new StringBuilder();
		foreach (var c in value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
		{
			if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
				continue;
			if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
				builder.Append(c);
			else if (c is ' ' or '.' or '-' or '_' && builder.Length > 0 && builder[^1] != '.')
				builder.Append('.');
		}
		return builder.ToString().Trim('.');
	}
}
