using System.Security.Cryptography;
using Quorum.Model.Sistema;

namespace Quorum.Services.Sistema;

/// <summary>
/// Archivos guardados (<see cref="StoredFile"/>): avatares, adjuntos del muro y de ausencias, logo de la empresa. Calcula tamaño y hash,
/// limpia el nombre y deja el archivo en el contexto; quien lo usa guarda junto con su propia entidad (una sola transacción).
/// </summary>
public interface IFileStorage
{
	/// <summary>Agrega el archivo al contexto (sin guardar). El nombre se limpia (sin rutas ni caracteres de control, máx. 200).</summary>
	StoredFile Add(string? fileName, string contentType, byte[] content, string defaultName = "archivo");

	/// <summary>Contenido de un archivo o null si no existe.</summary>
	Task<StoredFile?> GetAsync(Guid id, CancellationToken cancellationToken = default);

	/// <summary>Borra un archivo (si existe).</summary>
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class FileStorage(QuorumDbContext db) : IFileStorage
{
	public const int MaxNameLength = 200;

	public StoredFile Add(string? fileName, string contentType, byte[] content, string defaultName = "archivo")
	{
		ArgumentNullException.ThrowIfNull(content);
		var file = new StoredFile
		{
			Name = SafeName(fileName, defaultName),
			ContentType = contentType,
			Size = content.LongLength,
			Sha256 = Convert.ToHexStringLower(SHA256.HashData(content)),
			Content = content,
		};
		db.Add(file);
		return file;
	}

	public Task<StoredFile?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
		db.Set<StoredFile>().AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, cancellationToken);

	public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
		db.Set<StoredFile>().Where(f => f.Id == id).ExecuteDeleteAsync(cancellationToken);

	/// <summary>Nombre sin partes de ruta ni caracteres de control (máx. 200, conservando la extensión).</summary>
	public static string SafeName(string? fileName, string defaultName = "archivo")
	{
		var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/'));
		name = new string(name.Where(c => !char.IsControl(c) && c is not '"' and not '<' and not '>').ToArray()).Trim();
		if (name.Length == 0)
			name = defaultName;
		return name.Length <= MaxNameLength ? name : name[^MaxNameLength..];
	}
}
