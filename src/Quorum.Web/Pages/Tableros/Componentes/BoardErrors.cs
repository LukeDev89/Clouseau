using Microsoft.Extensions.Localization;
using MudBlazor;
using Quorum.Web.Servicios;

namespace Quorum.Web.Pages.Tableros.Componentes;

/// <summary>
/// API errors of the Boards module: the codes "boards.*" are translated with Resources/Tableros (until they are added to Errores); the rest goes
/// through ApiErrors as usual.
/// </summary>
public static class BoardErrors
{
	public static ApiError Show(this ISnackbar snackbar, Exception exception, IStringLocalizer errores, IStringLocalizer boards)
	{
		var error = From(exception, errores, boards);
		snackbar.Add(error.Message, Severity.Error);
		return error;
	}

	public static ApiError From(Exception exception, IStringLocalizer errores, IStringLocalizer boards)
	{
		var error = ApiErrors.From(exception, errores);
		return Text(error.Code, boards) is { } text ? error with { Message = text } : error;
	}

	/// <summary>Text of a "boards.*" code, or null.</summary>
	public static string? Text(string? code, IStringLocalizer boards)
	{
		if (code is null || !code.StartsWith("boards.", StringComparison.Ordinal))
			return null;
		var text = boards[code];
		return text.ResourceNotFound ? null : text.Value;
	}
}
