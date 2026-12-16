using System.Text.RegularExpressions;

namespace Quorum.UnitTests.Web;

/// <summary>
/// Rules of the layout base of the web (docs/DISENO-UI.md, "Componentes de layout"), checked over the source of src/Quorum.Web:
/// every page uses QPageShell and QPageHeader (the access screens, QAuthHeader); no inline style sets spacing or typography
/// (margin, padding, gap, font, line-height, letter-spacing, max-width); no CSS other than wwwroot/css/quorum.css sets the font family
/// (other than with the token var(--q-font)).
/// Files still waiting for their migration are listed in <see cref="PendingMigration"/>; the list only shrinks: a pending file that already
/// follows the rules makes the test fail until it is removed from the list.
/// </summary>
public class LayoutRulesTests
{
	private static readonly Regex InlineLayoutStyle = new(
		@"\b[Ss]tyle\s*=\s*""[^""]*\b(?:margin|padding|gap|font|line-height|letter-spacing|max-width)\b[^""]*""",
		RegexOptions.Compiled);

	/// <summary>Relative paths (from src/Quorum.Web, with '/') not migrated yet. Remove each one when its screen is migrated.</summary>
	private static readonly HashSet<string> PendingMigration = new(StringComparer.Ordinal)
	{
		"Pages/Absences/AbsenceApprovals.razor",
		"Pages/Absences/AbsenceTypes.razor",
		"Pages/Absences/Components/AbsenceBalances.razor",
		"Pages/Absences/Components/AbsenceRequestDrawer.razor",
		"Pages/Absences/Components/TeamCalendar.razor",
		"Pages/Absences/Holidays.razor",
		"Pages/Absences/Index.razor",
		"Pages/Boards/ActivityTypes.razor",
		"Pages/Boards/BoardLinks.razor",
		"Pages/Boards/Index.razor",
		"Pages/Boards/InternalTasks.razor",
		"Pages/Clients/ClientDetail.razor",
		"Pages/Clients/Components/ContractDrawer.razor",
		"Pages/Clients/Index.razor",
		"Pages/Communication/Components/UserAvatar.razor",
		"Pages/Communication/Index.razor",
		"Pages/Communication/NotificationPreferences.razor",
		"Pages/Feedback/Index.razor",
		"Pages/Feedback/PersonHistory.razor",
		"Pages/Feedback/ReviewDetail.razor",
		"Pages/Home.razor",
		"Pages/Incidents/Index.razor",
		"Pages/Inventory/AssetDetail.razor",
		"Pages/Inventory/Index.razor",
		"Pages/Inventory/MyEquipmentPage.razor",
		"Pages/People/Components/OrgChart.razor",
		"Pages/People/Index.razor",
		"Pages/People/PersonDetail.razor",
		"Pages/Projects/Components/AssignmentsPanel.razor",
		"Pages/Projects/ProjectDetail.razor",
		"Pages/Projects/TeamOccupancy.razor",
		"Pages/Reports/Components/ContractConsumptionTab.razor",
		"Pages/Reports/Components/OverheadCosts.razor",
		"Pages/Reports/Components/PeriodPicker.razor",
		"Pages/Reports/CostsReport.razor",
		"Pages/Reports/HoursReports.razor",
		"Pages/Reports/Index.razor",
		"Pages/Reports/ProfitabilityReport.razor",
		"Pages/Reports/RagFactors.razor",
		"Pages/Reports/RagPortfolio.razor",
		"Pages/Reports/RagProject.razor",
		"Pages/Reports/ServiceReport.razor",
		"Pages/Settings/Audit.razor",
		"Pages/Settings/ExchangeRates.razor",
		"Pages/Settings/Index.razor",
		"Pages/Settings/Mail.razor",
		"Pages/Settings/Users.razor",
		"Pages/Team/Index.razor",
		"Pages/TimeTracking/Components/WeekGrid.razor",
		"Pages/TimeTracking/ImportHours.razor",
		"Pages/TimeTracking/MyHours.razor",
		"Pages/TimeTracking/MyWeekHome.razor",
		"Pages/TimeTracking/PeriodClose.razor",
	};

	private static string WebRoot()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Quorum.slnx")))
			dir = dir.Parent;
		return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Quorum.slnx was not found."), "src", "Quorum.Web");
	}

	private static string Relative(string root, string file) => Path.GetRelativePath(root, file).Replace('\\', '/');

	private static IEnumerable<string> RazorFiles(string root) =>
		new[] { "Pages", "Layout", "Components" }
			.SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.razor", SearchOption.AllDirectories))
			.Append(Path.Combine(root, "App.razor"))
			.Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

	/// <summary>Problems of one file (empty = follows the rules).</summary>
	internal static List<string> Problems(string relative, string source)
	{
		var problems = new List<string>();
		var isPage = Regex.IsMatch(source, @"^@page\s", RegexOptions.Multiline);
		if (isPage && relative.StartsWith("Pages/Account/", StringComparison.Ordinal))
		{
			if (!source.Contains("<QAuthHeader", StringComparison.Ordinal))
				problems.Add("access page without <QAuthHeader>");
		}
		else if (isPage)
		{
			if (!source.Contains("<QPageShell", StringComparison.Ordinal))
				problems.Add("page without <QPageShell>");
			if (!source.Contains("<QPageHeader", StringComparison.Ordinal))
				problems.Add("page without <QPageHeader>");
		}
		foreach (Match m in InlineLayoutStyle.Matches(source))
			problems.Add($"inline style with spacing or typography: {m.Value}");
		return problems;
	}

	[Fact]
	public void Pages_and_components_follow_the_layout_base()
	{
		var root = WebRoot();
		var failures = new List<string>();
		foreach (var file in RazorFiles(root))
		{
			var relative = Relative(root, file);
			var problems = Problems(relative, File.ReadAllText(file));
			var pending = PendingMigration.Contains(relative);
			if (problems.Count > 0 && !pending)
				failures.AddRange(problems.Select(p => $"{relative}: {p}"));
			else if (problems.Count == 0 && pending)
				failures.Add($"{relative}: already follows the layout base, remove it from PendingMigration");
		}
		Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
	}

	[Fact]
	public void Pending_migration_lists_existing_files()
	{
		var root = WebRoot();
		var missing = PendingMigration.Where(p => !File.Exists(Path.Combine(root, p))).ToList();
		Assert.True(missing.Count == 0, "PendingMigration lists files that do not exist: " + string.Join(", ", missing));
	}

	[Fact]
	public void Only_the_global_stylesheet_sets_the_font_family()
	{
		var root = WebRoot();
		var offenders = Directory.EnumerateFiles(root, "*.css", SearchOption.AllDirectories)
			.Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
				&& !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
				&& !f.EndsWith($"css{Path.DirectorySeparatorChar}quorum.css", StringComparison.Ordinal)
				&& Regex.IsMatch(File.ReadAllText(f), @"font-family\s*:(?!\s*var\(--q-font\))"))
			.Select(f => Relative(root, f))
			.ToList();
		Assert.True(offenders.Count == 0, "font-family outside wwwroot/css/quorum.css: " + string.Join(", ", offenders));
	}

	[Theory]
	[InlineData("Pages/X/Index.razor", "@page \"/x\"\n<QPageHeader Title=\"a\" />\n<QPageShell>hi</QPageShell>", 0)]
	[InlineData("Pages/X/Index.razor", "@page \"/x\"\n<QPageHeader Title=\"a\" />\n<div>hi</div>", 1)]
	[InlineData("Pages/X/Index.razor", "@page \"/x\"\n<QPageShell><div style=\"margin-top:8px\"></div></QPageShell>", 2)]
	[InlineData("Pages/X/Part.razor", "<span class=\"q-dot\" style=\"background:@Color\"></span>", 0)]
	[InlineData("Pages/X/Part.razor", "<MudText Style=\"font-weight:700\">a</MudText>", 1)]
	[InlineData("Pages/Account/Login.razor", "@page \"/login\"\n<QAuthHeader Title=\"a\" />", 0)]
	public void The_rule_detects_pages_without_the_base_and_inline_layout_styles(string relative, string source, int expected) =>
		Assert.Equal(expected, Problems(relative, source).Count);
}
