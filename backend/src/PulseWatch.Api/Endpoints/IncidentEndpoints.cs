using PulseWatch.Application.Services;

namespace PulseWatch.Api.Endpoints;

public static class IncidentEndpoints
{
    public static IEndpointRouteBuilder MapIncidentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/incidents").WithTags("Incidents");

        group.MapGet("/", async (Guid? monitorId, int? limit, MonitorService service, CancellationToken ct) =>
        {
            var incidents = await service.GetIncidentsAsync(monitorId, limit ?? 50, ct);
            return Results.Ok(incidents);
        });

        return app;
    }
}
