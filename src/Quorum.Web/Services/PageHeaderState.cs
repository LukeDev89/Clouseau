namespace Quorum.Web.Services;

/// <summary>
/// Título y subtítulo de la barra superior. Each página lo fija with el componente <c>&lt;QPageHeader Title="..." Subtitle="..." /&gt;</c>
/// (optional <c>Back</c> para el botón de back).
/// </summary>
public sealed class PageHeaderState
{
	public string? Title { get; private set; }
	public string? Subtitle { get; private set; }
	public string? Back { get; private set; }

	public event Action? Change;

	public void Pin(string? title, string? subtitle = null, string? back = null)
	{
		if (Title == title && Subtitle == subtitle && Back == back)
			return;
		Title = title;
		Subtitle = subtitle;
		Back = back;
		Change?.Invoke();
	}
}
