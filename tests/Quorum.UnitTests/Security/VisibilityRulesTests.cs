using Quorum.Services.Security;

namespace Quorum.UnitTests.Security;

public class VisibilityRulesTests
{
	private static readonly DateOnly Today = new(2026, 6, 15);
	private static readonly DateOnly Before = new(2025, 1, 1);

	private readonly Guid _manager = Guid.NewGuid();
	private readonly Guid _lead = Guid.NewGuid();
	private readonly Guid _dev1 = Guid.NewGuid();
	private readonly Guid _dev2 = Guid.NewGuid();
	private readonly Guid _foreign = Guid.NewGuid();

	private VisibilityData OrgChart(
		IReadOnlyCollection<(Guid, Guid?)>? teams = null,
		IReadOnlyCollection<(Guid, Guid, DateOnly, DateOnly?)>? members = null,
		IReadOnlyCollection<(Guid, Guid?)>? projects = null,
		IReadOnlyCollection<(Guid, Guid, DateOnly, DateOnly?)>? assignments = null) =>
		new(
			[(_manager, null), (_lead, _manager), (_dev1, _lead), (_dev2, _lead), (_foreign, null)],
			teams ?? [],
			members ?? [],
			projects ?? [],
			assignments ?? []);

	[Fact]
	public void Administrator_sees_everyone()
	{
		var scope = VisibilityRules.Compute(true, null, Today, OrgChart());
		Assert.True(scope.All);
		Assert.True(scope.Includes(_foreign));
	}

	[Fact]
	public void Without_linked_person_sees_nobody()
	{
		var scope = VisibilityRules.Compute(false, null, Today, OrgChart());
		Assert.False(scope.All);
		Assert.False(scope.Includes(_dev1));
	}

	[Fact]
	public void Manager_sees_the_whole_reporting_chain()
	{
		var scope = VisibilityRules.Compute(false, _manager, Today, OrgChart());
		Assert.True(scope.IncludesInTeam(_lead));
		Assert.True(scope.IncludesInTeam(_dev1));
		Assert.True(scope.IncludesInTeam(_dev2));
		Assert.False(scope.Includes(_foreign));
	}

	[Fact]
	public void Sees_self_but_is_not_part_of_own_team()
	{
		var scope = VisibilityRules.Compute(false, _lead, Today, OrgChart());
		Assert.True(scope.Includes(_lead));
		Assert.False(scope.IncludesInTeam(_lead));
		Assert.False(scope.Includes(_manager));
		Assert.Contains(_lead, scope.PersonIds);
	}

	[Fact]
	public void Collaborator_without_reports_only_sees_self()
	{
		var scope = VisibilityRules.Compute(false, _dev1, Today, OrgChart());
		Assert.Empty(scope.Team);
		Assert.True(scope.Includes(_dev1));
		Assert.False(scope.Includes(_dev2));
	}

	[Fact]
	public void A_cycle_in_the_manager_chain_does_not_hang()
	{
		var a = Guid.NewGuid();
		var b = Guid.NewGuid();
		var data = new VisibilityData([(a, b), (b, a)], [], [], [], []);
		var scope = VisibilityRules.Compute(false, a, Today, data);
		Assert.Equal([b], scope.Team);
	}

	[Fact]
	public void Team_lead_sees_current_members()
	{
		var team = Guid.NewGuid();
		var data = OrgChart(
			teams: [(team, _foreign)],
			members: [(team, _dev1, Before, null), (team, _dev2, Before, Today.AddDays(-1))]);
		var scope = VisibilityRules.Compute(false, _foreign, Today, data);
		Assert.True(scope.IncludesInTeam(_dev1));
		Assert.False(scope.IncludesInTeam(_dev2));
	}

	[Fact]
	public void Project_manager_sees_current_assignees()
	{
		var project = Guid.NewGuid();
		var otherProject = Guid.NewGuid();
		var data = OrgChart(
			projects: [(project, _foreign), (otherProject, _manager)],
			assignments: [(project, _dev1, Before, null), (project, _dev2, Today.AddDays(10), null), (otherProject, _lead, Before, null)]);
		var scope = VisibilityRules.Compute(false, _foreign, Today, data);
		Assert.True(scope.IncludesInTeam(_dev1));
		Assert.False(scope.IncludesInTeam(_dev2));
		Assert.False(scope.IncludesInTeam(_lead));
	}
}
