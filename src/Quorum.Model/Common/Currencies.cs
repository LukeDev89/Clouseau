namespace Quorum.Model.Common;

/// <summary>ISO currency codes used by Quorum (Currency columns store the 3-letter code).</summary>
public static class Currencies
{
	public const string Ars = "ARS";
	public const string Usd = "USD";
	public const string Eur = "EUR";

	public static bool IsValid(string? code) => code is { Length: 3 } && code.All(char.IsAsciiLetterUpper);
}
