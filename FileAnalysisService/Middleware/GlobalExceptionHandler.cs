using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using FileAnalysisService.Exceptions;

namespace FileAnalysisService.Middleware;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // обработка отмены запроса клиентом
        if (exception is OperationCanceledException &&
            httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        // определение статуса и описания ошибки
        var (statusCode, title, detail) = exception switch
        {
            ArtifactNotFoundException => (
                StatusCodes.Status404NotFound,
                "Artifact not found",
                exception.Message),

            HttpRequestException => (
                StatusCodes.Status502BadGateway,
                "File Storing Service error",
                "Failed to retrieve artifact"),

            OperationCanceledException
                when exception.InnerException is TimeoutException => (
                StatusCodes.Status504GatewayTimeout,
                "File Storing Service timeout",
                "Artifact retrieval timed out"),

            ArtifactTooLargeException => (
                StatusCodes.Status413PayloadTooLarge,
                "Artifact too large",
                exception.Message),

            TimeoutException => (
                StatusCodes.Status504GatewayTimeout,
                "File Storing Service timeout",
                "Artifact retrieval timed out"),

            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal server error",
                "An unexpected error occurred")
        };

        // логирование серверных ошибок
        if (statusCode >= 500)
        {
            _logger.LogError(exception, "{Title}", title);
        }

        // формирование ответа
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
