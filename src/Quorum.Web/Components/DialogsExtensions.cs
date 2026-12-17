using MudBlazor;

namespace Quorum.Web.Components;

/// <summary>Quorum dialog shortcuts.</summary>
public static class DialogsExtensions
{
	/// <summary>Options for forms in a dialog (h5 title with icon, X on the right).</summary>
	public static readonly DialogOptions Form = new() { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = true, BackdropClick = false };

	public static readonly DialogOptions FormWidth = new() { MaxWidth = MaxWidth.Medium, FullWidth = true, CloseButton = true, BackdropClick = false };

	/// <summary>Asks for confirmation. True if the user accepted.</summary>
	public static async Task<bool> ConfirmAsync(this IDialogService dialogs, string title, string text, string? acceptText = null, bool danger = false,
		string? cancelText = null)
	{
		var parameters = new DialogParameters<QConfirmDialog>
		{
			{ x => x.Title, title },
			{ x => x.Text, text },
			{ x => x.AcceptText, acceptText },
			{ x => x.Danger, danger },
			{ x => x.CancelText, cancelText },
		};
		var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = false, BackdropClick = false };
		var dialog = await dialogs.ShowAsync<QConfirmDialog>(title, parameters, options);
		var result = await dialog.Result;
		return result is { Canceled: false };
	}
}
