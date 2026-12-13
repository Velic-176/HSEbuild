using System.Net;
using System.Text.Json;
using ApiGateway.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ApiGateway.Middleware;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException &&httpContext.RequestAborted.IsCancellationRequested)
            return true;

        var (statusCode, title, detail) = exception switch
        {
            SubmissionNotCreatedException => (
                StatusCodes.Status400BadRequest,
                "Submission rejected",
                "Submission was rejected before creation"),

            HttpRequestException
                { StatusCode: HttpStatusCode.RequestEntityTooLarge } => (
                StatusCodes.Status413PayloadTooLarge,
                "Artifact too large",
                "Artifact size exceeds the allowed limit"),

            HttpRequestException
                { StatusCode: HttpStatusCode.GatewayTimeout } => (
                StatusCodes.Status504GatewayTimeout,
                "Service timeout",
                "An internal service request timed out"),

            OperationCanceledException
                { InnerException: TimeoutException } => (
                StatusCodes.Status504GatewayTimeout,
                "Service timeout",
                "An internal service request timed out"),

            HttpRequestException => (
                StatusCodes.Status502BadGateway,
                "Service communication error",
                "Failed to communicate with an internal service"),

            JsonException => (
                StatusCodes.Status502BadGateway,
                "Invalid service response",
                "An internal service returned invalid data"),

            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal server error",
                "An unexpected error occurred")
        };

        if (statusCode >= 500)
            _logger.LogError(exception, "{Title}", title);

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        httpContext.Response.StatusCode = statusCode;

        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);

        return true;
    }
}
