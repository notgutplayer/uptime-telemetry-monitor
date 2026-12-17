using PulseWatch.Application.DTOs;
using PulseWatch.Application.Services;

namespace PulseWatch.Api.Endpoints;

public static class MonitorEndpoints
{
    public static IEndpointRouteBuilder MapMonitorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/monitors").WithTags("Monitors");

        group.MapGet("/", async (MonitorService service, CancellationToken ct) =>
            Results.Ok(await service.GetAllAsync(ct)));

        group.MapGet("/{id:guid}", async (Guid id, MonitorService service, CancellationToken ct) =>
        {
            var monitor = await service.GetByIdAsync(id, ct);
            return monitor is null ? Results.NotFound() : Results.Ok(monitor);
        });

        group.MapPost("/", async (CreateMonitorRequest request, MonitorService service, CancellationToken ct) =>
        {
            try
            {
                var created = await service.CreateAsync(request, ct);
                return Results.Created($"/api/monitors/{created.Id}", created);
            }
            catch (ArgumentException ex)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [ex.ParamName ?? "request"] = [ex.Message]
                });
            }
        });

        group.MapPut("/{id:guid}", async (Guid id, UpdateMonitorRequest request, MonitorService service, CancellationToken ct) =>
        {
            try
            {
                var updated = await service.UpdateAsync(id, request, ct);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [ex.ParamName ?? "request"] = [ex.Message]
                });
            }
        });

        group.MapDelete("/{id:guid}", async (Guid id, MonitorService service, CancellationToken ct) =>
        {
            var deleted = await service.DeleteAsync(id, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        });

        group.MapGet("/{id:guid}/checks", async (Guid id, int? limit, MonitorService service, CancellationToken ct) =>
        {
            var monitor = await service.GetByIdAsync(id, ct);
            if (monitor is null)
                return Results.NotFound();

            var checks = await service.GetRecentChecksAsync(id, limit ?? 50, ct);
            return Results.Ok(checks);
        });

        group.MapPost("/{id:guid}/probe", async (
            Guid id,
            MonitorService monitorService,
            CheckExecutionService checkExecutionService,
            CancellationToken ct) =>
        {
            var monitor = await monitorService.GetByIdAsync(id, ct);
            if (monitor is null)
                return Results.NotFound();

            var result = await checkExecutionService.ExecuteAsync(monitor, ct);
            return Results.Ok(result);
        });

        return app;
    }
}
