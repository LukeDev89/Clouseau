namespace Quorum.Model.Common;

/// <summary>Códigos ISO de currency que usa Quorum (las columns Currency guardan el código de 3 letras).</summary>
public static class Currencies
{
	public const string Ars = "ARS";
	public const string Usd = "USD";
	public const string Eur = "EUR";

	public static bool IsValid(string? code) => code is { Length: 3 } && code.All(char.IsAsciiLetterUpper);
}
