using System.Globalization;
using Blazored.LocalStorage;

namespace Quorum.Web.Services;

public sealed record SupportedCulture(string Code, string DisplayName, string ShortLabel);

/// <summary>Language de la web (es por default, en). Se guarda en localStorage (Quorum_lang) y se changes en caliente (patrón de Empiria).</summary>
public sealed class LocalizationState(ILocalStorageService localStorage)
{
	private const string StorageKey = "Quorum_lang";
	private static readonly HashSet<string> SupportedCodes = ["es", "en"];
	private bool _initialized;

	public event Action? OnCultureChanged;

	public CultureInfo CurrentCulture { get; private set; } = new("es-AR");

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
			// Sin localStorage: español.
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

	/// <summary>En WASM el runtime can dejar la cultura del navegador en el hilo: se alinea before de each render.</summary>
	public void SyncThreadCulture()
	{
		var c = CurrentCulture;
		CultureInfo.DefaultThreadCurrentCulture = c;
		CultureInfo.DefaultThreadCurrentUICulture = c;
		CultureInfo.CurrentCulture = c;
		CultureInfo.CurrentUICulture = c;
	}

	private static string Normalize(string? code)
	{
		var s = (code ?? string.Empty).Trim().Trim('"').ToLowerInvariant();
		return SupportedCodes.Contains(s) ? s : "es";
	}

	private void Apply(string code, bool emitEvent)
	{
		// Español with format argentino (coma decimal, dd/MM/yyyy); inglés de EE. UU.
		CurrentCulture = new CultureInfo(code == "en" ? "en-US" : "es-AR");
		SyncThreadCulture();
		if (emitEvent)
			OnCultureChanged?.Invoke();
	}
}
