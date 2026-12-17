namespace PulseWatch.Infrastructure.Probing;

public sealed class ProbeWorkerOptions
{
    public const string SectionName = "ProbeWorker";

    public bool Enabled { get; set; } = true;
    public int PollIntervalMs { get; set; } = 2000;
    public int BatchSize { get; set; } = 20;
    public int MaxConcurrency { get; set; } = 10;
}
