using Quorum.Model.Comun;
using Quorum.Services.Comun;

namespace Quorum.UnitTests.Comun;

public class CalendarioLaboralTests
{
	// Semana del lunes 13 al domingo 19 de julio de 2026.
	private static readonly DateOnly Lunes = new(2026, 7, 13);
	private static readonly DateOnly Domingo = new(2026, 7, 19);

	[Fact]
	public void Una_semana_sin_novedades_tiene_cinco_dias_habiles()
	{
		var dias = CalendarioLaboralCalculo.Calcular(Lunes, Domingo, WorkDays.MondayToFriday, 8m, [], []);
		Assert.Equal(7, dias.Count);
		Assert.Equal(5, dias.Count(d => d.EsHabil));
		Assert.Equal(40m, dias.Sum(d => d.HorasEsperadas));
		Assert.Equal(TipoDia.NoLaborable, dias[^1].Tipo);
	}

	[Fact]
	public void Un_feriado_nacional_no_es_habil()
	{
		var dias = CalendarioLaboralCalculo.Calcular(Lunes, Domingo, WorkDays.MondayToFriday, 8m, [new FeriadoCalendario(Lunes.AddDays(2), "Feriado")], []);
		Assert.Equal(TipoDia.Feriado, dias[2].Tipo);
		Assert.Equal("Feriado", dias[2].Detalle);
		Assert.Equal(32m, dias.Sum(d => d.HorasEsperadas));
	}

	[Theory]
	[InlineData("Córdoba", TipoDia.Feriado)]
	[InlineData("córdoba", TipoDia.Feriado)]
	[InlineData("Mendoza", TipoDia.Habil)]
	[InlineData(null, TipoDia.Habil)]
	public void Un_feriado_provincial_solo_aplica_en_su_provincia(string? provincia, TipoDia esperado)
	{
		var feriado = new FeriadoCalendario(Lunes, "Feriado provincial", "Córdoba");
		var dias = CalendarioLaboralCalculo.Calcular(Lunes, Lunes, WorkDays.MondayToFriday, 8m, [feriado], [], provincia);
		Assert.Equal(esperado, dias[0].Tipo);
	}

	[Fact]
	public void Las_ausencias_de_dia_completo_y_medio_dia_descuentan_horas()
	{
		var ausencias = new[]
		{
			new AusenciaCalendario(Lunes, Lunes.AddDays(1), false, "Vacaciones"),
			new AusenciaCalendario(Lunes.AddDays(3), Lunes.AddDays(3), true, "Examen"),
		};
		var dias = CalendarioLaboralCalculo.Calcular(Lunes, Domingo, WorkDays.MondayToFriday, 8m, [], ausencias);
		Assert.Equal(TipoDia.Ausencia, dias[0].Tipo);
		Assert.Equal(TipoDia.Ausencia, dias[1].Tipo);
		Assert.Equal(TipoDia.MedioDia, dias[3].Tipo);
		Assert.Equal(4m, dias[3].HorasEsperadas);
		Assert.Equal(20m, dias.Sum(d => d.HorasEsperadas));
		Assert.Equal(2.5m, dias.Sum(d => d.FraccionHabil));
	}

	[Fact]
	public void El_feriado_gana_sobre_la_ausencia()
	{
		var dias = CalendarioLaboralCalculo.Calcular(Lunes, Lunes, WorkDays.MondayToFriday, 8m,
			[new FeriadoCalendario(Lunes, "Feriado")], [new AusenciaCalendario(Lunes, Lunes, false, "Vacaciones")]);
		Assert.Equal(TipoDia.Feriado, dias[0].Tipo);
	}

	[Fact]
	public void Antes_del_ingreso_y_despues_del_egreso_no_cuenta()
	{
		var dias = CalendarioLaboralCalculo.Calcular(Lunes, Domingo, WorkDays.MondayToFriday, 8m, [], [], ingreso: Lunes.AddDays(1), egreso: Lunes.AddDays(3));
		Assert.Equal(TipoDia.FueraDeVinculo, dias[0].Tipo);
		Assert.Equal(TipoDia.FueraDeVinculo, dias[4].Tipo);
		Assert.Equal(3, dias.Count(d => d.EsHabil));
	}

	[Fact]
	public void Una_semana_laboral_de_lunes_a_sabado_cuenta_el_sabado()
	{
		var semana = WorkDays.MondayToFriday | WorkDays.Saturday;
		var dias = CalendarioLaboralCalculo.Calcular(Lunes, Domingo, semana, 6m, [], []);
		Assert.Equal(6, dias.Count(d => d.EsHabil));
		Assert.Equal(36m, dias.Sum(d => d.HorasEsperadas));
	}

	[Fact]
	public void Un_rango_invertido_no_tiene_dias()
	{
		Assert.Empty(CalendarioLaboralCalculo.Calcular(Domingo, Lunes, WorkDays.MondayToFriday, 8m, [], []));
	}
}
