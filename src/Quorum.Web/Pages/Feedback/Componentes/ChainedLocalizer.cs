using Microsoft.Extensions.Localization;

namespace Quorum.Web.Pages.Feedback.Componentes;

/// <summary>
/// Looks a key up in the module resources first and then in the fallback (Errores). Lets each module of HR (feedback, incidents, inventory)
/// translate its own error codes without touching the shared Errores.resx.
/// </summary>
public sealed class ChainedLocalizer(IStringLocalizer first, IStringLocalizer fallback) : IStringLocalizer
{
	public LocalizedString this[string name]
	{
		get
		{
			var value = first[name];
			return value.ResourceNotFound ? fallback[name] : value;
		}
	}

	public LocalizedString this[string name, params object[] arguments]
	{
		get
		{
			var value = first[name, arguments];
			return value.ResourceNotFound ? fallback[name, arguments] : value;
		}
	}

	public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
		first.GetAllStrings(includeParentCultures).Concat(fallback.GetAllStrings(includeParentCultures));
}
