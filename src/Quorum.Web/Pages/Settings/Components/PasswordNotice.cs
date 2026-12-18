using Microsoft.Extensions.Localization;
using MudBlazor;
using Quorum.Web.Components;

namespace Quorum.Web.Pages.Settings.Components;

/// <summary>Tells the administrator where the password of a new user (or a reset one) went: by mail, or on screen if it could not be sent.</summary>
public static class PasswordNotice
{
	public static async Task ShowAsync(IDialogService dialogs, ISnackbar snackbar, IStringLocalizer<Quorum.Web.Resources.Settings> l,
		string title, string userName, string? generatedPassword, bool emailQueued, string? doneText = null)
	{
		if (generatedPassword is { } password)
		{
			var parameters = new DialogParameters<GeneratedPasswordDialog>
			{
				{ x => x.Title, title },
				{ x => x.UserName, userName },
				{ x => x.Password, password },
			};
			var dialog = await dialogs.ShowAsync<GeneratedPasswordDialog>(title, parameters, DialogsExtensions.Form);
			await dialog.Result;
		}
		else if (emailQueued)
			snackbar.Add(l["PasswordSentByMail"], Severity.Success);
		else if (doneText is not null)
			snackbar.Add(doneText, Severity.Success);
	}
}
