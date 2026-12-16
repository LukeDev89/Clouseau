using Quorum.Contracts.Errors;

namespace Quorum.Services.Common;

/// <summary>
/// Rejected business rule. The API turns it into ProblemDetails with <see cref="StatusCode"/>, the stable <see cref="Code"/> from
/// <see cref="ErrorCodes"/> and the text of the code in the language of the request (<see cref="Message"/>, from ErrorMessages.resx).
/// <see cref="Args"/> are values for the text (for example, remaining attempts). There is no free text: every message is a code.
/// </summary>
public class QuorumException(string code, int statusCode = 409, params object[] args) : Exception(code)
{
	public string Code { get; } = code;
	public int StatusCode { get; } = statusCode;
	public IReadOnlyList<object> Args { get; } = args;

	/// <summary>Text of <see cref="Code"/> in the current culture (evaluated on each read: the API reads it with the request culture).</summary>
	public override string Message => ErrorTexts.Format(Code, [.. Args]);
}

/// <summary>404 with a stable code.</summary>
public sealed class NotFoundException(string code = ErrorCodes.NotFound) : QuorumException(code, 404);

/// <summary>403 from a visibility rule (the permission is enough but the person is not one of the user's people).</summary>
public sealed class ForbiddenException(string code = ErrorCodes.NoPermission) : QuorumException(code, 403);

/// <summary>400 for invalid data detected in the service (what FluentValidation does not cover).</summary>
public sealed class ValidationRuleException(string code = ErrorCodes.Validation, params object[] args) : QuorumException(code, 400, args);
