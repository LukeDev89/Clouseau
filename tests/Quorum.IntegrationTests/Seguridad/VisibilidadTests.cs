using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Comun;
using Quorum.Contracts.Seguridad;
using Quorum.IntegrationTests.Infraestructura;
using Quorum.Services.Seguridad;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Seguridad;

[Collection(ApiCollection.Name)]
public class VisibilidadTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task El_alcance_combina_cadena_equipo_y_proyectos()
	{
		var (gestor, gestorUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.GestorDeProyectos));
		var reporte = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: gestor.Id));
		var nieto = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: reporte.Id));
		var miembro = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var asignado = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		var ajeno = await _api.WithDbAsync(db => TestData.PersonAsync(db));
		await _api.WithDbAsync(db => TestData.TeamAsync(db, gestor.Id, miembro.Id));
		await _api.WithDbAsync(db => TestData.ProjectAsync(db, gestor.Id, asignado.Id));

		await using var scope = _api.Services.CreateAsyncScope();
		var scopeGestor = await scope.ServiceProvider.GetRequiredService<IVisibilityService>().GetScopeForUserAsync(gestorUser.Id);
		Assert.False(scopeGestor.All);
		Assert.True(scopeGestor.IncludesInTeam(reporte.Id));
		Assert.True(scopeGestor.IncludesInTeam(nieto.Id));
		Assert.True(scopeGestor.IncludesInTeam(miembro.Id));
		Assert.True(scopeGestor.IncludesInTeam(asignado.Id));
		Assert.False(scopeGestor.Includes(ajeno.Id));
		Assert.True(scopeGestor.Includes(gestor.Id));
	}

	[Fact]
	public async Task El_selector_de_personas_respeta_la_visibilidad_sin_el_directorio()
	{
		// Sin Personas.Ver (el directorio) el selector muestra solo a la propia persona y a su gente.
		var (gestor, gestorUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Colaborador));
		var reporte = await _api.WithDbAsync(db => TestData.PersonAsync(db, managerId: gestor.Id));
		var ajeno = await _api.WithDbAsync(db => TestData.PersonAsync(db));

		var (client, _) = await _api.LoginAsync(gestorUser.UserName, TestData.DefaultPassword);
		var visibles = (await client.GetFromJsonAsync<List<LookupItem>>("/api/lookups/personas?take=100"))!;
		Assert.Contains(visibles, p => p.Id == reporte.Id);
		Assert.Contains(visibles, p => p.Id == gestor.Id);
		Assert.DoesNotContain(visibles, p => p.Id == ajeno.Id);

		// El administrador ve a todos.
		var admin = await _api.AdminAsync();
		var todos = (await admin.GetFromJsonAsync<List<LookupItem>>($"/api/lookups/personas?search={ajeno.FirstName}"))!;
		Assert.Contains(todos, p => p.Id == ajeno.Id);
	}
}
