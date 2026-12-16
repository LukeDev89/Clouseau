using Quorum.Contracts.Incidencias;
using Quorum.Model.Incidencias;

namespace Quorum.Services.Incidencias;

/// <summary>Who is looking at an incident.</summary>
public sealed record IncidentAccess(bool CanManage, bool IsReporter, bool IsSubjectManager);

/// <summary>Pure incident rules (unit tested).</summary>
public static class IncidentRules
{
	/// <summary>
	/// HR (Incidencias.Gestionar) and the administrator see everything; whoever reported it always sees it; the managers of the person see it
	/// only when it is not confidential. The person involved does not see it.
	/// </summary>
	public static bool CanSee(IncidentAccess access, bool isConfidential) =>
		access.CanManage || access.IsReporter || (access.IsSubjectManager && !isConfidential);

	public static IncidentPermissions Permissions(IncidentAccess access) => new(access.CanManage, access.CanManage || access.IsReporter);

	/// <summary>Resolving requires a closing note; any other change does not.</summary>
	public static bool RequiresNote(IncidentStatus target) => target == IncidentStatus.Resolved;

	/// <summary>Instant the incident counts as resolved after a state change (kept when it was already resolved).</summary>
	public static DateTimeOffset? ResolvedAt(IncidentStatus from, IncidentStatus to, DateTimeOffset? current, DateTimeOffset now)
	{
		if (to != IncidentStatus.Resolved)
			return null;
		return from == IncidentStatus.Resolved ? current ?? now : now;
	}

	public static IncidentState ToState(this IncidentStatus status) => (IncidentState)(int)status;
	public static IncidentSeverityLevel ToLevel(this IncidentSeverity severity) => (IncidentSeverityLevel)(int)severity;
	public static IncidentStatus ToModel(this IncidentState state) => (IncidentStatus)(int)state;
	public static IncidentSeverity ToModel(this IncidentSeverityLevel level) => (IncidentSeverity)(int)level;
}

public static class IncidentAuditActions
{
	public const string Created = "incidents.created";
	public const string Updated = "incidents.updated";
	public const string StateChanged = "incidents.stateChanged";
}

public static class IncidentNotificationKinds
{
	public const string Created = "incidents.created";
	public const string StateChanged = "incidents.stateChanged";
	public const string Note = "incidents.note";
}
