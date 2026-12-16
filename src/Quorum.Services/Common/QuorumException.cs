using Quorum.Contracts.Errors;

namespace Quorum.Services.Common;

/// <summary>
/// Rule de negocio rejected. La API la traduce a ProblemDetails with <see cref="StatusCode"/> y el <see cref="Code"/> estable de
/// <see cref="ErrorCodes"/> (la web lo traduce). <see cref="Args"/> son values para el text (por ejemplo, attempts remaining).
/// </summary>
public class QuorumException(string code, string message, int statusCode = 409, params object[] args) : Exception(message)
{
	public string Code { get; } = code;
	public int StatusCode { get; } = statusCode;
	public IReadOnlyList<object> Args { get; } = args;
}

/// <summary>404 with código estable.</summary>
public sealed class NotFoundException(string message = "No se encontró el registro.", string code = ErrorCodes.NotFound)
	: QuorumException(code, message, 404);

/// <summary>403 por una rule de visibility (el permission alcanza pero la person no es de su people).</summary>
public sealed class ForbiddenException(string message = "No tenés permiso para esta acción.", string code = ErrorCodes.NoPermission)
	: QuorumException(code, message, 403);

/// <summary>400 por un dato inválido detectado en el servicio (lo que no cubre FluentValidation).</summary>
public sealed class ValidationRuleException(string message, string code = ErrorCodes.Validation, params object[] args)
	: QuorumException(code, message, 400, args);
