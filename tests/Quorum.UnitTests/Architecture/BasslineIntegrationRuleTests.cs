using System.Text.RegularExpressions;

namespace Quorum.UnitTests.Architecture;

/// <summary>
/// Integrating Bassline = SDK packages + the identity in code (QuorumBassline) + the registration lines in Program.cs. Quorum has no license code of its own: no file or
/// type about licenses, seats or the contact with Bassline, and no class that implements or extends a Bassline SDK type (those belong to the SDK).
/// </summary>
public sealed partial class BasslineIntegrationRuleTests
{
	// "Seat" alone is business in Quorum (seats of the software subscriptions of the inventory): the Bassline seat is the device/license seat.
	[GeneratedRegex("License|Licensing|BasslineSeat|DeviceSeat|LicenseSeat|BasslineContact", RegexOptions.IgnoreCase)]
	private static partial Regex ForbiddenName();

	[GeneratedRegex(@"\b(?:class|record|interface|enum|struct)\s+(?<name>\w+)(?<rest>[^{;]*)")]
	private static partial Regex TypeDeclaration();

	[GeneratedRegex(@"\bBassline\w*|\bI(?:ClientDeploymentApplier|MachineIdProvider|AnnexLicenseStore|ServerLicenseCycleObserver|DelegatedSeatClient)\b")]
	private static partial Regex SdkType();

	[GeneratedRegex(@"@inherits\s+(?<base>[\w.<>]+)")]
	private static partial Regex RazorInherits();

	private static string SourceRoot()
	{
		for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
		{
			var src = Path.Combine(dir.FullName, "src");
			if (File.Exists(Path.Combine(dir.FullName, "bassline.json")) && Directory.Exists(src))
				return src;
		}
		throw new InvalidOperationException("Repository root (bassline.json + src) not found.");
	}

	private static IEnumerable<string> SourceFiles() =>
		Directory.EnumerateFiles(SourceRoot(), "*.*", SearchOption.AllDirectories)
			.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".razor", StringComparison.OrdinalIgnoreCase))
			.Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
				&& !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
				&& !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));

	[Fact]
	public void No_source_file_is_about_licenses_seats_or_the_contact_with_Bassline()
	{
		var offending = SourceFiles().Where(f => ForbiddenName().IsMatch(Path.GetFileNameWithoutExtension(f))).ToList();
		Assert.True(offending.Count == 0, "License code belongs to the Bassline SDK: " + string.Join(", ", offending));
	}

	[Fact]
	public void No_type_is_about_licenses_or_implements_a_Bassline_SDK_type()
	{
		var offending = new List<string>();
		foreach (var file in SourceFiles())
		{
			var text = File.ReadAllText(file);
			foreach (Match m in TypeDeclaration().Matches(text))
			{
				var name = m.Groups["name"].Value;
				var bases = m.Groups["rest"].Value;
				if (ForbiddenName().IsMatch(name) || (bases.Contains(':') && SdkType().IsMatch(bases[bases.IndexOf(':')..])))
					offending.Add($"{Path.GetFileName(file)}: {name}");
			}
			if (file.EndsWith(".razor", StringComparison.OrdinalIgnoreCase)
				&& RazorInherits().Match(text) is { Success: true } inherits && SdkType().IsMatch(inherits.Groups["base"].Value))
				offending.Add($"{Path.GetFileName(file)}: @inherits {inherits.Groups["base"].Value}");
		}
		Assert.True(offending.Count == 0, "License code belongs to the Bassline SDK: " + string.Join(", ", offending));
	}

	[Fact]
	public void The_app_id_is_declared_in_one_place_of_the_code()
	{
		var appId = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory.GetParent(SourceRoot())!.FullName, "bassline.json")))
			.RootElement.GetProperty("appId").GetString()!;
		Assert.Contains("\"" + appId + "\"", File.ReadAllText(Path.Combine(SourceRoot(), "Quorum.Contracts", "QuorumBassline.cs")));
		var offending = SourceFiles()
			.Where(f => !Path.GetFileName(f).Equals("QuorumBassline.cs", StringComparison.OrdinalIgnoreCase))
			.Where(f => File.ReadAllText(f).Contains(appId, StringComparison.OrdinalIgnoreCase)).ToList();
		Assert.True(offending.Count == 0, $"The appId ({appId}) is declared only in QuorumBassline: " + string.Join(", ", offending));
	}
}
