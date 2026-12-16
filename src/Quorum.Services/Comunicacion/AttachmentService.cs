using System.Security.Cryptography;
using Quorum.Contracts.Comunicacion;
using Quorum.Contracts.Errores;
using Quorum.Model.Comunicacion;
using Quorum.Model.Sistema;

namespace Quorum.Services.Comunicacion;

/// <summary>Content of an attachment to download.</summary>
public sealed record AttachmentContent(string Name, string ContentType, byte[] Content, bool Inline);

/// <summary>Attachments of the posts: upload (before publishing) and download with the visibility of the post.</summary>
public interface IAttachmentService
{
	Task<AttachmentDto> UploadAsync(string fileName, string? contentType, Stream content, long length, CancellationToken cancellationToken = default);
	Task<AttachmentContent> DownloadAsync(Guid fileId, CancellationToken cancellationToken = default);
}

/// <summary>Pure rules of the attachments.</summary>
public static class AttachmentRules
{
	private static readonly HashSet<string> PreviewableImages = new(StringComparer.OrdinalIgnoreCase)
	{
		"image/png", "image/jpeg", "image/gif", "image/webp",
	};

	/// <summary>Images the web previews inline. SVG is excluded on purpose (it can carry scripts).</summary>
	public static bool IsPreviewableImage(string? contentType) => contentType is not null && PreviewableImages.Contains(contentType);

	/// <summary>File name without path parts nor control characters (max 200).</summary>
	public static string SafeName(string? fileName)
	{
		var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/'));
		name = new string(name.Where(c => !char.IsControl(c) && c is not '"' and not '<' and not '>').ToArray()).Trim();
		if (name.Length == 0)
			name = "archivo";
		return name.Length <= 200 ? name : name[^200..];
	}

	/// <summary>Content type stored: the declared one when it looks valid, octet-stream otherwise.</summary>
	public static string SafeContentType(string? contentType) =>
		!string.IsNullOrWhiteSpace(contentType) && contentType.Length <= 100 && contentType.Contains('/') && !contentType.Any(char.IsWhiteSpace)
			? contentType.ToLowerInvariant()
			: "application/octet-stream";
}

public sealed class AttachmentService(QuorumDbContext db, IWallAccess access) : IAttachmentService
{
	public async Task<AttachmentDto> UploadAsync(string fileName, string? contentType, Stream content, long length, CancellationToken cancellationToken = default)
	{
		await access.CurrentAsync(cancellationToken);
		if (length > WallLimits.MaxAttachmentBytes)
			throw new ValidationRuleException("El archivo supera los 10 MB.", ErrorCodes.Wall.AttachmentTooLarge);
		using var buffer = new MemoryStream();
		await content.CopyToAsync(buffer, cancellationToken);
		if (buffer.Length > WallLimits.MaxAttachmentBytes)
			throw new ValidationRuleException("El archivo supera los 10 MB.", ErrorCodes.Wall.AttachmentTooLarge);
		if (buffer.Length == 0)
			throw new ValidationRuleException("El archivo está vacío.");
		var bytes = buffer.ToArray();
		var file = new StoredFile
		{
			Name = AttachmentRules.SafeName(fileName),
			ContentType = AttachmentRules.SafeContentType(contentType),
			Size = bytes.LongLength,
			Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
			Content = bytes,
		};
		db.Add(file);
		await db.SaveChangesAsync(cancellationToken);
		return new AttachmentDto(file.Id, file.Name, file.ContentType, file.Size, AttachmentRules.IsPreviewableImage(file.ContentType));
	}

	public async Task<AttachmentContent> DownloadAsync(Guid fileId, CancellationToken cancellationToken = default)
	{
		var viewer = await access.CurrentAsync(cancellationToken);
		var visibleChannels = access.VisibleChannels(viewer).Select(c => c.Id);
		var allowed = await db.Set<PostAttachment>().AnyAsync(a => a.FileId == fileId && a.Post.DeletedAt == null && visibleChannels.Contains(a.Post.ChannelId), cancellationToken)
			|| await db.Set<StoredFile>().AnyAsync(f => f.Id == fileId && f.CreatedBy == viewer.UserId && !db.Set<PostAttachment>().Any(a => a.FileId == f.Id), cancellationToken);
		if (!allowed)
			throw new NotFoundException("El adjunto no existe.", ErrorCodes.Wall.AttachmentNotFound);
		var file = await db.Set<StoredFile>().AsNoTracking().FirstAsync(f => f.Id == fileId, cancellationToken);
		if (file.Content is null)
			throw new NotFoundException("El adjunto no existe.", ErrorCodes.Wall.AttachmentNotFound);
		var image = AttachmentRules.IsPreviewableImage(file.ContentType);
		return new AttachmentContent(file.Name, image ? file.ContentType : "application/octet-stream", file.Content, image);
	}
}
