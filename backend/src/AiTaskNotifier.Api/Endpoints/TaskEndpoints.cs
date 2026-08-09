using AiTaskNotifier.Api.Filters;
using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Application.Features.TaskRuns;
using AiTaskNotifier.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Görev uç noktaları. Tasarım hedefi: bir agent'ın tek <c>curl</c> ile iş görebilmesi.
/// </summary>
public static class TaskEndpoints
{
    /// <summary>Görev uç noktalarını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapTaskEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var group = app.MapGroup("/api/tasks")
            .WithTags("Tasks")
            .RequireRateLimiting(RateLimitPolicies.PerApiKey);

        group.MapPost("/", CreateAsync)
            .WithName("CreateTask")
            .WithSummary("Yeni görev açar")
            .WithDescription("ExternalId verilirse çağrı idempotenttir: aynı değerle ikinci istek mevcut görevi döner.")
            .WithValidation<CreateTaskRunRequest>()
            .RequireAuthorization(AuthorizationPolicies.TaskWrite)
            .Produces<TaskRunDetailResponse>(StatusCodes.Status201Created);

        group.MapGet("/", QueryAsync)
            .WithName("ListTasks")
            .WithSummary("Görevleri filtreli ve sayfalı listeler")
            .RequireAuthorization(AuthorizationPolicies.TaskRead);

        group.MapGet("/{id:guid}", GetAsync)
            .WithName("GetTask")
            .WithSummary("Görev ayrıntısını döner")
            .RequireAuthorization(AuthorizationPolicies.TaskRead)
            .Produces<TaskRunDetailResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:guid}", UpdateAsync)
            .WithName("UpdateTask")
            .WithSummary("Görevin bağlam ve sayaç alanlarını günceller")
            .WithValidation<UpdateTaskRunRequest>()
            .RequireAuthorization(AuthorizationPolicies.TaskWrite);

        group.MapPost("/{id:guid}/status", UpdateStatusAsync)
            .WithName("UpdateTaskStatus")
            .WithSummary("Görev durumunu değiştirir")
            .WithDescription(
                "Durum adı harf büyüklüğü ve ayırıcı toleranslıdır: 'tests_running', 'TestsRunning', " +
                "'tests running' aynı sonucu verir. Terminal durumlarda bildirim otomatik kuyruğa alınır.")
            .WithValidation<UpdateTaskStatusRequest>()
            .RequireAuthorization(AuthorizationPolicies.TaskWrite)
            .Produces<TaskRunDetailResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/complete", CompleteAsync)
            .WithName("CompleteTask")
            .WithSummary("Görevi başarı veya hata ile sonlandırır")
            .WithValidation<CompleteTaskRunRequest>()
            .RequireAuthorization(AuthorizationPolicies.TaskWrite);

        group.MapPost("/{id:guid}/cancel", CancelAsync)
            .WithName("CancelTask")
            .WithSummary("Görevi iptal eder")
            .WithValidation<CancelTaskRunRequest>()
            .RequireAuthorization(AuthorizationPolicies.TaskWrite);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteTask")
            .WithSummary("Görevi kalıcı olarak siler")
            .WithDescription(
                "Log, durum geçmişi ve göreve ait tüm bildirim kayıtları da silinir; henüz " +
                "gönderilmemiş bildirimler böylece telefona hiç ulaşmaz. Telefona daha önce " +
                "düşmüş bir bildirim uzaktan geri alınamaz (ntfy bunu desteklemiyor). " +
                "Çalışan bir görevi silmek yerine önce /cancel ile durdurmak tercih edilir.")
            .RequireAuthorization(AuthorizationPolicies.TaskWrite)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/logs", AddLogAsync)
            .WithName("AddTaskLog")
            .WithSummary("Göreve log satırı ekler")
            .WithValidation<AddTaskLogRequest>()
            .RequireAuthorization(AuthorizationPolicies.TaskWrite)
            .Produces<TaskLogResponse>(StatusCodes.Status201Created);

        group.MapGet("/{id:guid}/logs", GetLogsAsync)
            .WithName("GetTaskLogs")
            .WithSummary("Görevin log satırlarını döner")
            .RequireAuthorization(AuthorizationPolicies.TaskRead);

        return app;
    }

    private static async Task<Created<TaskRunDetailResponse>> CreateAsync(
        CreateTaskRunRequest request,
        ITaskRunService service,
        CancellationToken cancellationToken)
    {
        var task = await service.CreateAsync(request, cancellationToken).ConfigureAwait(false);
        return TypedResults.Created($"/api/tasks/{task.Id}", task);
    }

    private static async Task<Ok<PagedResult<TaskRunSummaryResponse>>> QueryAsync(
        ITaskRunService service,
        CancellationToken cancellationToken,
        [FromQuery] TaskRunStatus? status = null,
        [FromQuery] TaskKind? kind = null,
        [FromQuery] string? project = null,
        [FromQuery] string? branch = null,
        [FromQuery] string? agentName = null,
        [FromQuery] string? externalId = null,
        [FromQuery] bool? onlyActive = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        var query = new TaskRunQueryParameters
        {
            Status = status,
            Kind = kind,
            Project = project,
            Branch = branch,
            AgentName = agentName,
            ExternalId = externalId,
            OnlyActive = onlyActive,
            From = from,
            To = to,
            Search = search,
            Page = page,
            PageSize = pageSize,
        };

        var result = await service.QueryAsync(query, cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(result);
    }

    private static async Task<Ok<TaskRunDetailResponse>> GetAsync(
        Guid id,
        ITaskRunService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(id, cancellationToken).ConfigureAwait(false));

    private static async Task<Ok<TaskRunDetailResponse>> UpdateAsync(
        Guid id,
        UpdateTaskRunRequest request,
        ITaskRunService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(id, request, cancellationToken).ConfigureAwait(false));

    private static async Task<Ok<TaskRunDetailResponse>> UpdateStatusAsync(
        Guid id,
        UpdateTaskStatusRequest request,
        ITaskRunService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateStatusAsync(id, request, cancellationToken).ConfigureAwait(false));

    private static async Task<Ok<TaskRunDetailResponse>> CompleteAsync(
        Guid id,
        CompleteTaskRunRequest request,
        ITaskRunService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.CompleteAsync(id, request, cancellationToken).ConfigureAwait(false));

    private static async Task<Ok<TaskRunDetailResponse>> CancelAsync(
        Guid id,
        CancelTaskRunRequest request,
        ITaskRunService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.CancelAsync(id, request, cancellationToken).ConfigureAwait(false));

    private static async Task<NoContent> DeleteAsync(
        Guid id,
        ITaskRunService service,
        CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }

    private static async Task<Created<TaskLogResponse>> AddLogAsync(
        Guid id,
        AddTaskLogRequest request,
        ITaskRunService service,
        CancellationToken cancellationToken)
    {
        var log = await service.AddLogAsync(id, request, cancellationToken).ConfigureAwait(false);
        return TypedResults.Created($"/api/tasks/{id}/logs", log);
    }

    private static async Task<Ok<IReadOnlyList<TaskLogResponse>>> GetLogsAsync(
        Guid id,
        ITaskRunService service,
        CancellationToken cancellationToken,
        [FromQuery] int limit = 500) =>
        TypedResults.Ok(await service.GetLogsAsync(id, limit, cancellationToken).ConfigureAwait(false));
}
