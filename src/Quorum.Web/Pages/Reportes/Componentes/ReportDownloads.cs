using Microsoft.JSInterop;

namespace Quorum.Web.Pages.Reportes.Componentes;

/// <summary>Saves a file returned by the API (Excel or PDF) with the name of its Content-Disposition.</summary>
public static class ReportDownloads
{
	public static async Task SaveAsync(IJSRuntime js, HttpContent content, string fallbackName)
	{
		var bytes = await content.ReadAsByteArrayAsync();
		var disposition = content.Headers.ContentDisposition;
		var name = disposition?.FileNameStar ?? disposition?.FileName?.Trim('"') ?? fallbackName;
		var type = content.Headers.ContentType?.MediaType ?? "application/octet-stream";
		try
		{
			await js.InvokeVoidAsync("quorum.descargar", name, type, Convert.ToBase64String(bytes));
		}
		catch (JSException ex)
		{
			// The browser could not save the file: surface it as an unexpected client error.
			throw new InvalidOperationException(ex.Message, ex);
		}
	}
}
