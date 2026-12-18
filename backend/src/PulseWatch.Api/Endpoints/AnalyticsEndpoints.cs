using PulseWatch.Application.Services;

namespace PulseWatch.Api.Endpoints;

public static class AnalyticsEndpoints
{
    public static IEndpointRouteBuilder MapAnalyticsEndpoints(this IEndpointRouteBuilder app)
    {
        var monitorsGroup = app.MapGroup("/api/monitors").WithTags("Analytics");

        monitorsGroup.MapGet("/{id:guid}/metrics", async (
            Guid id,
            int? hours,
            MonitorService monitorService,
            AnalyticsService analyticsService,
            CancellationToken ct) =>
        {
            var monitor = await monitorService.GetByIdAsync(id, ct);
            if (monitor is null)
                return Results.NotFound();

            var summary = await analyticsService.GetSummaryAsync(id, hours ?? 24, ct);
            return Results.Ok(summary);
        });

        monitorsGroup.MapGet("/{id:guid}/hourly", async (
            Guid id,
            int? hours,
            MonitorService monitorService,
            AnalyticsService analyticsService,
            CancellationToken ct) =>
        {
            var monitor = await monitorService.GetByIdAsync(id, ct);
            if (monitor is null)
                return Results.NotFound();

            var buckets = await analyticsService.GetHourlyStatsAsync(id, hours ?? 168, ct);
            return Results.Ok(buckets);
        });

        monitorsGroup.MapGet("/{id:guid}/transitions", async (
            Guid id,
            int? hours,
            int? limit,
            MonitorService monitorService,
            AnalyticsService analyticsService,
            CancellationToken ct) =>
        {
            var monitor = await monitorService.GetByIdAsync(id, ct);
            if (monitor is null)
                return Results.NotFound();

            var transitions = await analyticsService.GetStateTransitionsAsync(id, hours ?? 168, limit ?? 50, ct);
            return Results.Ok(transitions);
        });

        var analyticsGroup = app.MapGroup("/api/analytics").WithTags("Analytics");
        analyticsGroup.MapPost("/refresh", async (AnalyticsService analyticsService, CancellationToken ct) =>
        {
            await analyticsService.RefreshHourlyStatsAsync(ct);
            return Results.Ok(new { refreshedAt = DateTimeOffset.UtcNow });
        });

        return app;
    }
}
