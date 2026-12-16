using System.Globalization;
using Microsoft.AspNetCore.Localization;

namespace Quorum.Api.Infrastructure;

/// <summary>
/// Language of the API texts (error details, validation messages): Spanish (es-AR) by default and English when the request asks for it
/// (the web sends Accept-Language with the language chosen by the user). The texts live in Quorum.Contracts/Resources/ErrorMessages.resx.
/// </summary>
public static class QuorumLocalization
{
	public const string DefaultCulture = "es-AR";

	private static readonly string[] Cultures = [DefaultCulture, "es", "en-US", "en"];

	/// <summary>Texts produced outside a request (workers) are in Spanish whatever the culture of the server.</summary>
	public static void UseSpanishOutsideRequests() => CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo(DefaultCulture);

	public static IApplicationBuilder UseQuorumRequestLocalization(this IApplicationBuilder app)
	{
		UseSpanishOutsideRequests();
		var options = new RequestLocalizationOptions()
			.SetDefaultCulture(DefaultCulture)
			.AddSupportedCultures(Cultures)
			.AddSupportedUICultures(Cultures);
		return app.UseRequestLocalization(options);
	}
}
