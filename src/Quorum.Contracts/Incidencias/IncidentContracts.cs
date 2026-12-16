using System.Text.Json.Serialization;
using Quorum.Contracts.Comun;

namespace Quorum.Contracts.Incidencias;

[JsonConverter(typeof(JsonStringEnumConverter<IncidentSeverityLevel>))]
public enum IncidentSeverityLevel
{
	Low,
	Medium,
	High,
}

[JsonConverter(typeof(JsonStringEnumConverter<IncidentState>))]
public enum IncidentState
{
	Open,
	InReview,
	Resolved,
}

/// <summary>Suggested categories (the field accepts any text).</summary>
public static class IncidentCategories
{
	public static IReadOnlyList<string> Defaults { get; } = ["Conducta", "Desempeño", "Asistencia y puntualidad", "Convivencia", "Seguridad e higiene", "Uso de recursos", "Otro"];
}

public sealed class IncidentQuery : PageQuery
{
	public IncidentState? State { get; set; }
	public IncidentSeverityLevel? Severity { get; set; }
	public string? Category { get; set; }
	public Guid? SubjectPersonId { get; set; }
	public bool? ReportedByMe { get; set; }
}

public sealed record IncidentListItemDto(
	Guid Id,
	string Title,
	string Category,
	IncidentSeverityLevel Severity,
	IncidentState State,
	Guid SubjectPersonId,
	string SubjectName,
	string ReporterName,
	DateOnly OccurredOn,
	DateTimeOffset CreatedAt,
	DateTimeOffset? ResolvedAt,
	bool IsConfidential,
	int Notes);

public sealed record IncidentNoteDto(Guid Id, string AuthorName, string Body, DateTimeOffset CreatedAt);

/// <summary>What the current user can do with an incident.</summary>
public sealed record IncidentPermissions(bool Manage, bool AddNote);

public sealed record IncidentDto(
	Guid Id,
	string Title,
	string Description,
	string Category,
	IncidentSeverityLevel Severity,
	IncidentState State,
	Guid SubjectPersonId,
	string SubjectName,
	Guid ReporterUserId,
	string ReporterName,
	DateOnly OccurredOn,
	DateTimeOffset CreatedAt,
	DateTimeOffset? ResolvedAt,
	bool IsConfidential,
	IReadOnlyList<IncidentNoteDto> Notes,
	IncidentPermissions Can);

public sealed class SaveIncidentRequest
{
	public Guid SubjectPersonId { get; set; }
	public string Title { get; set; } = string.Empty;
	public string Description { get; set; } = string.Empty;
	public string Category { get; set; } = string.Empty;
	public IncidentSeverityLevel Severity { get; set; } = IncidentSeverityLevel.Medium;
	public DateOnly OccurredOn { get; set; }
	public bool IsConfidential { get; set; }
}

public sealed class ChangeIncidentStateRequest
{
	public IncidentState State { get; set; }
	/// <summary>Follow-up note (required to resolve).</summary>
	public string? Note { get; set; }
}

public sealed class AddIncidentNoteRequest
{
	public string Body { get; set; } = string.Empty;
}

public sealed record IncidentSummaryDto(int Open, int InReview, int HighSeverityOpen, int ResolvedLast30Days);
