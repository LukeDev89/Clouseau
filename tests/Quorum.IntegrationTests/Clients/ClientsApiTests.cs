using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Contracts.Clients;
using Quorum.Contracts.Common;
using Quorum.Contracts.People;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Clients;

[Collection(ApiCollection.Name)]
public class ClientsApiTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	private async Task<HttpClient> LoginAsAsync(params string[] roles)
	{
		var user = await _api.WithDbAsync(db => TestData.UserAsync(db, roles: roles));
		return (await _api.LoginAsync(user.UserName, TestData.DefaultPassword)).Client;
	}

	private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
	{
		Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
		return (await response.Content.ReadFromJsonAsync<T>())!;
	}

	[Fact]
	public async Task Client_with_contacts_contract_and_rates()
	{
		var admin = await _api.AdminAsync();
		var client = await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clients", new SaveClientRequest { Name = TestData.Unique("Cliente"), Industry = "Banca" }));
		await ReadAsync<ClientContactDto>(await admin.PostAsJsonAsync($"/api/clients/{client.Id}/contacts",
			new SaveContactRequest { Name = "Laura", Email = "laura@cliente.test", ReceivesServiceReport = true }));

		var contract = await ReadAsync<ContractDto>(await admin.PostAsJsonAsync($"/api/clients/{client.Id}/contracts", new SaveContractRequest
		{
			Name = "Bolsa de horas 2026",
			Code = "BH-26",
			StartDate = new DateOnly(2026, 1, 1),
			BillingMode = BillingModes.TimeAndMaterials,
			Currency = "USD",
			MonthlyHours = 160m,
			FixedAmount = 999m, // ignored: only fixed price keeps it
		}));
		Assert.Null(contract.FixedAmount);

		var role = (await admin.GetFromJsonAsync<List<JobRoleDto>>("/api/people/job-roles"))!.FirstOrDefault()
			?? await ReadAsync<JobRoleDto>(await admin.PostAsJsonAsync("/api/people/job-roles", new SaveJobRoleRequest { Name = TestData.Unique("Dev") }));
		await ReadAsync<ContractRateDto>(await admin.PostAsJsonAsync($"/api/clients/contracts/{contract.Id}/rates", new SaveContractRateRequest { JobRoleId = role.Id, HourlyRate = 45m }));
		var duplicate = await admin.PostAsJsonAsync($"/api/clients/contracts/{contract.Id}/rates", new SaveContractRateRequest { JobRoleId = role.Id, HourlyRate = 50m });
		await Problems.AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "clients.duplicateRate");

		var detail = (await admin.GetFromJsonAsync<ClientDto>($"/api/clients/{client.Id}"))!;
		Assert.Single(detail.Contacts);
		Assert.Equal(1, detail.Contracts.Single().Rates);
		var full = (await admin.GetFromJsonAsync<ContractDto>($"/api/clients/contracts/{contract.Id}"))!;
		Assert.Equal(45m, full.Rates.Single().HourlyRate);

		await Problems.AssertProblemAsync(await admin.DeleteAsync($"/api/clients/{client.Id}"), HttpStatusCode.Conflict, "clients.inUse");

		var list = (await admin.GetFromJsonAsync<PagedResult<ClientListItemDto>>($"/api/clients?search={client.Name}"))!;
		Assert.Equal(1, list.Items.Single().ActiveContracts);
	}

	[Fact]
	public async Task A_fixed_price_contract_without_amount_is_invalid()
	{
		var admin = await _api.AdminAsync();
		var client = await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clients", new SaveClientRequest { Name = TestData.Unique("Cliente") }));
		var response = await admin.PostAsJsonAsync($"/api/clients/{client.Id}/contracts",
			new SaveContractRequest { Name = "Llave en mano", StartDate = new DateOnly(2026, 1, 1), BillingMode = BillingModes.FixedPrice, Currency = "ARS" });
		await Problems.AssertProblemAsync(response, HttpStatusCode.BadRequest, "general.validation");
	}

	[Fact]
	public async Task Duplicate_client_name_is_rejected()
	{
		var admin = await _api.AdminAsync();
		var name = TestData.Unique("Cliente");
		await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clients", new SaveClientRequest { Name = name }));
		await Problems.AssertProblemAsync(await admin.PostAsJsonAsync("/api/clients", new SaveClientRequest { Name = name.ToUpperInvariant() }), HttpStatusCode.Conflict, "clients.duplicateName");
	}

	[Fact]
	public async Task Permissions_by_role()
	{
		var admin = await _api.AdminAsync();
		var client = await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clients", new SaveClientRequest { Name = TestData.Unique("Cliente") }));
		var contract = new SaveContractRequest { Name = "Abono", StartDate = new DateOnly(2026, 1, 1), BillingMode = BillingModes.Retainer, MonthlyFee = 1000m, Currency = "USD" };

		var collaborator = await LoginAsAsync(QuorumPermissions.Roles.Collaborator);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync("/api/clients")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync("/api/clients/lookup")).StatusCode);

		// The project manager reads the clients of their projects and uses the lookups but does not edit; any other client does not exist for them.
		var (managerPerson, managerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var managed = await _api.WithDbAsync(db => TestData.ProjectAsync(db, managerPerson.Id));
		await _api.WithDbAsync(async db =>
		{
			var project = await db.Set<Quorum.Model.Projects.Project>().SingleAsync(p => p.Id == managed.Id);
			project.ClientId = client.Id;
			await db.SaveChangesAsync();
		});
		var other = await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clients", new SaveClientRequest { Name = TestData.Unique("Cliente") }));
		var manager = (await _api.LoginAsync(managerUser.UserName, TestData.DefaultPassword)).Client;
		Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync($"/api/clients/{other.Id}")).StatusCode);
		var visible = (await manager.GetFromJsonAsync<PagedResult<ClientListItemDto>>("/api/clients?pageSize=200"))!;
		Assert.Contains(visible.Items, c => c.Id == client.Id);
		Assert.DoesNotContain(visible.Items, c => c.Id == other.Id);
		Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync($"/api/clients/{client.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync($"/api/clients/{client.Id}/contracts/lookup")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.PutAsJsonAsync($"/api/clients/{client.Id}", new SaveClientRequest { Name = "X" })).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync($"/api/clients/{client.Id}/contracts", contract)).StatusCode);

		// Finance edits contracts.
		var finance = await LoginAsAsync(QuorumPermissions.Roles.Finance);
		Assert.Equal(HttpStatusCode.OK, (await finance.PostAsJsonAsync($"/api/clients/{client.Id}/contracts", contract)).StatusCode);
	}
}
