using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Services;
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
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        services.AddSingleton<DatabaseMigrator>();

        services.AddScoped<IMonitorRepository, MonitorRepository>();
        services.AddScoped<ICheckResultRepository, CheckResultRepository>();
        services.AddScoped<IIncidentRepository, IncidentRepository>();
        services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();

        services.AddScoped<MonitorService>();
        services.AddScoped<CheckExecutionService>();
        services.AddScoped<AnalyticsService>();

        services.AddSingleton<SslCertificateInspector>();
        services.AddHttpClient(HttpEndpointProber.HttpClientName, client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PulseWatch/0.2 (+https://github.com/pulsewatch)");
        });
        services.AddScoped<IEndpointProber, HttpEndpointProber>();

        services.Configure<ProbeWorkerOptions>(configuration.GetSection(ProbeWorkerOptions.SectionName));
        services.AddHostedService<ProbeWorkerService>();
        services.AddHostedService<StatsRefreshWorker>();

        return services;
    }
}
