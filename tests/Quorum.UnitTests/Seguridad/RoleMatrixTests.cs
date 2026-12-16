using Quorum.Contracts.Seguridad;

namespace Quorum.UnitTests.Seguridad;

public class RoleMatrixTests
{
	[Fact]
	public void Todos_los_permisos_de_la_matriz_existen()
	{
		foreach (var (role, permissions) in QuorumPermissions.RoleMatrix)
			Assert.All(permissions, p => Assert.True(QuorumPermissions.Exists(p), $"{role}: {p} no existe"));
	}

	[Fact]
	public void Los_grupos_cubren_todos_los_permisos_sin_repetir()
	{
		var enGrupos = QuorumPermissions.Groups.SelectMany(g => g.Permissions).ToList();
		Assert.Equal(enGrupos.Count, enGrupos.Distinct().Count());
		Assert.Equal(QuorumPermissions.All.OrderBy(p => p), enGrupos.OrderBy(p => p));
	}

	[Fact]
	public void Los_permisos_tienen_formato_modulo_punto_accion()
	{
		Assert.All(QuorumPermissions.All, p => Assert.Matches(@"^[A-Z][A-Za-z]+\.[A-Z][A-Za-z]+$", p));
	}

	[Fact]
	public void El_administrador_tiene_todos_los_permisos()
	{
		Assert.Equal(QuorumPermissions.All.OrderBy(p => p), QuorumPermissions.RoleMatrix[QuorumPermissions.Roles.Administrador].OrderBy(p => p));
	}

	[Fact]
	public void Los_roles_de_fabrica_tienen_matriz()
	{
		Assert.Equal(QuorumPermissions.Roles.Factory.OrderBy(r => r), QuorumPermissions.RoleMatrix.Keys.OrderBy(r => r));
		Assert.Equal(5, QuorumPermissions.Roles.Factory.Count);
	}

	[Fact]
	public void El_colaborador_solo_tiene_lo_propio()
	{
		Assert.Equal(
			new[]
			{
				QuorumPermissions.Ausencias.Solicitar, QuorumPermissions.Feedback.Propio, QuorumPermissions.Horas.Cargar,
				QuorumPermissions.Incidencias.Reportar, QuorumPermissions.Muro.Publicar,
			}.OrderBy(p => p),
			QuorumPermissions.RoleMatrix[QuorumPermissions.Roles.Colaborador].OrderBy(p => p));
	}

	[Theory]
	[InlineData("Gestor de proyectos", "Horas.Aprobar", true)]
	[InlineData("Gestor de proyectos", "Personas.EditarCostos", false)]
	[InlineData("RRHH", "Ausencias.Aprobar", true)]
	[InlineData("RRHH", "Sistema.Usuarios", false)]
	[InlineData("Finanzas", "Reportes.Rentabilidad", true)]
	[InlineData("Finanzas", "Horas.Aprobar", false)]
	public void Cada_rol_suma_lo_de_su_area(string role, string permission, bool expected)
	{
		Assert.Equal(expected, QuorumPermissions.RoleMatrix[role].Contains(permission));
	}

	[Fact]
	public void Todos_los_roles_incluyen_lo_del_colaborador()
	{
		var colaborador = QuorumPermissions.RoleMatrix[QuorumPermissions.Roles.Colaborador];
		Assert.All(QuorumPermissions.RoleMatrix, kv => Assert.Superset(colaborador.ToHashSet(), kv.Value.ToHashSet()));
	}

	[Fact]
	public void Un_permiso_inventado_no_existe()
	{
		Assert.False(QuorumPermissions.Exists("Horas.Inventar"));
		Assert.True(QuorumPermissions.IsAdministratorRole("Administrador"));
		Assert.False(QuorumPermissions.IsAdministratorRole("RRHH"));
	}
}
