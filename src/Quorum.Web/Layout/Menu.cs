using MudBlazor;
using Quorum.Contracts.Security;
using Quorum.Web.Services;

namespace Quorum.Web.Layout;

/// <summary>
/// Side menu item. Shown if the user has any of <see cref="Permissions"/> (empty = any user) and, with <see cref="RequiresPerson"/>, only to a
/// user linked to a person (a personal section: my hours, my equipment).
/// </summary>
public sealed record ItemMenu(string Key, string Icon, string Route, string[] Permissions, bool Exact = false, bool RequiresPerson = false)
{
	public IReadOnlyList<ItemMenu> Children { get; init; } = [];
}

/// <summary>
/// Full Quorum menu (spec: "Menú"). The key is the text in Resources/Shell.resx. A module that needs another entry adds its
/// item here (and its text in Layout.resx); the routes already exist as placeholders in Pages/&lt;Modulo&gt;/.
/// </summary>
public static class Menu
{
	public static readonly IReadOnlyList<IReadOnlyList<ItemMenu>> Groups =
	[
		[
			new("Home", Icons.Material.Outlined.Home, "/", [], Exact: true),
			new("Wall", Icons.Material.Outlined.Forum, "/wall", []),
			new("MyHours", Icons.Material.Outlined.Schedule, "/hours", [QuorumPermissions.TimeTracking.Log], RequiresPerson: true),
			new("HoursClosing", Icons.Material.Outlined.LockClock, "/hours/closing", [QuorumPermissions.TimeTracking.ClosePeriod]),
			new("ImportHours", Icons.Material.Outlined.UploadFile, "/hours/import", [QuorumPermissions.TimeTracking.Import]),
			new("Absences", Icons.Material.Outlined.BeachAccess, "/absences", [QuorumPermissions.Absences.Request, QuorumPermissions.Absences.Approve]),
			new("Projects", Icons.Material.Outlined.FolderOpen, "/projects", [QuorumPermissions.Projects.View, QuorumPermissions.Projects.Edit, QuorumPermissions.Rag.View]),
			new("Team", Icons.Material.Outlined.Groups, "/team", [QuorumPermissions.TimeTracking.ViewTeam, QuorumPermissions.TimeTracking.Approve, QuorumPermissions.Absences.Approve]),
			new("Reports", Icons.Material.Outlined.Assessment, "/reports",
				[QuorumPermissions.Reports.Hours, QuorumPermissions.Reports.Costs, QuorumPermissions.Reports.Profitability, QuorumPermissions.Rag.View]),
		],
		[
			new("People", Icons.Material.Outlined.Badge, "/people", [QuorumPermissions.People.View]),
			new("Clients", Icons.Material.Outlined.Business, "/clients", [QuorumPermissions.Clients.View]),
			new("Feedback", Icons.Material.Outlined.RateReview, "/feedback",
				[QuorumPermissions.Feedback.Own, QuorumPermissions.Feedback.Evaluate, QuorumPermissions.Feedback.Configure]),
			new("Incidents", Icons.Material.Outlined.ReportProblem, "/incidents", [QuorumPermissions.Incidents.Report, QuorumPermissions.Incidents.Manage]),
			new("Inventory", Icons.Material.Outlined.Inventory2, "/inventory", [QuorumPermissions.Inventory.View]),
			new("MyEquipment", Icons.Material.Outlined.Laptop, "/inventory/my-equipment", [], RequiresPerson: true),
		],
		[
			new("Settings", Icons.Material.Outlined.Settings, "/settings", [])
			{
				Children =
				[
					new("ConfigCompany", Icons.Material.Outlined.Apartment, "/settings/company", [QuorumPermissions.System.Settings]),
					new("ConfigUsers", Icons.Material.Outlined.ManageAccounts, "/settings/users", [QuorumPermissions.System.Users, QuorumPermissions.System.Roles]),
					new("ConfigBoards", Icons.Material.Outlined.ViewKanban, "/settings/boards", [QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll, QuorumPermissions.Boards.Sync]),
					new("ConfigActivities", Icons.Material.Outlined.Category, "/settings/activity-types", [QuorumPermissions.System.Settings]),
					new("ConfigAbsences", Icons.Material.Outlined.EventBusy, "/settings/absence-types", [QuorumPermissions.Absences.Configure]),
					new("ConfigHolidays", Icons.Material.Outlined.Celebration, "/settings/holidays", [QuorumPermissions.Absences.Configure]),
					new("ConfigMail", Icons.Material.Outlined.Email, "/settings/mail", [QuorumPermissions.System.Settings]),
					new("ConfigRag", Icons.Material.Outlined.Traffic, "/settings/rag", [QuorumPermissions.Rag.Configure]),
					new("ConfigExchangeRates", Icons.Material.Outlined.CurrencyExchange, "/settings/exchange-rates", [QuorumPermissions.System.Settings]),
					new("ConfigAudit", Icons.Material.Outlined.History, "/settings/audit", [QuorumPermissions.System.Audit]),
					new("ConfigLicense", Icons.Material.Outlined.VerifiedUser, "/license/status", [QuorumPermissions.System.Settings]),
					new("ConfigSupport", Icons.Material.Outlined.SupportAgent, "/license/support", [QuorumPermissions.System.Settings]),
				],
			},
		],
	];

	public static bool Visible(ItemMenu item, System.Security.Claims.ClaimsPrincipal user) =>
		item.Children.Count > 0
			? item.Children.Any(h => Visible(h, user))
			: (!item.RequiresPerson || user.HasPerson()) && (item.Permissions.Length == 0 || user.HasAny(item.Permissions));

	/// <summary>
	/// Route of the single menu item to highlight: the longest route that is the current one or a prefix of it ("/hours/closing" marks
	/// "Cierre de horas" and not also "Mis horas"; "/inventory/assets/x" marks "Inventario"). Exact items ("/") only match themselves.
	/// </summary>
	public static string? ActiveRoute(string baseRelativePath)
	{
		var path = CurrentRoute(baseRelativePath);
		return Groups.SelectMany(g => g).SelectMany(i => i.Children.Count > 0 ? i.Children : [i])
			.Where(i => i.Exact
				? string.Equals(path, i.Route, StringComparison.OrdinalIgnoreCase)
				: string.Equals(path, i.Route, StringComparison.OrdinalIgnoreCase) || path.StartsWith(i.Route.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase))
			.OrderByDescending(i => i.Route.Length)
			.Select(i => i.Route)
			.FirstOrDefault();
	}

	/// <summary>Current route without query or fragment ("/settings/users").</summary>
	public static string CurrentRoute(string baseRelativePath) => "/" + baseRelativePath.Split('?', '#')[0].TrimEnd('/');
}
