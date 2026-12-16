using MudBlazor;

namespace Quorum.Web.Componentes;

/// <summary>Atajos de diálogos de Quorum.</summary>
public static class DialogosExtensions
{
	/// <summary>Opciones de los formularios en diálogo (título h5 con ícono, X a la derecha).</summary>
	public static readonly DialogOptions Formulario = new() { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = true, BackdropClick = false };

	public static readonly DialogOptions FormularioAncho = new() { MaxWidth = MaxWidth.Medium, FullWidth = true, CloseButton = true, BackdropClick = false };

	/// <summary>Pide confirmación. True si el usuario aceptó.</summary>
	public static async Task<bool> ConfirmarAsync(this IDialogService dialogs, string titulo, string texto, string? textoAceptar = null, bool peligro = false)
	{
		var parameters = new DialogParameters<QDialogoConfirmacion>
		{
			{ x => x.Titulo, titulo },
			{ x => x.Texto, texto },
			{ x => x.TextoAceptar, textoAceptar },
			{ x => x.Peligro, peligro },
		};
		var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = false, BackdropClick = false };
		var dialog = await dialogs.ShowAsync<QDialogoConfirmacion>(titulo, parameters, options);
		var result = await dialog.Result;
		return result is { Canceled: false };
	}
}
