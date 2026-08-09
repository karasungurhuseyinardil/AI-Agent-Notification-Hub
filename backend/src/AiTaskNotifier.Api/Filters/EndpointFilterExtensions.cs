namespace AiTaskNotifier.Api.Filters;

/// <summary>
/// Endpoint filtre kısayolları.
/// </summary>
public static class EndpointFilterExtensions
{
    /// <summary>Endpoint'e istek doğrulaması ekler.</summary>
    /// <typeparam name="TRequest">Doğrulanacak istek türü.</typeparam>
    /// <param name="builder">Endpoint kurucusu.</param>
    public static RouteHandlerBuilder WithValidation<TRequest>(this RouteHandlerBuilder builder)
        where TRequest : class
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .AddEndpointFilter<ValidationFilter<TRequest>>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
