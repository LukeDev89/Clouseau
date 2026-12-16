namespace Quorum.Web.Servicios;

/// <summary>
/// Título y subtítulo de la barra superior. Cada página lo fija con el componente <c>&lt;QEncabezado Titulo="..." Subtitulo="..." /&gt;</c>
/// (opcional <c>Volver</c> para el botón de volver).
/// </summary>
public sealed class EncabezadoPagina
{
	public string? Titulo { get; private set; }
	public string? Subtitulo { get; private set; }
	public string? Volver { get; private set; }

	public event Action? Cambio;

	public void Fijar(string? titulo, string? subtitulo = null, string? volver = null)
	{
		if (Titulo == titulo && Subtitulo == subtitulo && Volver == volver)
			return;
		Titulo = titulo;
		Subtitulo = subtitulo;
		Volver = volver;
		Cambio?.Invoke();
	}
}
