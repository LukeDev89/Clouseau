using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;
using Quorum.Contracts.Errors;
using Quorum.Services.Common;

namespace Quorum.Api.Infrastructure;

/// <summary>
/// ProblemDetails with a stable <c>code</c> (and <c>args</c>, <c>errors</c> when applicable): the error format of the whole API. The
/// <c>detail</c> is the text of the code in the language of the request (Accept-Language, see UseQuorumRequestLocalization).
/// </summary>
public static class ApiProblems
{
	public static ProblemDetails Create(int status, string code, IReadOnlyList<object>? args = null, IDictionary<string, string[]>? errors = null)
	{
		var detail = ErrorTexts.Format(code, args is null ? null : [.. args]);
		var problem = errors is null ? new ProblemDetails() : new ValidationProblemDetails(errors);
		problem.Status = status;
		problem.Title = detail;
		problem.Detail = detail;
		problem.Extensions["code"] = code;
		if (args is { Count: > 0 })
			problem.Extensions["args"] = args.Select(a => a?.ToString()).ToArray();
		return problem;
	}

	public static ObjectResult Result(int status, string code, IReadOnlyList<object>? args = null) =>
		new(Create(status, code, args)) { StatusCode = status, ContentTypes = { "application/problem+json" } };
}

/// <summary>Maps business and validation exceptions to ProblemDetails; anything unexpected becomes a 500 without internal details.</summary>
public sealed class QuorumExceptionHandler(ILogger<QuorumExceptionHandler> logger) : IExceptionHandler
{
	public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
	{
		ProblemDetails problem;
		switch (exception)
		{
			case QuorumException q:
				problem = ApiProblems.Create(q.StatusCode, q.Code, q.Args);
				break;
			case ValidationException v:
				problem = ApiProblems.Create(400, ErrorCodes.Validation, errors: Group(v.Errors));
				break;
			case DbUpdateConcurrencyException:
				problem = ApiProblems.Create(409, ErrorCodes.Conflict);
				break;
			case OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested:
				return true;
			default:
				logger.LogError(exception, "Unhandled error in {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
				problem = ApiProblems.Create(500, ErrorCodes.Unexpected);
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
/// Validates with FluentValidation each action argument that has a registered IValidator (validators of all modules register themselves).
/// Error: 400 ProblemDetails with code <see cref="ErrorCodes.Validation"/> and the errors per field.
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
				var problem = ApiProblems.Create(400, ErrorCodes.Validation, errors: QuorumExceptionHandler.Group(result.Errors));
				context.Result = new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
				return;
			}
		}
		await next();
	}
}
