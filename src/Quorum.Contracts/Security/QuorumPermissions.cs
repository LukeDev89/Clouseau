namespace Quorum.Contracts.Security;

/// <summary>
/// Quorum permissions (<c>Module.Action</c> codes). They travel in the JWT (claim <see cref="ClaimType"/>) and in the login response; the API
/// requires them per endpoint with [HasPermission] and the web hides menus and buttons with the same permission. The seed syncs the factory
/// roles with <see cref="RoleMatrix"/>: it is the single source of truth for what each factory role can do.
/// </summary>
public static class QuorumPermissions
{
	public const string ClaimType = "permission";

	public static class People
	{
		public const string View = "People.View";
		public const string Edit = "People.Edit";
		public const string ViewCosts = "People.ViewCosts";
		public const string EditCosts = "People.EditCosts";
	}

	public static class Clients
	{
		public const string View = "Clients.View";
		public const string Edit = "Clients.Edit";
	}

	public static class Contracts
	{
		public const string Edit = "Contracts.Edit";
	}

	public static class Projects
	{
		public const string View = "Projects.View";
		public const string Edit = "Projects.Edit";
		public const string Assign = "Projects.Assign";
		/// <summary>Sees every project (not only the ones the user manages or is assigned to).</summary>
		public const string ViewAll = "Projects.ViewAll";
	}

	public static class Boards
	{
		public const string Configure = "Boards.Configure";
		public const string Sync = "Boards.Sync";
	}

	public static class TimeTracking
	{
		public const string Log = "TimeTracking.Log";
		public const string ViewTeam = "TimeTracking.ViewTeam";
		public const string Approve = "TimeTracking.Approve";
		public const string ClosePeriod = "TimeTracking.ClosePeriod";
		public const string Import = "TimeTracking.Import";
	}

	public static class Absences
	{
		public const string Request = "Absences.Request";
		public const string Approve = "Absences.Approve";
		public const string Configure = "Absences.Configure";
	}

	public static class Wall
	{
		public const string Post = "Wall.Post";
		public const string Announce = "Wall.Announce";
		public const string Moderate = "Wall.Moderate";
	}

	public static class Rag
	{
		public const string View = "Rag.View";
		public const string Edit = "Rag.Edit";
		public const string Configure = "Rag.Configure";
	}

	public static class Reports
	{
		public const string Hours = "Reports.Hours";
		public const string Costs = "Reports.Costs";
		public const string Profitability = "Reports.Profitability";
	}

	public static class Feedback
	{
		public const string Own = "Feedback.Own";
		public const string Evaluate = "Feedback.Evaluate";
		public const string Configure = "Feedback.Configure";
	}

	public static class Incidents
	{
		public const string Report = "Incidents.Report";
		public const string Manage = "Incidents.Manage";
	}

	public static class Inventory
	{
		public const string View = "Inventory.View";
		public const string Edit = "Inventory.Edit";
	}

	public static class System
	{
		public const string Users = "System.Users";
		public const string Roles = "System.Roles";
		public const string Settings = "System.Settings";
		public const string Audit = "System.Audit";
	}

	/// <summary>Permission groups in the order the roles screen shows them.</summary>
	public static readonly IReadOnlyList<(string Module, IReadOnlyList<string> Permissions)> Groups =
	[
		("People", [People.View, People.Edit, People.ViewCosts, People.EditCosts]),
		("Clients", [Clients.View, Clients.Edit, Contracts.Edit]),
		("Projects", [Projects.View, Projects.Edit, Projects.Assign, Projects.ViewAll]),
		("Boards", [Boards.Configure, Boards.Sync]),
		("TimeTracking", [TimeTracking.Log, TimeTracking.ViewTeam, TimeTracking.Approve, TimeTracking.ClosePeriod, TimeTracking.Import]),
		("Absences", [Absences.Request, Absences.Approve, Absences.Configure]),
		("Wall", [Wall.Post, Wall.Announce, Wall.Moderate]),
		("Rag", [Rag.View, Rag.Edit, Rag.Configure]),
		("Reports", [Reports.Hours, Reports.Costs, Reports.Profitability]),
		("Feedback", [Feedback.Own, Feedback.Evaluate, Feedback.Configure]),
		("Incidents", [Incidents.Report, Incidents.Manage]),
		("Inventory", [Inventory.View, Inventory.Edit]),
		("System", [System.Users, System.Roles, System.Settings, System.Audit]),
	];

	/// <summary>Every existing permission.</summary>
	public static IReadOnlyList<string> All { get; } = Groups.SelectMany(g => g.Permissions).ToArray();

	public static bool Exists(string? permission) => permission is not null && All.Contains(permission, StringComparer.Ordinal);

	/// <summary>
	/// Keys of the factory roles (the role name stored in the database). The web shows them translated (resource key
	/// <c>Role_&lt;key&gt;</c> in Settings.resx).
	/// </summary>
	public static class Roles
	{
		public const string Administrator = "Administrator";
		public const string ProjectManager = "ProjectManager";
		public const string HumanResources = "HumanResources";
		public const string Finance = "Finance";
		public const string Collaborator = "Collaborator";

		public static IReadOnlyList<string> Factory { get; } = [Administrator, ProjectManager, HumanResources, Finance, Collaborator];
	}

	/// <summary>Own work plus the wall: what anybody in the company has.</summary>
	private static readonly string[] Collaborator =
	[
		TimeTracking.Log, Absences.Request, Wall.Post, Feedback.Own, Incidents.Report,
	];

	/// <summary>
	/// Permissions of each factory role. Administrator: the full list. The rest start from Collaborator and add their area. Visibility over people
	/// (whom a manager sees) does not depend on the role: IVisibilityService resolves it with the ManagerId chain, teams and projects.
	/// </summary>
	public static IReadOnlyDictionary<string, IReadOnlySet<string>> RoleMatrix { get; } = new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
	{
		[Roles.Administrator] = All.ToHashSet(StringComparer.Ordinal),
		[Roles.ProjectManager] = Collaborator.Concat(
		[
			People.View, Clients.View, Projects.View, Projects.Edit, Projects.Assign, Boards.Sync,
			TimeTracking.ViewTeam, TimeTracking.Approve, Absences.Approve, Rag.View, Rag.Edit, Reports.Hours, Feedback.Evaluate,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.HumanResources] = Collaborator.Concat(
		[
			People.View, People.Edit, TimeTracking.ViewTeam, Absences.Approve, Absences.Configure, Wall.Announce,
			Feedback.Evaluate, Feedback.Configure, Incidents.Manage, Inventory.View, Inventory.Edit, Reports.Hours,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.Finance] = Collaborator.Concat(
		[
			People.View, People.ViewCosts, People.EditCosts, Clients.View, Clients.Edit, Contracts.Edit, Projects.View, Projects.ViewAll,
			TimeTracking.ClosePeriod, Rag.View, Reports.Hours, Reports.Costs, Reports.Profitability, Inventory.View,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.Collaborator] = Collaborator.ToHashSet(StringComparer.Ordinal),
	};

	public static bool IsAdministratorRole(string? role) => string.Equals(role, Roles.Administrator, StringComparison.OrdinalIgnoreCase);
}
