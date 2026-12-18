using PulseWatch.Api.Endpoints;
using PulseWatch.Api.Health;
using PulseWatch.Infrastructure;
using PulseWatch.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "PulseWatch API",
        Version = "v1.0",
        Description = "Self-hosted Uptime & API Telemetry Monitor"
    });
});

builder.Services.AddPulseWatchInfrastructure(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgres");

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

// Apply embedded SQL migrations on startup
using (var scope = app.Services.CreateScope())
{
    var migrator = scope.ServiceProvider.GetRequiredService<DatabaseMigrator>();
    await migrator.MigrateAsync();
}

app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();

app.MapHealthChecks("/health");
app.MapMonitorEndpoints();
app.MapIncidentEndpoints();
app.MapAnalyticsEndpoints();
app.MapAlertEndpoints();

app.Run();

public partial class Program;
