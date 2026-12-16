using Quorum.Contracts.Security;

namespace Quorum.UnitTests.Security;

public class RoleMatrixTests
{
	[Fact]
	public void Every_matrix_permission_exists()
	{
		foreach (var (role, permissions) in QuorumPermissions.RoleMatrix)
			Assert.All(permissions, p => Assert.True(QuorumPermissions.Exists(p), $"{role}: {p} no existe"));
	}

	[Fact]
	public void Groups_cover_every_permission_without_repeats()
	{
		var inGroups = QuorumPermissions.Groups.SelectMany(g => g.Permissions).ToList();
		Assert.Equal(inGroups.Count, inGroups.Distinct().Count());
		Assert.Equal(QuorumPermissions.All.OrderBy(p => p), inGroups.OrderBy(p => p));
	}

	[Fact]
	public void Permissions_use_module_dot_action_format()
	{
		Assert.All(QuorumPermissions.All, p => Assert.Matches(@"^[A-Z][A-Za-z]+\.[A-Z][A-Za-z]+$", p));
	}

	[Fact]
	public void Administrator_has_every_permission()
	{
		Assert.Equal(QuorumPermissions.All.OrderBy(p => p), QuorumPermissions.RoleMatrix[QuorumPermissions.Roles.Administrator].OrderBy(p => p));
	}

	[Fact]
	public void Factory_roles_have_a_matrix()
	{
		Assert.Equal(QuorumPermissions.Roles.Factory.OrderBy(r => r), QuorumPermissions.RoleMatrix.Keys.OrderBy(r => r));
		Assert.Equal(5, QuorumPermissions.Roles.Factory.Count);
	}

	[Fact]
	public void Collaborator_only_has_own_permissions()
	{
		Assert.Equal(
			new[]
			{
				QuorumPermissions.Absences.Request, QuorumPermissions.Feedback.Own, QuorumPermissions.TimeTracking.Log,
				QuorumPermissions.Incidents.Report, QuorumPermissions.Wall.Post,
			}.OrderBy(p => p),
			QuorumPermissions.RoleMatrix[QuorumPermissions.Roles.Collaborator].OrderBy(p => p));
	}

	[Theory]
	[InlineData("ProjectManager", "TimeTracking.Approve", true)]
	[InlineData("ProjectManager", "People.EditCosts", false)]
	[InlineData("HumanResources", "Absences.Approve", true)]
	[InlineData("HumanResources", "System.Users", false)]
	[InlineData("Finance", "Reports.Profitability", true)]
	[InlineData("Finance", "TimeTracking.Approve", false)]
	public void Each_role_adds_its_own_area(string role, string permission, bool expected)
	{
		Assert.Equal(expected, QuorumPermissions.RoleMatrix[role].Contains(permission));
	}

	[Fact]
	public void Every_role_includes_collaborator_permissions()
	{
		var collaborator = QuorumPermissions.RoleMatrix[QuorumPermissions.Roles.Collaborator];
		Assert.All(QuorumPermissions.RoleMatrix, kv => Assert.Superset(collaborator.ToHashSet(), kv.Value.ToHashSet()));
	}

	[Fact]
	public void Made_up_permission_does_not_exist()
	{
		Assert.False(QuorumPermissions.Exists("TimeTracking.Invented"));
		Assert.True(QuorumPermissions.IsAdministratorRole("Administrator"));
		Assert.False(QuorumPermissions.IsAdministratorRole("HumanResources"));
	}
}
