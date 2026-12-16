using Quorum.Model.Incidencias;
using Quorum.Services.Incidencias;

namespace Quorum.UnitTests.Incidencias;

public class IncidentRulesTests
{
	[Theory]
	[InlineData(true, false, false, true, true)]
	[InlineData(false, true, false, true, true)]
	[InlineData(false, false, true, false, true)]
	[InlineData(false, false, true, true, false)]
	[InlineData(false, false, false, false, false)]
	public void Visibility(bool manage, bool reporter, bool subjectManager, bool confidential, bool expected) =>
		Assert.Equal(expected, IncidentRules.CanSee(new IncidentAccess(manage, reporter, subjectManager), confidential));

	[Fact]
	public void Only_hr_manages_and_the_reporter_can_add_notes()
	{
		var hr = IncidentRules.Permissions(new IncidentAccess(true, false, false));
		Assert.True(hr.Manage);
		Assert.True(hr.AddNote);
		var reporter = IncidentRules.Permissions(new IncidentAccess(false, true, false));
		Assert.False(reporter.Manage);
		Assert.True(reporter.AddNote);
		var manager = IncidentRules.Permissions(new IncidentAccess(false, false, true));
		Assert.False(manager.Manage);
		Assert.False(manager.AddNote);
	}

	[Fact]
	public void Resolving_requires_a_note()
	{
		Assert.True(IncidentRules.RequiresNote(IncidentStatus.Resolved));
		Assert.False(IncidentRules.RequiresNote(IncidentStatus.InReview));
		Assert.False(IncidentRules.RequiresNote(IncidentStatus.Open));
	}

	[Fact]
	public void Resolution_date_is_set_on_resolve_kept_when_already_resolved_and_cleared_on_reopen()
	{
		var before = new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
		var now = new DateTimeOffset(2026, 2, 1, 9, 0, 0, TimeSpan.Zero);
		Assert.Equal(now, IncidentRules.ResolvedAt(IncidentStatus.InReview, IncidentStatus.Resolved, null, now));
		Assert.Equal(before, IncidentRules.ResolvedAt(IncidentStatus.Resolved, IncidentStatus.Resolved, before, now));
		Assert.Null(IncidentRules.ResolvedAt(IncidentStatus.Resolved, IncidentStatus.Open, before, now));
	}
}
