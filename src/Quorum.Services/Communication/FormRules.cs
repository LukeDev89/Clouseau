using Quorum.Contracts.Communication;
using Quorum.Contracts.Errors;
using Quorum.Model.Communication;

namespace Quorum.Services.Communication;

/// <summary>A validated answer, ready to save.</summary>
public sealed record ValidAnswer(Guid QuestionId, string? Text, IReadOnlyList<string> Options);

/// <summary>Pure rules of the announcement forms (unit tested): building the questions and validating the answers.</summary>
public static class FormRules
{
	/// <summary>Questions of the model from the request (already validated by FluentValidation): trimmed, in order.</summary>
	public static List<PostQuestion> BuildQuestions(IEnumerable<PostQuestionInput> inputs) =>
		inputs.Select((q, i) => new PostQuestion
		{
			Position = i,
			Text = q.Text.Trim(),
			Kind = Enum.Parse<QuestionKind>(q.Kind),
			Options = QuestionKinds.IsChoice(q.Kind) ? CleanOptions(q.Options) : [],
			IsRequired = q.IsRequired,
		}).ToList();

	/// <summary>Whether the request keeps the same questions (text, type, options and required) in the same order.</summary>
	public static bool SameQuestions(IReadOnlyList<PostQuestion> current, IReadOnlyList<PostQuestionInput> requested)
	{
		var built = BuildQuestions(requested);
		return current.Count == built.Count && current.Zip(built).All(p =>
			p.First.Text == p.Second.Text && p.First.Kind == p.Second.Kind && p.First.IsRequired == p.Second.IsRequired
			&& p.First.Options.SequenceEqual(p.Second.Options));
	}

	public static List<string> CleanOptions(IEnumerable<string> options) =>
		options.Select(o => (o ?? string.Empty).Trim()).Where(o => o.Length > 0).ToList();

	/// <summary>
	/// Validates the answers against the questions: unknown questions are rejected, required ones must have a value, a single choice takes one
	/// option of the list and a multiple choice any of them. Returns only the answered questions.
	/// </summary>
	public static IReadOnlyList<ValidAnswer> Validate(IReadOnlyList<PostQuestion> questions, IReadOnlyList<FormAnswerInput> answers)
	{
		var known = questions.Select(q => q.Id).ToHashSet();
		if (answers.Any(a => !known.Contains(a.QuestionId)))
			throw new ValidationRuleException();
		var result = new List<ValidAnswer>();
		foreach (var question in questions)
		{
			var input = answers.LastOrDefault(a => a.QuestionId == question.Id);
			var text = string.IsNullOrWhiteSpace(input?.Text) ? null : input.Text.Trim();
			var options = CleanOptions(input?.Options ?? []).Distinct(StringComparer.Ordinal).ToList();
			if (question.Kind == QuestionKind.Text)
			{
				if (options.Count > 0 || text?.Length > WallLimits.AnswerMaxLength)
					throw new ValidationRuleException(ErrorCodes.Wall.InvalidAnswer, question.Text);
				if (text is null)
				{
					if (question.IsRequired)
						throw new ValidationRuleException(ErrorCodes.Wall.AnswerRequired, question.Text);
					continue;
				}
				result.Add(new ValidAnswer(question.Id, text, []));
				continue;
			}
			if (text is not null || options.Any(o => !question.Options.Contains(o)) || (question.Kind == QuestionKind.SingleChoice && options.Count > 1))
				throw new ValidationRuleException(ErrorCodes.Wall.InvalidAnswer, question.Text);
			if (options.Count == 0)
			{
				if (question.IsRequired)
					throw new ValidationRuleException(ErrorCodes.Wall.AnswerRequired, question.Text);
				continue;
			}
			// Keep the order of the question, not the order of the clicks.
			result.Add(new ValidAnswer(question.Id, null, question.Options.Where(options.Contains).ToList()));
		}
		return result;
	}

	/// <summary>Text of an answer for the Excel and the web: the text or the options separated by commas.</summary>
	public static string AnswerText(string? text, IReadOnlyList<string> options) => text ?? string.Join(", ", options);
}
