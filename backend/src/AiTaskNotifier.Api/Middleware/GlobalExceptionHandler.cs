using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AiTaskNotifier.Api.Middleware;

/// <summary>
/// Yakalanmamış tüm istisnaları RFC 7807 <c>ProblemDetails</c> yanıtına çevirir.
/// Beklenen hata türleri anlamlı HTTP kodlarına eşlenir; beklenmeyenler 500 döner
/// ve ayrıntısı istemciye sızmaz.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetails;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    /// <summary>Yeni bir <see cref="GlobalExceptionHandler"/> oluşturur.</summary>
    /// <param name="problemDetails">ProblemDetails servisi.</param>
    /// <param name="environment">Barındırma ortamı.</param>
    /// <param name="logger">Günlükçü.</param>
    public GlobalExceptionHandler(
        IProblemDetailsService problemDetails,
        IHostEnvironment environment,
        ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetails = problemDetails;
        _environment = environment;
        _logger = logger;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var (statusCode, title) = Map(exception);

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "İşlenmemiş hata: {Path}", httpContext.Request.Path);
        }
        else
        {
            _logger.LogWarning(
                "İstek reddedildi ({StatusCode}): {Path} — {Message}",
                statusCode,
                httpContext.Request.Path,
                exception.Message);
        }

        httpContext.Response.StatusCode = statusCode;

        var detail = statusCode >= StatusCodes.Status500InternalServerError && !_environment.IsDevelopment()
            ? "Beklenmeyen bir hata oluştu. Ayrıntılar sunucu günlüklerinde."
            : exception.Message;

        return await _problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path,
            },
        }).ConfigureAwait(false);
    }

    private static (int StatusCode, string Title) Map(Exception exception) => exception switch
    {
        NotFoundException => (StatusCodes.Status404NotFound, "Kaynak bulunamadı"),
        BadRequestException => (StatusCodes.Status400BadRequest, "Geçersiz istek"),

        // Bozuk JSON veya çözülemeyen parametre: istemci hatası, sunucu hatası değil.
        BadHttpRequestException => (StatusCodes.Status400BadRequest, "İstek gövdesi okunamadı"),
        InvalidStatusTransitionException => (StatusCodes.Status409Conflict, "Geçersiz durum geçişi"),
        DomainException => (StatusCodes.Status409Conflict, "İş kuralı ihlali"),
        FluentValidation.ValidationException => (StatusCodes.Status422UnprocessableEntity, "Doğrulama hatası"),
        OperationCanceledException => (StatusCodesExtra.ClientClosedRequest, "İstek iptal edildi"),
        _ => (StatusCodes.Status500InternalServerError, "Sunucu hatası"),
    };
}

/// <summary>
/// Standart dışı ama yaygın kullanılan durum kodları.
/// </summary>
internal static class StatusCodesExtra
{
    /// <summary>İstemci bağlantıyı kapattı (nginx kaynaklı yaygın kod).</summary>
    public const int ClientClosedRequest = 499;
}
