using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Localization;
using MudBlazor;
using Refit;

namespace Quorum.Web.Servicios;

/// <summary>Error de la API leído del ProblemDetails (code estable, texto, errores por campo).</summary>
public sealed record ApiError(HttpStatusCode? Status, string Code, string Message, IReadOnlyDictionary<string, string[]> Errors)
{
	public bool IsForbidden => Status == HttpStatusCode.Forbidden;
	public bool IsNotFound => Status == HttpStatusCode.NotFound;
}

public static class ApiErrors
{
	/// <summary>Traduce cualquier excepción de una llamada a la API. El texto: Resources/Errores (por code) o el detail de la API.</summary>
	public static ApiError From(Exception exception, IStringLocalizer? errores = null)
	{
		switch (exception)
		{
			case ApiException api:
				var (code, detail, errors, args) = Parse(api.Content);
				// Los mensajes por campo pueden ser códigos (los validadores devuelven códigos de Resources/Errores): se traducen uno por uno.
				if (errors.Count > 0)
					detail = string.Join(" ", errors.Values.SelectMany(v => v).Distinct().Select(m => Localize(m, errores) ?? m));
				var text = Localize(code, errores, args) ?? detail ?? Localize(DefaultCode(api.StatusCode), errores) ?? api.ReasonPhrase ?? api.Message;
				return new ApiError(api.StatusCode, code ?? (errors.Count > 0 ? "general.validacion" : DefaultCode(api.StatusCode)), text, errors);
			case HttpRequestException:
				return new ApiError(null, "general.sinConexion", Localize("general.sinConexion", errores) ?? "No hay conexión con el servidor.", Empty);
			case TaskCanceledException:
				return new ApiError(null, "general.tiempoAgotado", Localize("general.tiempoAgotado", errores) ?? "El servidor tardó demasiado en responder.", Empty);
			default:
				// Un error del cliente (no de la API): a la consola del navegador para poder diagnosticarlo.
				Console.Error.WriteLine(exception);
				return new ApiError(null, "general.inesperado", Localize("general.inesperado", errores) ?? exception.Message, Empty);
		}
	}

	/// <summary>Muestra el error como toast.</summary>
	public static ApiError Show(this ISnackbar snackbar, Exception exception, IStringLocalizer? errores = null)
	{
		var error = From(exception, errores);
		snackbar.Add(error.Message, Severity.Error);
		return error;
	}

	/// <summary>Texto de un código de error (Resources/Errores) o null si no hay.</summary>
	public static string? Text(string? code, IStringLocalizer errores) => Localize(code, errores);

	private static readonly IReadOnlyDictionary<string, string[]> Empty = new Dictionary<string, string[]>();

	private static string DefaultCode(HttpStatusCode status) => status switch
	{
		HttpStatusCode.Forbidden => "general.sinPermiso",
		HttpStatusCode.NotFound => "general.noEncontrado",
		HttpStatusCode.Unauthorized => "auth.sesionVencida",
		HttpStatusCode.ServiceUnavailable => "general.unavailable",
		HttpStatusCode.TooManyRequests => "general.demasiadosPedidos",
		_ => "general.inesperado",
	};

	private static string? Localize(string? code, IStringLocalizer? errores, string[]? args = null)
	{
		if (code is null || errores is null)
			return null;
		var text = errores[code];
		if (text.ResourceNotFound)
			return null;
		if (args is not { Length: > 0 })
			return text.Value;
		try
		{
			return string.Format(System.Globalization.CultureInfo.CurrentCulture, text.Value, args);
		}
		catch (FormatException)
		{
			return text.Value;
		}
	}

	private static (string? Code, string? Detail, IReadOnlyDictionary<string, string[]> Errors, string[]? Args) Parse(string? content)
	{
		if (string.IsNullOrWhiteSpace(content))
			return (null, null, Empty, null);
		try
		{
			using var doc = JsonDocument.Parse(content);
			var root = doc.RootElement;
			if (root.ValueKind != JsonValueKind.Object)
				return (null, null, Empty, null);
			// Los rechazos de la licencia (SDK de Bassline) traen "code" del protocolo y "error" ya traducido al idioma del pedido.
			var code = Str(root, "code");
			var detail = Str(root, "detail") ?? Str(root, "title") ?? Str(root, "error");
			var errors = new Dictionary<string, string[]>();
			if (root.TryGetProperty("errors", out var e) && e.ValueKind == JsonValueKind.Object)
			{
				foreach (var p in e.EnumerateObject())
					errors[p.Name] = p.Value.ValueKind == JsonValueKind.Array ? p.Value.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToArray() : [];
			}
			if (errors.Count > 0)
				detail = string.Join(" ", errors.Values.SelectMany(v => v).Distinct());
			string[]? args = root.TryGetProperty("args", out var a) && a.ValueKind == JsonValueKind.Array
				? a.EnumerateArray().Select(x => x.ToString()).ToArray()
				: null;
			// Con errores por campo se muestran esos textos (los de la validación), no el genérico del code.
			return (errors.Count > 0 ? null : code, detail, errors, args);
		}
		catch (JsonException)
		{
			return (null, null, Empty, null);
		}
	}

	private static string? Str(JsonElement root, string name) =>
		root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
