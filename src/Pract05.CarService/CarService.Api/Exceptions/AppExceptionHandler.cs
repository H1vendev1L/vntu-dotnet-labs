using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CarService.Api.Exceptions;

public sealed class AppExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<AppExceptionHandler> _logger;

    public AppExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ILogger<AppExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        (int statusCode, string title, string detail) = exception switch
        {
            NotFoundException ex => (StatusCodes.Status404NotFound, "Ресурс не знайдено", ex.Message),
            ConflictException ex => (StatusCodes.Status409Conflict, "Конфлікт стану або даних", ex.Message),
            BadRequestException ex => (StatusCodes.Status400BadRequest, "Некоректний запит", ex.Message),
            UnauthorizedException ex => (StatusCodes.Status401Unauthorized, "Потрібна авторизація", ex.Message),
            ForbiddenException ex => (StatusCodes.Status403Forbidden, "Доступ заборонено", ex.Message),
            _ => (StatusCodes.Status500InternalServerError, "Внутрішня помилка сервера", "Сталася неочікувана помилка.")
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Неперехоплений виняток під час обробки {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            _logger.LogWarning("Помилка {StatusCode}: {Message}", statusCode, exception.Message);
        }

        httpContext.Response.StatusCode = statusCode;

        ProblemDetails problemDetails = new()
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails
        });
    }
}