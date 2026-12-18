using PulseWatch.Application.DTOs;
using PulseWatch.Application.Services;

namespace PulseWatch.Api.Endpoints;

public static class AlertEndpoints
{
    public static IEndpointRouteBuilder MapAlertEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/alerts").WithTags("Alerts");

        group.MapGet("/", async (AlertService service, CancellationToken ct) =>
            Results.Ok(await service.GetAllAsync(ct)));

        group.MapPost("/", async (CreateAlertChannelRequest request, AlertService service, CancellationToken ct) =>
        {
            try
            {
                var created = await service.CreateAsync(request, ct);
                return Results.Created($"/api/alerts/{created.Id}", created);
            }
            catch (ArgumentException ex)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [ex.ParamName ?? "request"] = [ex.Message]
                });
            }
        });

        group.MapDelete("/{id:guid}", async (Guid id, AlertService service, CancellationToken ct) =>
        {
            var deleted = await service.DeleteAsync(id, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        });

        group.MapPost("/test", async (AlertService service, CancellationToken ct) =>
        {
            await service.SendTestAsync(ct);
            return Results.Ok(new { sentAt = DateTimeOffset.UtcNow });
        });

        return app;
    }
}
