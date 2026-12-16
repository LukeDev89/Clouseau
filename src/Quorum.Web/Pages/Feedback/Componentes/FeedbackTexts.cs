using Microsoft.Extensions.Localization;
using Quorum.Contracts.Feedback;

namespace Quorum.Web.Pages.Feedback.Componentes;

/// <summary>Texts and tones of the feedback states.</summary>
public static class FeedbackTexts
{
	public static string State(IStringLocalizer l, FeedbackReviewState state) => l["ReviewState" + state];

	public static string Tone(FeedbackReviewState state) => state switch
	{
		FeedbackReviewState.Pending => "default",
		FeedbackReviewState.InProgress => "warning",
		FeedbackReviewState.Shared => "info",
		_ => "success",
	};

	public static string Tone(FeedbackCycleState state) => state switch
	{
		FeedbackCycleState.Draft => "default",
		FeedbackCycleState.Open => "success",
		_ => "info",
	};

	public static string Cycle(IStringLocalizer l, FeedbackCycleState state) => l["CycleState" + state];

	public static string Average(decimal? average) => average is { } a ? a.ToString("0.00", System.Globalization.CultureInfo.CurrentCulture) : "-";
}
