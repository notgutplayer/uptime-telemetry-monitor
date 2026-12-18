using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Services;
using PulseWatch.Infrastructure.Notifications;
using PulseWatch.Infrastructure.Persistence;
using PulseWatch.Infrastructure.Persistence.Repositories;
using PulseWatch.Infrastructure.Probing;

namespace PulseWatch.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPulseWatchInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        DapperTypeHandlers.Register();

        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        services.AddSingleton<DatabaseMigrator>();

        services.AddScoped<IMonitorRepository, MonitorRepository>();
        services.AddScoped<ICheckResultRepository, CheckResultRepository>();
        services.AddScoped<IIncidentRepository, IncidentRepository>();
        services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
        services.AddScoped<IAlertChannelRepository, AlertChannelRepository>();

        services.AddScoped<MonitorService>();
        services.AddScoped<CheckExecutionService>();
        services.AddScoped<AnalyticsService>();
        services.AddScoped<AlertService>();

        services.AddSingleton<SslCertificateInspector>();
        services.AddHttpClient(HttpEndpointProber.HttpClientName, client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PulseWatch/1.0 (+https://github.com/notgutplayer/uptime-telemetry-monitor)");
        });
        services.AddHttpClient(WebhookAlertDispatcher.HttpClientName);
        services.AddScoped<IEndpointProber, HttpEndpointProber>();
        services.AddScoped<IAlertDispatcher, WebhookAlertDispatcher>();

        services.Configure<ProbeWorkerOptions>(configuration.GetSection(ProbeWorkerOptions.SectionName));
        services.AddHostedService<ProbeWorkerService>();
        services.AddHostedService<StatsRefreshWorker>();

        return services;
    }
}
