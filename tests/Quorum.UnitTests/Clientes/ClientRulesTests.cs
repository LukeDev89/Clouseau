using Quorum.Contracts.Clientes;
using Quorum.Services.Clientes;

namespace Quorum.UnitTests.Clientes;

public class ClientRulesTests
{
	private static readonly Guid Developer = Guid.NewGuid();
	private static readonly Guid Senior = Guid.NewGuid();
	private static readonly Guid Junior = Guid.NewGuid();

	private static readonly (Guid? JobRoleId, Guid? SeniorityId, decimal HourlyRate)[] Rates =
	[
		(Developer, null, 50m),
		(Developer, Senior, 70m),
	];

	[Fact]
	public void The_assignment_override_wins()
	{
		Assert.Equal(90m, SaleRateRules.Resolve(90m, Developer, Senior, Rates));
	}

	[Fact]
	public void Role_and_seniority_rate_wins_over_the_role_rate()
	{
		Assert.Equal(70m, SaleRateRules.Resolve(null, Developer, Senior, Rates));
	}

	[Fact]
	public void Without_rate_for_the_seniority_the_role_rate_applies()
	{
		Assert.Equal(50m, SaleRateRules.Resolve(null, Developer, Junior, Rates));
		Assert.Equal(50m, SaleRateRules.Resolve(null, Developer, null, Rates));
	}

	[Fact]
	public void Without_any_rate_the_sale_is_zero()
	{
		Assert.Equal(0m, SaleRateRules.Resolve(null, Guid.NewGuid(), null, Rates));
		Assert.Equal(0m, SaleRateRules.Resolve(null, null, null, Rates));
	}

	[Fact]
	public void A_fixed_price_contract_needs_the_amount_and_a_retainer_the_fee()
	{
		var validator = new SaveContractRequestValidator();
		var request = new SaveContractRequest { Name = "Mantenimiento", StartDate = new DateOnly(2026, 1, 1), BillingMode = BillingModes.FixedPrice, Currency = "USD" };
		Assert.False(validator.Validate(request).IsValid);
		request.FixedAmount = 10_000m;
		Assert.True(validator.Validate(request).IsValid);

		request.BillingMode = BillingModes.Retainer;
		Assert.False(validator.Validate(request).IsValid);
		request.MonthlyFee = 1_500m;
		Assert.True(validator.Validate(request).IsValid);
	}

	[Fact]
	public void A_contract_cannot_end_before_it_starts_nor_use_an_unknown_mode()
	{
		var validator = new SaveContractRequestValidator();
		var request = new SaveContractRequest { Name = "Bolsa", StartDate = new DateOnly(2026, 6, 1), EndDate = new DateOnly(2026, 5, 31), Currency = "ARS" };
		Assert.False(validator.Validate(request).IsValid);
		request.EndDate = null;
		request.BillingMode = "PorHora";
		Assert.False(validator.Validate(request).IsValid);
	}

	[Fact]
	public void A_contact_that_receives_the_service_report_needs_an_email()
	{
		var validator = new SaveContactRequestValidator();
		Assert.False(validator.Validate(new SaveContactRequest { Name = "Laura", ReceivesServiceReport = true }).IsValid);
		Assert.True(validator.Validate(new SaveContactRequest { Name = "Laura", ReceivesServiceReport = true, Email = "laura@cliente.test" }).IsValid);
	}
}
