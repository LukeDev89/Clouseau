using System.Net.Http.Json;
using Quorum.Contracts.Ausencias;
using Quorum.Model.Ausencias;
using Quorum.Persistence.Context;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Ausencias;

/// <summary>Data and calls shared by the Absences integration tests.</summary>
internal static class AbsenceTestHelpers
{
	/// <summary>Monday 2028-03-06: a week without national holidays, far enough in the future for every test.</summary>
	public static readonly DateOnly FutureMonday = new(2028, 3, 6);

	public static readonly byte[] Pdf = "%PDF-1.4\n%prueba de certificado\n"u8.ToArray();

	public static async Task<AbsenceType> TypeAsync(QuorumApiFactory api, Action<AbsenceType>? configure = null)
	{
		var type = new AbsenceType { Name = TestData.Unique("Tipo"), CountsWorkingDaysOnly = true, Color = "#2563eb" };
		configure?.Invoke(type);
		await api.WithDbAsync(async (QuorumDbContext db) =>
		{
			db.Add(type);
			await db.SaveChangesAsync();
		});
		return type;
	}

	public static Task<HttpResponseMessage> RequestAsync(HttpClient client, Guid typeId, DateOnly start, DateOnly end, bool halfDay = false, Guid? attachment = null, string? comment = null) =>
		client.PostAsJsonAsync("/api/absences/requests", new CreateAbsenceRequest
		{
			AbsenceTypeId = typeId,
			StartDate = start,
			EndDate = end,
			HalfDay = halfDay,
			AttachmentFileId = attachment,
			Comment = comment,
		});

	public static async Task<AbsenceRequestDto> CreateOkAsync(HttpClient client, Guid typeId, DateOnly start, DateOnly end, bool halfDay = false, Guid? attachment = null)
	{
		var response = await RequestAsync(client, typeId, start, end, halfDay, attachment);
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
		return (await response.Content.ReadFromJsonAsync<AbsenceRequestDto>())!;
	}

	public static async Task<UploadedFileDto> UploadAsync(HttpClient client, byte[] content, string name = "certificado.pdf", string contentType = "application/pdf")
	{
		var response = await UploadRawAsync(client, content, name, contentType);
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
		return (await response.Content.ReadFromJsonAsync<UploadedFileDto>())!;
	}

	public static Task<HttpResponseMessage> UploadRawAsync(HttpClient client, byte[] content, string name, string contentType)
	{
		var form = new MultipartFormDataContent();
		var file = new ByteArrayContent(content);
		file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
		form.Add(file, "file", name);
		return client.PostAsync("/api/absences/attachments", form);
	}

	public static async Task<AbsenceDecisionResultDto> DecideAsync(HttpClient client, bool approve, string? comment, params Guid[] ids)
	{
		var response = await client.PostAsJsonAsync("/api/absences/approvals/decide", new DecideAbsencesRequest { Ids = [.. ids], Approve = approve, Comment = comment });
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
		return (await response.Content.ReadFromJsonAsync<AbsenceDecisionResultDto>())!;
	}
}
