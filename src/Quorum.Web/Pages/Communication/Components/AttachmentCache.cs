using Quorum.Contracts.Communication;

namespace Quorum.Web.Pages.Communication.Components;

/// <summary>
/// Images of the attachments as data URLs (the API needs the JWT, so an &lt;img src&gt; cannot point to it directly). Small in-memory
/// cache shared by the whole app.
/// </summary>
public static class AttachmentCache
{
	private const int MaxEntries = 120;
	private static readonly Dictionary<Guid, string> Images = [];
	private static readonly Queue<Guid> Order = new();

	public static async Task<string?> ImageAsync(ICommunicationApi api, AttachmentDto attachment)
	{
		lock (Images)
		{
			if (Images.TryGetValue(attachment.FileId, out var cached))
				return cached;
		}
		try
		{
			using var response = await api.DownloadAttachmentAsync(attachment.FileId);
			if (!response.IsSuccessStatusCode)
				return null;
			var bytes = await response.Content.ReadAsByteArrayAsync();
			var url = $"data:{attachment.ContentType};base64,{Convert.ToBase64String(bytes)}";
			lock (Images)
			{
				if (Images.TryAdd(attachment.FileId, url))
				{
					Order.Enqueue(attachment.FileId);
					while (Order.Count > MaxEntries)
						Images.Remove(Order.Dequeue());
				}
			}
			return url;
		}
		catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or Refit.ApiException)
		{
			return null;
		}
	}
}
