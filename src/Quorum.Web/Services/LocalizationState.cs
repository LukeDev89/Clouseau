using System.Globalization;
using Blazored.LocalStorage;

namespace Quorum.Web.Services;

public sealed record SupportedCulture(string Code, string DisplayName, string ShortLabel);

/// <summary>Web language (es by default, en). Stored in localStorage (Quorum_lang) and changed on the fly (Empiria pattern).</summary>
public sealed class LocalizationState(ILocalStorageService localStorage)
{
	private const string StorageKey = "Quorum_lang";
	private static readonly HashSet<string> SupportedCodes = ["es", "en"];
	private bool _initialized;

	public event Action? OnCultureChanged;

	public CultureInfo CurrentCulture { get; private set; } = Argentina();

	public IReadOnlyList<SupportedCulture> SupportedCultures { get; } =
	[
		new("es", "Español", "ES"),
		new("en", "English", "EN"),
	];

	public bool IsEnglish => CurrentCulture.TwoLetterISOLanguageName == "en";

	public async Task InitializeAsync()
	{
		if (_initialized)
			return;
		string? code = null;
		try
		{
			code = await localStorage.GetItemAsStringAsync(StorageKey);
		}
		catch (InvalidOperationException)
		{
			// No localStorage: Spanish.
		}
		Apply(Normalize(code), emitEvent: false);
		_initialized = true;
	}

	public async Task SetAsync(string? code)
	{
		var normalized = Normalize(code);
		if (string.Equals(CurrentCulture.TwoLetterISOLanguageName, normalized, StringComparison.OrdinalIgnoreCase))
			return;
		Apply(normalized, emitEvent: true);
		await localStorage.SetItemAsStringAsync(StorageKey, normalized);
	}

	/// <summary>In WASM the runtime can leave the browser culture on the thread: it is aligned before each render.</summary>
	public void SyncThreadCulture()
	{
		var c = CurrentCulture;
		CultureInfo.DefaultThreadCurrentCulture = c;
		CultureInfo.DefaultThreadCurrentUICulture = c;
		CultureInfo.CurrentCulture = c;
		CultureInfo.CurrentUICulture = c;
	}

	/// <summary>
	/// es-AR with the Argentine format. The ICU data of WebAssembly has no es_AR overrides and falls back to es_419: decimal point and
	/// d/M/yyyy. The separators and the short date are set here so Spanish shows 7,5 and 05/03/2026.
	/// </summary>
	internal static CultureInfo Argentina()
	{
		var culture = (CultureInfo)new CultureInfo("es-AR").Clone();
		var numbers = culture.NumberFormat;
		numbers.NumberDecimalSeparator = ",";
		numbers.NumberGroupSeparator = ".";
		numbers.CurrencyDecimalSeparator = ",";
		numbers.CurrencyGroupSeparator = ".";
		numbers.PercentDecimalSeparator = ",";
		numbers.PercentGroupSeparator = ".";
		culture.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";
		return culture;
	}

	private static string Normalize(string? code)
	{
		var s = (code ?? string.Empty).Trim().Trim('"').ToLowerInvariant();
		return SupportedCodes.Contains(s) ? s : "es";
	}

	private void Apply(string code, bool emitEvent)
	{
		// Spanish with Argentine format (decimal comma, dd/MM/yyyy); US English.
		CurrentCulture = code == "en" ? new CultureInfo("en-US") : Argentina();
		SyncThreadCulture();
		if (emitEvent)
			OnCultureChanged?.Invoke();
	}
}
