using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Common;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Services.Security;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Security;

[Collection(ApiCollection.Name)]
public class VisibilityTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Scope_combines_chain_team_and_projects()
	{
		var (manager, managerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var report = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: manager.Id));
		var grandchild = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: report.Id));
		var member = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var assigned = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var foreign = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		await _api.WithDbAsync(db => TestData.TeamAsync(db, manager.Id, member.Id));
		await _api.WithDbAsync(db => TestData.ProjectAsync(db, manager.Id, assigned.Id));

		await using var scope = _api.Services.CreateAsyncScope();
		var scopeManager = await scope.ServiceProvider.GetRequiredService<IVisibilityService>().GetScopeForUserAsync(managerUser.Id);
		Assert.False(scopeManager.All);
		Assert.True(scopeManager.IncludesInTeam(report.Id));
		Assert.True(scopeManager.IncludesInTeam(grandchild.Id));
		Assert.True(scopeManager.IncludesInTeam(member.Id));
		Assert.True(scopeManager.IncludesInTeam(assigned.Id));
		Assert.False(scopeManager.Includes(foreign.Id));
		Assert.True(scopeManager.Includes(manager.Id));
	}

	[Fact]
	public async Task Person_picker_respects_visibility_without_directory()
	{
		// Sin People.View (el directory) el selector muestra only a la propia person y a su people.
		var (manager, managerUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Collaborator));
		var report = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: manager.Id));
		var foreign = await _api.WithDbAsync(db => TestData.PersonAsync(db));

		var (client, _) = await _api.LoginAsync(managerUser.UserName, TestData.DefaultPassword);
		var visible = (await client.GetFromJsonAsync<List<LookupItem>>("/api/lookups/people?take=100"))!;
		Assert.Contains(visible, p => p.Id == report.Id);
		Assert.Contains(visible, p => p.Id == manager.Id);
		Assert.DoesNotContain(visible, p => p.Id == foreign.Id);

		// El administrator ve a all.
		var admin = await _api.AdminAsync();
		var all = (await admin.GetFromJsonAsync<List<LookupItem>>($"/api/lookups/people?search={foreign.FirstName}"))!;
		Assert.Contains(all, p => p.Id == foreign.Id);
	}
}
