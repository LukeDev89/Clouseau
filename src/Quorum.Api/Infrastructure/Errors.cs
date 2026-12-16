using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;
using Quorum.Contracts.Errores;
using Quorum.Services.Comun;

namespace Quorum.Api.Infrastructure;

/// <summary>ProblemDetails con <c>code</c> estable (y <c>args</c>, <c>errors</c> si corresponde): el formato de error de toda la API.</summary>
public static class ApiProblems
{
	public static ProblemDetails Create(int status, string code, string detail, IReadOnlyList<object>? args = null, IDictionary<string, string[]>? errors = null)
	{
		var problem = errors is null ? new ProblemDetails() : new ValidationProblemDetails(errors);
		problem.Status = status;
		problem.Title = detail;
		problem.Detail = detail;
		problem.Extensions["code"] = code;
		if (args is { Count: > 0 })
			problem.Extensions["args"] = args.Select(a => a?.ToString()).ToArray();
		return problem;
	}

	public static ObjectResult Result(int status, string code, string detail, IReadOnlyList<object>? args = null) =>
		new(Create(status, code, detail, args)) { StatusCode = status, ContentTypes = { "application/problem+json" } };
}

/// <summary>Excepciones de negocio y de validación a ProblemDetails; lo inesperado, 500 sin detalles internos.</summary>
public sealed class QuorumExceptionHandler(ILogger<QuorumExceptionHandler> logger) : IExceptionHandler
{
	public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
	{
		ProblemDetails problem;
		switch (exception)
		{
			case QuorumException q:
				problem = ApiProblems.Create(q.StatusCode, q.Code, q.Message, q.Args);
				break;
			case ValidationException v:
				problem = ApiProblems.Create(400, ErrorCodes.Validacion, "Hay datos inválidos.", errors: Group(v.Errors));
				break;
			case DbUpdateConcurrencyException:
				problem = ApiProblems.Create(409, ErrorCodes.Conflicto, "Otro usuario modificó el registro. Recargá e intentá de nuevo.");
				break;
			case OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested:
				return true;
			default:
				logger.LogError(exception, "Error no controlado en {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
				problem = ApiProblems.Create(500, ErrorCodes.Inesperado, "Ocurrió un error inesperado.");
				break;
		}
		httpContext.Response.StatusCode = problem.Status ?? 500;
		await httpContext.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json", cancellationToken);
		return true;
	}

	internal static Dictionary<string, string[]> Group(IEnumerable<FluentValidation.Results.ValidationFailure> failures) =>
		failures.GroupBy(f => f.PropertyName).ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).Distinct().ToArray());
}

/// <summary>
/// Valida con FluentValidation cada argumento de la acción que tenga un IValidator registrado (los de todos los módulos se registran solos).
/// Error: 400 ProblemDetails con code <see cref="ErrorCodes.Validacion"/> y los errores por campo.
/// </summary>
public sealed class ValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
	public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
	{
		foreach (var argument in context.ActionArguments.Values)
		{
			if (argument is null)
				continue;
			var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
			if (services.GetService(validatorType) is not IValidator validator)
				continue;
			var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
			if (!result.IsValid)
			{
				var problem = ApiProblems.Create(400, ErrorCodes.Validacion, "Hay datos inválidos.", errors: QuorumExceptionHandler.Group(result.Errors));
				context.Result = new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
				return;
			}
		}
		await next();
	}
}
