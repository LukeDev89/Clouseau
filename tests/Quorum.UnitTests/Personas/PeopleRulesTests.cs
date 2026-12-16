using Quorum.Contracts.Personas;
using Quorum.Services.Personas;

namespace Quorum.UnitTests.Personas;

public class PeopleRulesTests
{
	private static readonly Guid Ana = Guid.NewGuid();
	private static readonly Guid Beto = Guid.NewGuid();
	private static readonly Guid Carla = Guid.NewGuid();
	private static readonly Guid Dario = Guid.NewGuid();

	[Fact]
	public void Without_manager_there_is_no_cycle()
	{
		Assert.False(ManagerHierarchy.CreatesCycle(Ana, null, new Dictionary<Guid, Guid?>()));
	}

	[Fact]
	public void Reporting_to_someone_who_reports_to_you_is_a_cycle()
	{
		// Beto -> Ana, Carla -> Beto. If Ana reported to Carla: Ana -> Carla -> Beto -> Ana.
		var managers = new Dictionary<Guid, Guid?> { [Beto] = Ana, [Carla] = Beto };
		Assert.True(ManagerHierarchy.CreatesCycle(Ana, Carla, managers));
		Assert.True(ManagerHierarchy.CreatesCycle(Ana, Beto, managers));
	}

	[Fact]
	public void Reporting_to_someone_outside_your_chain_is_not_a_cycle()
	{
		var managers = new Dictionary<Guid, Guid?> { [Beto] = Ana, [Carla] = Beto };
		Assert.False(ManagerHierarchy.CreatesCycle(Dario, Carla, managers));
		Assert.False(ManagerHierarchy.CreatesCycle(Beto, Dario, managers));
	}

	[Fact]
	public void A_previous_cycle_that_does_not_involve_the_person_does_not_loop_forever()
	{
		var managers = new Dictionary<Guid, Guid?> { [Beto] = Carla, [Carla] = Beto };
		Assert.False(ManagerHierarchy.CreatesCycle(Ana, Beto, managers));
	}

	[Theory]
	[InlineData("2026-01-01", "2026-01-31", "2026-01-31", "2026-02-28", true)]
	[InlineData("2026-01-01", "2026-01-31", "2026-02-01", null, false)]
	[InlineData("2026-01-01", null, "2030-01-01", "2030-01-31", true)]
	[InlineData("2026-03-01", "2026-03-31", "2026-01-01", "2026-02-28", false)]
	public void Periods_overlap_with_inclusive_bounds(string fromA, string? toA, string fromB, string? toB, bool expected)
	{
		Assert.Equal(expected, Periods.Overlap(DateOnly.Parse(fromA), toA is null ? null : DateOnly.Parse(toA), DateOnly.Parse(fromB), toB is null ? null : DateOnly.Parse(toB)));
	}

	[Fact]
	public void Each_cost_is_valid_until_the_day_before_the_next_one()
	{
		var rates = new[] { new DateOnly(2026, 1, 1), new DateOnly(2026, 7, 1), new DateOnly(2027, 1, 1) };
		var timeline = CostRateTimeline.Build(rates, d => d, new DateOnly(2026, 9, 15));

		// Newest first.
		Assert.Equal(new DateOnly(2027, 1, 1), timeline[0].Rate);
		Assert.Null(timeline[0].ValidTo);
		Assert.False(timeline[0].IsCurrent);
		Assert.Equal(new DateOnly(2026, 12, 31), timeline[1].ValidTo);
		Assert.True(timeline[1].IsCurrent);
		Assert.Equal(new DateOnly(2026, 6, 30), timeline[2].ValidTo);
		Assert.False(timeline[2].IsCurrent);
	}

	[Fact]
	public void The_avatar_must_be_an_image_of_up_to_one_megabyte()
	{
		var png = Convert.ToBase64String([0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
		Assert.Equal(7, AvatarRules.Decode("image/png", png)!.Length);
		Assert.NotNull(AvatarRules.Decode("image/png", "data:image/png;base64," + png));
		Assert.Null(AvatarRules.Decode("application/pdf", png));
		Assert.Null(AvatarRules.Decode("image/png", "esto no es base64!"));
		Assert.Null(AvatarRules.Decode("image/png", Convert.ToBase64String(new byte[AvatarRules.MaxBytes + 1])));
	}

	[Fact]
	public void The_validator_rejects_termination_before_hire()
	{
		var validator = new SavePersonRequestValidator();
		var request = new SavePersonRequest
		{
			FirstName = "Ana",
			LastName = "Pérez",
			Email = "ana@quorum.test",
			JobRoleId = Guid.NewGuid(),
			HireDate = new DateOnly(2026, 3, 1),
			TerminationDate = new DateOnly(2026, 2, 1),
		};
		Assert.False(validator.Validate(request).IsValid);
		request.TerminationDate = new DateOnly(2026, 3, 1);
		Assert.True(validator.Validate(request).IsValid);
	}
}
