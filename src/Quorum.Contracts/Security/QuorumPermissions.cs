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
		/// <summary>Sees every person and team (without it, only the teams the user belongs to or leads and their people).</summary>
		public const string ViewAll = "People.ViewAll";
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
		/// <summary>Sees every project and client (without it, only the projects of their teams, the ones they manage or are assigned to).</summary>
		public const string ViewAll = "Projects.ViewAll";
	}

	public static class Boards
	{
		/// <summary>Configures the board connections of the teams the user leads.</summary>
		public const string Configure = "Boards.Configure";
		public const string Sync = "Boards.Sync";
		/// <summary>Configures the board connections of every team.</summary>
		public const string ConfigureAll = "Boards.ConfigureAll";
	}

	public static class TimeTracking
	{
		public const string Log = "TimeTracking.Log";
		public const string ViewTeam = "TimeTracking.ViewTeam";
		public const string Approve = "TimeTracking.Approve";
		public const string ClosePeriod = "TimeTracking.ClosePeriod";
		public const string Import = "TimeTracking.Import";
		/// <summary>Sees the hours of every person (without it, only their people).</summary>
		public const string ViewAll = "TimeTracking.ViewAll";
	}

	public static class Absences
	{
		public const string Request = "Absences.Request";
		public const string Approve = "Absences.Approve";
		public const string Configure = "Absences.Configure";
		/// <summary>Sees and decides the absences of every person (without it, only their people).</summary>
		public const string ViewAll = "Absences.ViewAll";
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
		("People", [People.View, People.ViewAll, People.Edit, People.ViewCosts, People.EditCosts]),
		("Clients", [Clients.View, Clients.Edit, Contracts.Edit]),
		("Projects", [Projects.View, Projects.Edit, Projects.Assign, Projects.ViewAll]),
		("Boards", [Boards.Configure, Boards.ConfigureAll, Boards.Sync]),
		("TimeTracking", [TimeTracking.Log, TimeTracking.ViewTeam, TimeTracking.Approve, TimeTracking.ClosePeriod, TimeTracking.Import, TimeTracking.ViewAll]),
		("Absences", [Absences.Request, Absences.Approve, Absences.Configure, Absences.ViewAll]),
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
		public const string Management = "Management";
		public const string Collaborator = "Collaborator";

		public static IReadOnlyList<string> Factory { get; } = [Administrator, Management, ProjectManager, HumanResources, Finance, Collaborator];
	}

	/// <summary>
	/// Own work plus the wall, and reading the people and projects of their own teams: what anybody in the company has.
	/// </summary>
	private static readonly string[] Collaborator =
	[
		TimeTracking.Log, Absences.Request, Wall.Post, Feedback.Own, Incidents.Report, People.View, Projects.View,
	];

	/// <summary>
	/// Permissions of each factory role. Administrator: the full list. The rest start from Collaborator and add their area. Without an area-wide
	/// permission (People.ViewAll, Projects.ViewAll, TimeTracking.ViewAll, Absences.ViewAll, Boards.ConfigureAll) a user only reaches what belongs
	/// to their teams: IVisibilityService resolves it with team membership and leadership, the ManagerId chain and the projects they manage.
	/// Management sees every team, person, project and report and completes the RAG of any project; Human Resources sees every person and
	/// absence (not costs nor projects); Finance sees every cost, report and project; Project Manager and Collaborator stay within their teams.
	/// </summary>
	public static IReadOnlyDictionary<string, IReadOnlySet<string>> RoleMatrix { get; } = new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
	{
		[Roles.Administrator] = All.ToHashSet(StringComparer.Ordinal),
		[Roles.Management] = Collaborator.Concat(
		[
			People.ViewAll, Clients.View, Projects.ViewAll, TimeTracking.ViewTeam, TimeTracking.ViewAll, Absences.ViewAll,
			Rag.View, Rag.Edit, Reports.Hours, Reports.Costs, Reports.Profitability,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.ProjectManager] = Collaborator.Concat(
		[
			Clients.View, Projects.Edit, Projects.Assign, Boards.Configure, Boards.Sync,
			TimeTracking.ViewTeam, TimeTracking.Approve, Absences.Approve, Rag.View, Rag.Edit, Reports.Hours, Feedback.Evaluate,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.HumanResources] = Collaborator.Concat(
		[
			People.ViewAll, People.Edit, TimeTracking.ViewTeam, Absences.Approve, Absences.Configure, Absences.ViewAll, Wall.Announce,
			Feedback.Evaluate, Feedback.Configure, Incidents.Manage, Inventory.View, Inventory.Edit, Reports.Hours,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.Finance] = Collaborator.Concat(
		[
			People.ViewAll, People.ViewCosts, People.EditCosts, Clients.View, Clients.Edit, Contracts.Edit, Projects.ViewAll,
			TimeTracking.ClosePeriod, Rag.View, Reports.Hours, Reports.Costs, Reports.Profitability, Inventory.View,
		]).ToHashSet(StringComparer.Ordinal),
		[Roles.Collaborator] = Collaborator.ToHashSet(StringComparer.Ordinal),
	};

	public static bool IsAdministratorRole(string? role) => string.Equals(role, Roles.Administrator, StringComparison.OrdinalIgnoreCase);
}
