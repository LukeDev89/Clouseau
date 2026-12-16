using Quorum.Contracts.Errores;

namespace Quorum.Services.Comun;

/// <summary>
/// Regla de negocio rechazada. La API la traduce a ProblemDetails con <see cref="StatusCode"/> y el <see cref="Code"/> estable de
/// <see cref="ErrorCodes"/> (la web lo traduce). <see cref="Args"/> son valores para el texto (por ejemplo, intentos restantes).
/// </summary>
public class QuorumException(string code, string message, int statusCode = 409, params object[] args) : Exception(message)
{
	public string Code { get; } = code;
	public int StatusCode { get; } = statusCode;
	public IReadOnlyList<object> Args { get; } = args;
}

/// <summary>404 con código estable.</summary>
public sealed class NotFoundException(string message = "No se encontró el registro.", string code = ErrorCodes.NoEncontrado)
	: QuorumException(code, message, 404);

/// <summary>403 por una regla de visibilidad (el permiso alcanza pero la persona no es de su gente).</summary>
public sealed class ForbiddenException(string message = "No tenés permiso para esta acción.", string code = ErrorCodes.SinPermiso)
	: QuorumException(code, message, 403);

/// <summary>400 por un dato inválido detectado en el servicio (lo que no cubre FluentValidation).</summary>
public sealed class ValidationRuleException(string message, string code = ErrorCodes.Validacion, params object[] args)
	: QuorumException(code, message, 400, args);
