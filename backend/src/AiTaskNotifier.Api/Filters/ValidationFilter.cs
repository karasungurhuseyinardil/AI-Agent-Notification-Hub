using FluentValidation;

namespace AiTaskNotifier.Api.Filters;

/// <summary>
/// İstek gövdesini FluentValidation ile doğrular ve hatalıysa 422 döner.
/// Her endpoint'te elle doğrulama çağırma tekrarını ortadan kaldırır.
/// </summary>
/// <typeparam name="TRequest">Doğrulanacak istek türü.</typeparam>
public sealed class ValidationFilter<TRequest> : IEndpointFilter
    where TRequest : class
{
    private readonly IValidator<TRequest>? _validator;

    /// <summary>Yeni bir <see cref="ValidationFilter{TRequest}"/> oluşturur.</summary>
    /// <param name="validator">Kayıtlı doğrulayıcı; yoksa filtre sessizce geçer.</param>
    public ValidationFilter(IValidator<TRequest>? validator = null) => _validator = validator;

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (_validator is null)
        {
            return await next(context).ConfigureAwait(false);
        }

        var request = context.Arguments.OfType<TRequest>().FirstOrDefault();

        if (request is null)
        {
            return await next(context).ConfigureAwait(false);
        }

        var result = await _validator
            .ValidateAsync(request, context.HttpContext.RequestAborted)
            .ConfigureAwait(false);

        if (result.IsValid)
        {
            return await next(context).ConfigureAwait(false);
        }

        var errors = result.Errors
            .GroupBy(failure => failure.PropertyName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorMessage).ToArray());

        // TypedResults.ValidationProblem her zaman 400 döner; sözleşmede 422 ilan edildiği için
        // durum kodu açıkça set ediliyor.
        return TypedResults.Problem(new HttpValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status422UnprocessableEntity,
            Title = "Doğrulama hatası",
            Instance = context.HttpContext.Request.Path,
        });
    }
}
