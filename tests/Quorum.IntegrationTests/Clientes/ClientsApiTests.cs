using System.Net;
using System.Net.Http.Json;
using Quorum.Contracts.Clientes;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Personas;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Clientes;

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
		var client = await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clientes", new SaveClientRequest { Name = TestData.Unique("Cliente"), Industry = "Banca" }));
		await ReadAsync<ClientContactDto>(await admin.PostAsJsonAsync($"/api/clientes/{client.Id}/contacts",
			new SaveContactRequest { Name = "Laura", Email = "laura@cliente.test", ReceivesServiceReport = true }));

		var contract = await ReadAsync<ContractDto>(await admin.PostAsJsonAsync($"/api/clientes/{client.Id}/contracts", new SaveContractRequest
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

		var role = (await admin.GetFromJsonAsync<List<JobRoleDto>>("/api/personas/job-roles"))!.FirstOrDefault()
			?? await ReadAsync<JobRoleDto>(await admin.PostAsJsonAsync("/api/personas/job-roles", new SaveJobRoleRequest { Name = TestData.Unique("Dev") }));
		await ReadAsync<ContractRateDto>(await admin.PostAsJsonAsync($"/api/clientes/contracts/{contract.Id}/rates", new SaveContractRateRequest { JobRoleId = role.Id, HourlyRate = 45m }));
		var duplicate = await admin.PostAsJsonAsync($"/api/clientes/contracts/{contract.Id}/rates", new SaveContractRateRequest { JobRoleId = role.Id, HourlyRate = 50m });
		await Problemas.AssertProblemaAsync(duplicate, HttpStatusCode.Conflict, "clients.duplicateRate");

		var detail = (await admin.GetFromJsonAsync<ClientDto>($"/api/clientes/{client.Id}"))!;
		Assert.Single(detail.Contacts);
		Assert.Equal(1, detail.Contracts.Single().Rates);
		var full = (await admin.GetFromJsonAsync<ContractDto>($"/api/clientes/contracts/{contract.Id}"))!;
		Assert.Equal(45m, full.Rates.Single().HourlyRate);

		await Problemas.AssertProblemaAsync(await admin.DeleteAsync($"/api/clientes/{client.Id}"), HttpStatusCode.Conflict, "clients.inUse");

		var list = (await admin.GetFromJsonAsync<PagedResult<ClientListItemDto>>($"/api/clientes?search={client.Name}"))!;
		Assert.Equal(1, list.Items.Single().ActiveContracts);
	}

	[Fact]
	public async Task A_fixed_price_contract_without_amount_is_invalid()
	{
		var admin = await _api.AdminAsync();
		var client = await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clientes", new SaveClientRequest { Name = TestData.Unique("Cliente") }));
		var response = await admin.PostAsJsonAsync($"/api/clientes/{client.Id}/contracts",
			new SaveContractRequest { Name = "Llave en mano", StartDate = new DateOnly(2026, 1, 1), BillingMode = BillingModes.FixedPrice, Currency = "ARS" });
		await Problemas.AssertProblemaAsync(response, HttpStatusCode.BadRequest, "general.validacion");
	}

	[Fact]
	public async Task Duplicate_client_name_is_rejected()
	{
		var admin = await _api.AdminAsync();
		var name = TestData.Unique("Cliente");
		await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clientes", new SaveClientRequest { Name = name }));
		await Problemas.AssertProblemaAsync(await admin.PostAsJsonAsync("/api/clientes", new SaveClientRequest { Name = name.ToUpperInvariant() }), HttpStatusCode.Conflict, "clients.duplicateName");
	}

	[Fact]
	public async Task Permissions_by_role()
	{
		var admin = await _api.AdminAsync();
		var client = await ReadAsync<ClientDto>(await admin.PostAsJsonAsync("/api/clientes", new SaveClientRequest { Name = TestData.Unique("Cliente") }));
		var contract = new SaveContractRequest { Name = "Abono", StartDate = new DateOnly(2026, 1, 1), BillingMode = BillingModes.Retainer, MonthlyFee = 1000m, Currency = "USD" };

		var collaborator = await LoginAsAsync(QuorumPermissions.Roles.Colaborador);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync("/api/clientes")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await collaborator.GetAsync("/api/clientes/lookup")).StatusCode);

		// The project manager reads and uses the lookups but does not edit.
		var manager = await LoginAsAsync(QuorumPermissions.Roles.GestorDeProyectos);
		Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync($"/api/clientes/{client.Id}")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync($"/api/clientes/{client.Id}/contracts/lookup")).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.PutAsJsonAsync($"/api/clientes/{client.Id}", new SaveClientRequest { Name = "X" })).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync($"/api/clientes/{client.Id}/contracts", contract)).StatusCode);

		// Finance edits contracts.
		var finance = await LoginAsAsync(QuorumPermissions.Roles.Finanzas);
		Assert.Equal(HttpStatusCode.OK, (await finance.PostAsJsonAsync($"/api/clientes/{client.Id}/contracts", contract)).StatusCode);
	}
}
