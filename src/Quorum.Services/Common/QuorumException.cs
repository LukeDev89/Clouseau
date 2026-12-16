using Quorum.Contracts.Errors;

namespace Quorum.Services.Common;

/// <summary>
/// Rejected business rule. The API turns it into ProblemDetails with <see cref="StatusCode"/> and the stable <see cref="Code"/> from
/// <see cref="ErrorCodes"/> (the web localizes it). <see cref="Args"/> are values for the text (for example, remaining attempts).
/// </summary>
public class QuorumException(string code, string message, int statusCode = 409, params object[] args) : Exception(message)
{
	public string Code { get; } = code;
	public int StatusCode { get; } = statusCode;
	public IReadOnlyList<object> Args { get; } = args;
}

/// <summary>404 with a stable code.</summary>
public sealed class NotFoundException(string message = "No se encontró el registro.", string code = ErrorCodes.NotFound)
	: QuorumException(code, message, 404);

/// <summary>403 from a visibility rule (the permission is enough but the person is not one of the user's people).</summary>
public sealed class ForbiddenException(string message = "No tenés permiso para esta acción.", string code = ErrorCodes.NoPermission)
	: QuorumException(code, message, 403);

/// <summary>400 for invalid data detected in the service (what FluentValidation does not cover).</summary>
public sealed class ValidationRuleException(string message, string code = ErrorCodes.Validation, params object[] args)
	: QuorumException(code, message, 400, args);
