using System.Security.Cryptography;
using Quorum.Model.Settings;

namespace Quorum.Services.Settings;

/// <summary>
/// Stored files (<see cref="StoredFile"/>): avatars, wall and absence attachments, company logo. Computes size and hash,
/// cleans the name and adds the file to the context; the caller saves it together with its own entity (a single transaction).
/// </summary>
public interface IFileStorage
{
	/// <summary>Adds the file to the context (without saving). The name is cleaned (no paths or control characters, max. 200).</summary>
	StoredFile Add(string? fileName, string contentType, byte[] content, string defaultName = "archivo");

	/// <summary>Content of a file, or null if it does not exist.</summary>
	Task<StoredFile?> GetAsync(Guid id, CancellationToken cancellationToken = default);

	/// <summary>Deletes a file (if it exists).</summary>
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

	/// <summary>Name without path parts or control characters (max. 200, keeping the extension).</summary>
	public static string SafeName(string? fileName, string defaultName = "archivo")
	{
		var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/'));
		name = new string(name.Where(c => !char.IsControl(c) && c is not '"' and not '<' and not '>').ToArray()).Trim();
		if (name.Length == 0)
			name = defaultName;
		return name.Length <= MaxNameLength ? name : name[^MaxNameLength..];
	}
}
