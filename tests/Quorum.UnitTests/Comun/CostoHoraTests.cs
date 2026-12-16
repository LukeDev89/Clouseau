using Quorum.Model.Personas;
using Quorum.Services.Comun;

namespace Quorum.UnitTests.Comun;

public class CostoHoraTests
{
	[Fact]
	public void Las_horas_mensuales_por_defecto_son_la_jornada_por_21()
	{
		Assert.Equal(168m, CostoHoraCalculo.HorasMensualesPorDefecto(8m));
		Assert.Equal(126m, CostoHoraCalculo.HorasMensualesPorDefecto(6m));
	}

	[Fact]
	public void El_costo_hora_se_redondea_a_cuatro_decimales()
	{
		Assert.Equal(5952.3810m, CostoHoraCalculo.CostoHora(1_000_000m, 168m));
		Assert.Equal(0m, CostoHoraCalculo.CostoHora(1_000_000m, 0m));
	}

	[Fact]
	public void La_tarifa_vigente_es_la_ultima_no_posterior_a_la_fecha()
	{
		var persona = Guid.NewGuid();
		var tarifas = new[]
		{
			new PersonCostRate { PersonId = persona, ValidFrom = new DateOnly(2026, 1, 1), MonthlyCost = 1_000_000m, MonthlyHours = 160m },
			new PersonCostRate { PersonId = persona, ValidFrom = new DateOnly(2026, 4, 1), MonthlyCost = 1_200_000m, MonthlyHours = 160m },
			new PersonCostRate { PersonId = persona, ValidFrom = new DateOnly(2026, 9, 1), MonthlyCost = 1_500_000m, MonthlyHours = 160m },
		};
		Assert.Null(CostoHoraCalculo.Vigente(tarifas, new DateOnly(2025, 12, 31)));
		Assert.Equal(1_000_000m, CostoHoraCalculo.Vigente(tarifas, new DateOnly(2026, 3, 31))!.MonthlyCost);
		Assert.Equal(1_200_000m, CostoHoraCalculo.Vigente(tarifas, new DateOnly(2026, 4, 1))!.MonthlyCost);

		var vigente = CostoHoraCalculo.CostoVigente(persona, tarifas, new DateOnly(2026, 10, 1))!;
		Assert.Equal(9375m, vigente.CostoHora);
		Assert.Equal(new DateOnly(2026, 9, 1), vigente.VigenteDesde);
	}

	[Fact]
	public void Completar_calcula_las_horas_mensuales_y_el_costo_hora()
	{
		var tarifa = new PersonCostRate { MonthlyCost = 840_000m };
		CostoHoraCalculo.Completar(tarifa, 8m);
		Assert.Equal(168m, tarifa.MonthlyHours);
		Assert.Equal(5000m, tarifa.HourlyCost);

		var conHoras = new PersonCostRate { MonthlyCost = 800_000m, MonthlyHours = 100m };
		CostoHoraCalculo.Completar(conHoras, 8m);
		Assert.Equal(100m, conHoras.MonthlyHours);
		Assert.Equal(8000m, conHoras.HourlyCost);
	}
}
