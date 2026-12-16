using Quorum.Services.Seguridad;

namespace Quorum.UnitTests.Seguridad;

public class VisibilityRulesTests
{
	private static readonly DateOnly Hoy = new(2026, 6, 15);
	private static readonly DateOnly Antes = new(2025, 1, 1);

	private readonly Guid _gerente = Guid.NewGuid();
	private readonly Guid _lider = Guid.NewGuid();
	private readonly Guid _dev1 = Guid.NewGuid();
	private readonly Guid _dev2 = Guid.NewGuid();
	private readonly Guid _ajeno = Guid.NewGuid();

	private VisibilityData Organigrama(
		IReadOnlyCollection<(Guid, Guid?)>? teams = null,
		IReadOnlyCollection<(Guid, Guid, DateOnly, DateOnly?)>? members = null,
		IReadOnlyCollection<(Guid, Guid?)>? projects = null,
		IReadOnlyCollection<(Guid, Guid, DateOnly, DateOnly?)>? assignments = null) =>
		new(
			[(_gerente, null), (_lider, _gerente), (_dev1, _lider), (_dev2, _lider), (_ajeno, null)],
			teams ?? [],
			members ?? [],
			projects ?? [],
			assignments ?? []);

	[Fact]
	public void El_administrador_ve_a_todos()
	{
		var scope = VisibilityRules.Compute(true, null, Hoy, Organigrama());
		Assert.True(scope.All);
		Assert.True(scope.Includes(_ajeno));
	}

	[Fact]
	public void Sin_persona_vinculada_no_ve_a_nadie()
	{
		var scope = VisibilityRules.Compute(false, null, Hoy, Organigrama());
		Assert.False(scope.All);
		Assert.False(scope.Includes(_dev1));
	}

	[Fact]
	public void El_gerente_ve_toda_la_cadena_de_reporte()
	{
		var scope = VisibilityRules.Compute(false, _gerente, Hoy, Organigrama());
		Assert.True(scope.IncludesInTeam(_lider));
		Assert.True(scope.IncludesInTeam(_dev1));
		Assert.True(scope.IncludesInTeam(_dev2));
		Assert.False(scope.Includes(_ajeno));
	}

	[Fact]
	public void Se_ve_a_si_mismo_pero_no_forma_parte_de_su_equipo()
	{
		var scope = VisibilityRules.Compute(false, _lider, Hoy, Organigrama());
		Assert.True(scope.Includes(_lider));
		Assert.False(scope.IncludesInTeam(_lider));
		Assert.False(scope.Includes(_gerente));
		Assert.Contains(_lider, scope.PersonIds);
	}

	[Fact]
	public void Un_colaborador_sin_gente_solo_se_ve_a_si_mismo()
	{
		var scope = VisibilityRules.Compute(false, _dev1, Hoy, Organigrama());
		Assert.Empty(scope.Team);
		Assert.True(scope.Includes(_dev1));
		Assert.False(scope.Includes(_dev2));
	}

	[Fact]
	public void Un_ciclo_en_la_cadena_de_managers_no_cuelga()
	{
		var a = Guid.NewGuid();
		var b = Guid.NewGuid();
		var data = new VisibilityData([(a, b), (b, a)], [], [], [], []);
		var scope = VisibilityRules.Compute(false, a, Hoy, data);
		Assert.Equal([b], scope.Team);
	}

	[Fact]
	public void El_lider_de_equipo_ve_a_los_miembros_vigentes()
	{
		var equipo = Guid.NewGuid();
		var data = Organigrama(
			teams: [(equipo, _ajeno)],
			members: [(equipo, _dev1, Antes, null), (equipo, _dev2, Antes, Hoy.AddDays(-1))]);
		var scope = VisibilityRules.Compute(false, _ajeno, Hoy, data);
		Assert.True(scope.IncludesInTeam(_dev1));
		Assert.False(scope.IncludesInTeam(_dev2));
	}

	[Fact]
	public void El_gestor_de_proyecto_ve_a_los_asignados_vigentes()
	{
		var proyecto = Guid.NewGuid();
		var otroProyecto = Guid.NewGuid();
		var data = Organigrama(
			projects: [(proyecto, _ajeno), (otroProyecto, _gerente)],
			assignments: [(proyecto, _dev1, Antes, null), (proyecto, _dev2, Hoy.AddDays(10), null), (otroProyecto, _lider, Antes, null)]);
		var scope = VisibilityRules.Compute(false, _ajeno, Hoy, data);
		Assert.True(scope.IncludesInTeam(_dev1));
		Assert.False(scope.IncludesInTeam(_dev2));
		Assert.False(scope.IncludesInTeam(_lider));
	}
}
