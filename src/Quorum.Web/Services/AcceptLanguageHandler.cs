using System.Net.Http.Headers;

namespace Quorum.Web.Services;

/// <summary>
/// Sends the language chosen by the user (<see cref="LocalizationState"/>) in Accept-Language: the API answers the error texts
/// (ProblemDetails detail, validation messages) in that language.
/// </summary>
public sealed class AcceptLanguageHandler(LocalizationState localization) : DelegatingHandler
{
	protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var culture = localization.CurrentCulture;
		request.Headers.AcceptLanguage.Clear();
		request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue(culture.Name));
		request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue(culture.TwoLetterISOLanguageName, 0.9));
		return base.SendAsync(request, cancellationToken);
	}
}
