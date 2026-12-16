using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using MudBlazor;
using Quorum.Contracts.Ausencias;
using Quorum.Web.Servicios;

namespace Quorum.Web.Pages.Ausencias.Components;

/// <summary>Downloads the attachment of a request (the API checks owner, approvers and HR) and hands it to the browser.</summary>
public static class AttachmentDownload
{
	public static async Task RunAsync(IAusenciasApi api, IJSRuntime js, ISnackbar snackbar, IStringLocalizer errors, Guid requestId, string? fallbackName)
	{
		try
		{
			using var response = await api.DownloadAttachmentAsync(requestId);
			if (!response.IsSuccessStatusCode)
			{
				snackbar.Add(await ErrorTextAsync(response, errors), Severity.Error);
				return;
			}
			var bytes = await response.Content.ReadAsByteArrayAsync();
			var name = response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? fallbackName ?? "adjunto";
			var type = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
			await js.InvokeVoidAsync("quorum.descargar", name, type, Convert.ToBase64String(bytes));
		}
		catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JSException)
		{
			snackbar.Show(ex, errors);
		}
	}

	private static async Task<string> ErrorTextAsync(HttpResponseMessage response, IStringLocalizer errors)
	{
		var fallback = response.StatusCode == HttpStatusCode.Forbidden ? "general.sinPermiso" : "general.noEncontrado";
		try
		{
			using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
			if (doc.RootElement.TryGetProperty("code", out var code) && code.GetString() is { } c && !errors[c].ResourceNotFound)
				return errors[c];
		}
		catch (JsonException)
		{
			// Not a ProblemDetails: use the generic text.
		}
		return errors[fallback];
	}
}
