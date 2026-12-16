using Microsoft.Extensions.Localization;
using Quorum.Contracts.Incidencias;

namespace Quorum.Web.Pages.Incidencias.Componentes;

/// <summary>Texts and tones of the incident states and severities.</summary>
public static class IncidentTexts
{
	public static string Severity(IStringLocalizer l, IncidentSeverityLevel severity) => l["Severity" + severity];

	public static string State(IStringLocalizer l, IncidentState state) => l["State" + state];

	public static string SeverityTone(IncidentSeverityLevel severity) => severity switch
	{
		IncidentSeverityLevel.High => "error",
		IncidentSeverityLevel.Medium => "warning",
		_ => "info",
	};

	public static string StateTone(IncidentState state) => state switch
	{
		IncidentState.Open => "warning",
		IncidentState.InReview => "info",
		_ => "success",
	};
}
