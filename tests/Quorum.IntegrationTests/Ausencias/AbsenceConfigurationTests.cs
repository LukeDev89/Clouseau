using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Ausencias;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Testing;
using static Quorum.IntegrationTests.Ausencias.AbsenceTestHelpers;

namespace Quorum.IntegrationTests.Ausencias;

[Collection(ApiCollection.Name)]
public class AbsenceConfigurationTests(ApiFixture fixture) : IAsyncLifetime
{
	private readonly QuorumApiFactory _api = fixture.Api;

	public Task InitializeAsync() => Task.CompletedTask;

	public Task DisposeAsync() => CleanupAsync(_api);

	private async Task<HttpClient> HrAsync()
	{
		var hr = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Rrhh));
		return (await _api.LoginAsync(hr.User.UserName, TestData.DefaultPassword)).Client;
	}

	[Fact]
	public async Task A_collaborator_cannot_configure()
	{
		var (_, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/absences/types", new AbsenceTypeDto { Name = "X" })).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/absences/holidays", new HolidayDto { Date = FutureMonday, Name = "X" })).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/absences/holidays/import/2028", null)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/absences/balances?absenceTypeId={Guid.NewGuid()}&year=2028")).StatusCode);
		// Reading types and holidays is open.
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/absences/types")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/absences/holidays?year=2026")).StatusCode);
	}

	[Fact]
	public async Task Types_can_be_created_edited_and_deleted_while_unused()
	{
		var hr = await HrAsync();
		var name = TestData.Unique("Licencia");
		var created = (await (await hr.PostAsJsonAsync("/api/absences/types", new AbsenceTypeDto
		{
			Name = name,
			AnnualAllowanceDays = 14,
			AllowanceStartsMonth = 5,
			AllowPastDates = true,
			HelperMessage = "Pedila con tiempo",
			Color = "#10B981",
		})).Content.ReadFromJsonAsync<AbsenceTypeDto>())!;
		Assert.True(created.AllowPastDates);
		Assert.Equal(5, created.AllowanceStartsMonth);

		var duplicated = await hr.PostAsJsonAsync("/api/absences/types", new AbsenceTypeDto { Name = name.ToUpperInvariant() });
		await Problemas.AssertProblemaAsync(duplicated, HttpStatusCode.Conflict, ErrorCodes.Absences.TypeNameDuplicated);
		var invalid = await hr.PostAsJsonAsync("/api/absences/types", new AbsenceTypeDto { Name = TestData.Unique("T"), AllowanceStartsMonth = 13 });
		Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

		created.IsActive = false;
		var updated = (await (await hr.PutAsJsonAsync($"/api/absences/types/{created.Id}", created)).Content.ReadFromJsonAsync<AbsenceTypeDto>())!;
		Assert.False(updated.IsActive);
		var active = (await hr.GetFromJsonAsync<List<AbsenceTypeDto>>("/api/absences/types"))!;
		Assert.DoesNotContain(active, t => t.Id == created.Id);

		Assert.Equal(HttpStatusCode.NoContent, (await hr.DeleteAsync($"/api/absences/types/{created.Id}")).StatusCode);
	}

	[Fact]
	public async Task A_type_in_use_cannot_be_deleted()
	{
		var (_, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);
		var type = await TypeAsync(_api);
		await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday);
		var hr = await HrAsync();
		await Problemas.AssertProblemaAsync(await hr.DeleteAsync($"/api/absences/types/{type.Id}"), HttpStatusCode.Conflict, ErrorCodes.Absences.TypeInUse);
	}

	[Fact]
	public async Task Bulk_load_carry_over_and_adjustments_update_the_balances()
	{
		var hr = await HrAsync();
		var (person, user) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var type = await TypeAsync(_api, t => t.AnnualAllowanceDays = 14);
		var (client, _) = await _api.LoginAsync(user.UserName, TestData.DefaultPassword);

		var bulk = (await (await hr.PostAsJsonAsync("/api/absences/balances/bulk", new BulkAllowanceRequest { AbsenceTypeId = type.Id, Year = 2028, AllowanceDays = 10 }))
			.Content.ReadFromJsonAsync<BulkOperationResultDto>())!;
		Assert.True(bulk.Created > 0);
		var again = (await (await hr.PostAsJsonAsync("/api/absences/balances/bulk", new BulkAllowanceRequest { AbsenceTypeId = type.Id, Year = 2028, AllowanceDays = 12 }))
			.Content.ReadFromJsonAsync<BulkOperationResultDto>())!;
		Assert.Equal(0, again.Created + again.Updated);
		var overwrite = (await (await hr.PostAsJsonAsync("/api/absences/balances/bulk", new BulkAllowanceRequest { AbsenceTypeId = type.Id, Year = 2028, AllowanceDays = 12, Overwrite = true }))
			.Content.ReadFromJsonAsync<BulkOperationResultDto>())!;
		Assert.True(overwrite.Updated > 0);

		// Takes 5 days in 2028 (approved by HR): 7 left, 3 carried over with the cap.
		var request = await CreateOkAsync(client, type.Id, FutureMonday, FutureMonday.AddDays(4));
		await DecideAsync(hr, true, null, request.Id);
		var carry = await hr.PostAsJsonAsync("/api/absences/balances/carry-over", new CarryOverRequest { AbsenceTypeId = type.Id, FromYear = 2028, MaxDays = 3 });
		Assert.True(carry.IsSuccessStatusCode, await carry.Content.ReadAsStringAsync());

		var adjust = await hr.PostAsJsonAsync("/api/absences/balances/adjust", new BalanceAdjustmentRequest { PersonId = person.Id, AbsenceTypeId = type.Id, Year = 2029, Days = -1.5m, Note = "Día tomado a cuenta" });
		var row = (await adjust.Content.ReadFromJsonAsync<AbsenceBalanceRowDto>())!;
		Assert.Equal(14m, row.AllowanceDays);
		Assert.Equal(3m, row.CarriedOverDays);
		Assert.Equal(-1.5m, row.AdjustmentDays);
		Assert.Equal(15.5m, row.Available);

		var page = (await hr.GetFromJsonAsync<PagedResult<AbsenceBalanceRowDto>>($"/api/absences/balances?absenceTypeId={type.Id}&year=2028&search={person.FirstName}"))!;
		var current = Assert.Single(page.Items);
		Assert.Equal(12m, current.AllowanceDays);
		Assert.Equal(5m, current.ApprovedDays);
		Assert.Equal(7m, current.Available);

		var history = (await hr.GetFromJsonAsync<List<BalanceAdjustmentDto>>($"/api/absences/balances/adjustments?personId={person.Id}&absenceTypeId={type.Id}&year=2029"))!;
		Assert.Equal("Día tomado a cuenta", Assert.Single(history).Note);

		var noNote = await hr.PostAsJsonAsync("/api/absences/balances/adjust", new BalanceAdjustmentRequest { PersonId = person.Id, AbsenceTypeId = type.Id, Year = 2029, Days = 1 });
		Assert.Equal(HttpStatusCode.BadRequest, noNote.StatusCode);
	}

	[Fact]
	public async Task Holidays_can_be_managed_and_imported_once()
	{
		var hr = await HrAsync();
		var province = TestData.Unique("Provincia");
		var created = (await (await hr.PostAsJsonAsync("/api/absences/holidays", new HolidayDto { Date = new DateOnly(2028, 9, 4), Name = "Feriado local", Province = province }))
			.Content.ReadFromJsonAsync<HolidayDto>())!;
		await Problemas.AssertProblemaAsync(await hr.PostAsJsonAsync("/api/absences/holidays", new HolidayDto { Date = new DateOnly(2028, 9, 4), Name = "Otro", Province = province }),
			HttpStatusCode.Conflict, ErrorCodes.Absences.HolidayDuplicated);
		created.Name = "Feriado local renombrado";
		var updated = (await (await hr.PutAsJsonAsync($"/api/absences/holidays/{created.Id}", created)).Content.ReadFromJsonAsync<HolidayDto>())!;
		Assert.Equal("Feriado local renombrado", updated.Name);

		var years = (await hr.GetFromJsonAsync<List<int>>("/api/absences/holidays/importable-years"))!;
		Assert.Contains(2028, years);
		var first = (await (await hr.PostAsync("/api/absences/holidays/import/2028", null)).Content.ReadFromJsonAsync<HolidayImportResultDto>())!;
		Assert.Equal(16, first.Added + first.Skipped);
		var second = (await (await hr.PostAsync("/api/absences/holidays/import/2028", null)).Content.ReadFromJsonAsync<HolidayImportResultDto>())!;
		Assert.Equal(0, second.Added);
		await Problemas.AssertProblemaAsync(await hr.PostAsync("/api/absences/holidays/import/2035", null), HttpStatusCode.NotFound, ErrorCodes.Absences.NoHolidaysForYear);

		var list = (await hr.GetFromJsonAsync<List<HolidayDto>>($"/api/absences/holidays?year=2028&province={Uri.EscapeDataString(province)}"))!;
		Assert.Contains(list, h => h.Id == created.Id);
		Assert.Contains(list, h => h.Date == new DateOnly(2028, 12, 25) && h.Province == null);

		Assert.Equal(HttpStatusCode.NoContent, (await hr.DeleteAsync($"/api/absences/holidays/{created.Id}")).StatusCode);
	}
}
