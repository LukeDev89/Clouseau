using MudBlazor;

namespace Quorum.Web.Components;

/// <summary>Atajos de diálogos de Quorum.</summary>
public static class DialogsExtensions
{
	/// <summary>Opciones de los formularios en diálogo (título h5 with ícono, X a la derecha).</summary>
	public static readonly DialogOptions Form = new() { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = true, BackdropClick = false };

	public static readonly DialogOptions FormWidth = new() { MaxWidth = MaxWidth.Medium, FullWidth = true, CloseButton = true, BackdropClick = false };

	/// <summary>Requires confirmación. True si el user aceptó.</summary>
	public static async Task<bool> ConfirmAsync(this IDialogService dialogs, string title, string text, string? acceptText = null, bool danger = false)
	{
		var parameters = new DialogParameters<QConfirmDialog>
		{
			{ x => x.Title, title },
			{ x => x.Text, text },
			{ x => x.AcceptText, acceptText },
			{ x => x.Danger, danger },
		};
		var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = false, BackdropClick = false };
		var dialog = await dialogs.ShowAsync<QConfirmDialog>(title, parameters, options);
		var result = await dialog.Result;
		return result is { Canceled: false };
	}
}
