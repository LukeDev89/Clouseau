using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Inventario;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Feedback;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Model.Comunicacion;
using Quorum.Services.Inventario;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Inventario;

[Collection(ApiCollection.Name)]
public class InventoryTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private DateOnly Today => DateOnly.FromDateTime(_api.Clock.GetUtcNow().UtcDateTime);

	private async Task<HttpClient> LoginAsync(string userName) => (await _api.LoginAsync(userName, TestData.DefaultPassword)).Client;

	private static SaveAssetRequest Asset(string? code = null, string currency = "USD", decimal? cost = 1200m) => new()
	{
		Code = code ?? TestData.Unique("NB").ToUpperInvariant(),
		Type = AssetKind.Laptop,
		Brand = "Lenovo",
		Model = "ThinkPad T14",
		SerialNumber = TestData.Unique("SN"),
		PurchaseDate = new DateOnly(2026, 1, 10),
		PurchaseCost = cost,
		Currency = currency,
		UsefulLifeMonths = 12,
	};

	[Fact]
	public async Task Asset_assignment_history_and_my_equipment()
	{
		var (person, personUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var other = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var (_, hrUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Rrhh));
		var hr = await LoginAsync(hrUser.UserName);
		var collaborator = await LoginAsync(personUser.UserName);

		var asset = await hr.PostOkAsync<AssetDto>("/api/inventario/assets", Asset());
		Assert.Equal(AssetState.Available, asset.Status);
		Assert.Equal(100m, asset.MonthlyDepreciation);
		await Problemas.AssertProblemaAsync(await hr.PostAsJsonAsync("/api/inventario/assets", Asset(asset.Code.ToLowerInvariant())), HttpStatusCode.Conflict, ErrorCodes.Inventory.DuplicateCode);

		var assigned = await hr.PostOkAsync<AssetDto>($"/api/inventario/assets/{asset.Id}/assign",
			new AssignAssetRequest { PersonId = person.Id, From = Today, Notes = "Con cargador" });
		Assert.Equal(AssetState.Assigned, assigned.Status);
		Assert.Equal(person.Id, assigned.AssignedPersonId);
		Assert.Contains(assigned.Timeline, e => e.Type == AssetEventType.Assigned);
		Assert.True(await _api.WithDbAsync(db => db.Set<Notification>().AnyAsync(n => n.UserId == personUser.Id && n.Kind == "inventory.assetAssigned")));
		await Problemas.AssertProblemaAsync(
			await hr.PostAsJsonAsync($"/api/inventario/assets/{asset.Id}/assign", new AssignAssetRequest { PersonId = other.Id, From = Today }),
			HttpStatusCode.Conflict, ErrorCodes.Inventory.AssetNotAvailable);

		// The collaborator sees their equipment but not the inventory.
		var mine = await collaborator.GetOkAsync<MyEquipmentDto>("/api/inventario/mine");
		Assert.Contains(mine.Assets, a => a.Id == asset.Id);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync("/api/inventario/assets")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.PostAsJsonAsync("/api/inventario/assets", Asset())).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync($"/api/inventario/people/{other.Id}/equipment")).StatusCode);

		var returned = await hr.PostOkAsync<AssetDto>($"/api/inventario/assets/{asset.Id}/return",
			new ReturnAssetRequest { Date = Today, Status = AssetState.Repair, Notes = "Pantalla rota" });
		Assert.Equal(AssetState.Repair, returned.Status);
		Assert.Null(returned.AssignedPersonId);
		var assignment = Assert.Single(returned.Assignments);
		Assert.Equal(Today, assignment.To);
		Assert.DoesNotContain((await collaborator.GetOkAsync<MyEquipmentDto>("/api/inventario/mine")).Assets, a => a.Id == asset.Id);

		// With history it is retired, not deleted.
		await Problemas.AssertProblemaAsync(await hr.DeleteAsync($"/api/inventario/assets/{asset.Id}"), HttpStatusCode.Conflict, ErrorCodes.Inventory.AssetHasHistory);
		var noted = await hr.PostOkAsync<AssetDto>($"/api/inventario/assets/{asset.Id}/notes", new AddAssetNoteRequest { Notes = "Enviada al service" });
		Assert.Contains(noted.Timeline, e => e.Type == AssetEventType.Note);

		var list = await hr.GetOkAsync<PagedResult<AssetListItemDto>>($"/api/inventario/assets?search={asset.Code}");
		Assert.Equal(AssetState.Repair, Assert.Single(list.Items).Status);
	}

	[Fact]
	public async Task Subscription_seats_and_renewal_reminder()
	{
		var a = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var b = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var (_, hrUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Rrhh));
		var hr = await LoginAsync(hrUser.UserName);

		var subscription = await hr.PostOkAsync<SubscriptionDto>("/api/inventario/subscriptions", new SaveSubscriptionRequest
		{
			Name = TestData.Unique("Office"),
			Vendor = "Microsoft",
			Seats = 1,
			Cost = 240m,
			Currency = "USD",
			BillingPeriod = SubscriptionBillingPeriod.Annual,
			StartDate = Today.AddMonths(-11),
			RenewalDate = Today.AddDays(10),
		});
		Assert.Equal(20m, subscription.MonthlyCost);
		Assert.True(subscription.RenewalSoon);

		var withSeat = await hr.PostOkAsync<SubscriptionDto>($"/api/inventario/subscriptions/{subscription.Id}/seats", new AssignSeatRequest { PersonId = a.Id, From = Today });
		Assert.Equal(1, withSeat.UsedSeats);
		await Problemas.AssertProblemaAsync(
			await hr.PostAsJsonAsync($"/api/inventario/subscriptions/{subscription.Id}/seats", new AssignSeatRequest { PersonId = b.Id, From = Today }),
			HttpStatusCode.Conflict, ErrorCodes.Inventory.NoSeatsAvailable);

		var soon = await hr.GetOkAsync<PagedResult<SubscriptionListItemDto>>("/api/inventario/subscriptions?renewalSoon=true&pageSize=100");
		Assert.Contains(soon.Items, s => s.Id == subscription.Id);

		// The reminder notifies who edits the inventory once per renewal date.
		await using (var scope = _api.Services.CreateAsyncScope())
		{
			var reminder = scope.ServiceProvider.GetRequiredService<ISubscriptionRenewalReminder>();
			Assert.True(await reminder.SendDueRemindersAsync() >= 1);
			await reminder.SendDueRemindersAsync();
		}
		var reminders = await _api.WithDbAsync(db => db.Set<Notification>().CountAsync(n => n.UserId == hrUser.Id && n.Kind == "inventory.renewalSoon" && n.Title.Contains(subscription.Name)));
		Assert.Equal(1, reminders);

		var renewed = await hr.PostOkAsync<SubscriptionDto>($"/api/inventario/subscriptions/{subscription.Id}/renew");
		Assert.Equal(Today.AddDays(10).AddYears(1), renewed.RenewalDate);
		Assert.False(renewed.RenewalSoon);

		var seat = Assert.Single(withSeat.SeatAssignments);
		var released = await hr.PostOkAsync<SubscriptionDto>($"/api/inventario/subscriptions/{subscription.Id}/seats/{seat.Id}/release", new ReleaseSeatRequest { To = Today });
		Assert.Equal(0, released.UsedSeats);
		await Problemas.AssertProblemaAsync(await hr.DeleteAsync($"/api/inventario/subscriptions/{subscription.Id}"), HttpStatusCode.Conflict, ErrorCodes.Inventory.SubscriptionHasHistory);
	}

	[Fact]
	public async Task Monthly_costs_add_subscriptions_and_depreciation()
	{
		var (_, financeUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Finanzas));
		var (_, collaboratorUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db));
		var admin = await _api.AdminAsync();
		await admin.PostOkAsync<AssetDto>("/api/inventario/assets", Asset(currency: "CHF", cost: 1200m));
		await admin.PostOkAsync<SubscriptionDto>("/api/inventario/subscriptions", new SaveSubscriptionRequest
		{
			Name = TestData.Unique("IDE"),
			Seats = 5,
			Cost = 2400m,
			Currency = "CHF",
			BillingPeriod = SubscriptionBillingPeriod.Annual,
			StartDate = new DateOnly(2026, 1, 1),
			EndDate = new DateOnly(2026, 1, 31),
		});

		var finance = await LoginAsync(financeUser.UserName);
		var costs = await finance.GetOkAsync<List<InventoryMonthlyCostDto>>("/api/inventario/costs?from=2026-01-01&to=2026-02-01");
		var chf = costs.Where(c => c.Currency == "CHF").ToList();
		Assert.Equal(
			[new InventoryMonthlyCostDto(new DateOnly(2026, 1, 1), "CHF", 200m, 100m), new InventoryMonthlyCostDto(new DateOnly(2026, 2, 1), "CHF", 0m, 100m)],
			chf);

		var collaborator = await LoginAsync(collaboratorUser.UserName);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync("/api/inventario/costs?from=2026-01-01&to=2026-02-01")).StatusCode);
	}
}
