using InsureSure.Core.Interfaces;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace InsureSure.Api.Infrastructure;

public sealed class NotFoundException(string message = "Not found.") : Exception(message);
public sealed class ForbiddenException(string message) : Exception(message);
public sealed class BadRequestException : Exception
{
    public IReadOnlyList<string> Errors { get; }
    public BadRequestException(IEnumerable<string> errors) : base(string.Join(" ", errors)) => Errors = errors.ToList();
    public BadRequestException(string error) : this(new[] { error }) { }
}

/// <summary>Turns the engine's domain exceptions into RFC 7807 problem responses with readable messages.</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problems, ILogger<DomainExceptionHandler> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        var (status, title, errors) = ex switch
        {
            NotFoundException e => (404, e.Message, (IReadOnlyList<string>)Array.Empty<string>()),
            ForbiddenException e => (403, e.Message, Array.Empty<string>()),
            UnauthorizedAccessException => (401, "Please sign in again.", Array.Empty<string>()),
            BadRequestException e => (400, e.Errors.FirstOrDefault() ?? "Invalid request.", e.Errors),
            PolicyValidationException e => (400, e.Errors.FirstOrDefault() ?? e.Message, e.Errors),
            DecisionValidationException e => (400, e.Errors.FirstOrDefault() ?? e.Message, e.Errors),
            ClaimActionException e => (400, e.Message, new[] { e.Message }),
            FileValidationException e => (400, $"Upload rejected: {e.Message}", new[] { e.Message }),
            _ => (500, "Something went wrong on our side.", Array.Empty<string>())
        };
        if (status == 500) log.LogError(ex, "Unhandled exception");

        http.Response.StatusCode = status;
        var details = new ProblemDetails { Status = status, Title = title };
        if (errors.Count > 0) details.Extensions["errors"] = errors;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = details, Exception = ex });
    }
}
