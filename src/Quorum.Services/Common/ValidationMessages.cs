using FluentValidation;
using Quorum.Contracts.Errors;

namespace Quorum.Services.Common;

public static class ValidationMessages
{
	/// <summary>
	/// Error of the rule as a code of <see cref="ErrorCodes"/>: the message is the text of the code in the language of the request
	/// (evaluated when validating, not when the validator is built).
	/// </summary>
	public static IRuleBuilderOptions<T, TProperty> WithError<T, TProperty>(this IRuleBuilderOptions<T, TProperty> rule, string code, params object[] args) =>
		rule.WithErrorCode(code).WithMessage(_ => ErrorTexts.Format(code, args));
}
