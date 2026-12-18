import { useCallback, useEffect, useState } from 'react';
import {
  Activity,
  AlertTriangle,
  CheckCircle2,
  Clock,
  Play,
  Plus,
  RefreshCw,
  ShieldCheck,
  Trash2,
  XCircle
} from 'lucide-react';
import {
  api,
  type AlertChannel,
  type CheckResult,
  type CreateMonitorPayload,
  type Incident,
  type MonitorMetricsSummary,
  type MonitorTarget
} from './api/client';
import { AddMonitorModal } from './components/AddMonitorModal';
import { AlertChannelsPanel } from './components/AlertChannelsPanel';
import { LatencyChart } from './components/LatencyChart';

export default function App() {
  const [monitors, setMonitors] = useState<MonitorTarget[]>([]);
  const [metricsMap, setMetricsMap] = useState<Record<string, MonitorMetricsSummary>>({});
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [checks, setChecks] = useState<CheckResult[]>([]);
  const [incidents, setIncidents] = useState<Incident[]>([]);
  const [alertChannels, setAlertChannels] = useState<AlertChannel[]>([]);
  const [windowHours, setWindowHours] = useState<number>(24);
  const [showAddModal, setShowAddModal] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadAll = useCallback(async () => {
    try {
      setError(null);
      const [mList, incList, chList] = await Promise.all([
        api.getMonitors(),
        api.getIncidents(undefined, 30),
        api.getAlertChannels()
      ]);
      setMonitors(mList);
      setIncidents(incList);
      setAlertChannels(chList);

      const summaries = await Promise.all(
        mList.map(async (m) => [m.id, await api.getMetrics(m.id, windowHours)] as const)
      );
      setMetricsMap(Object.fromEntries(summaries));

      if (mList.length > 0 && (!selectedId || !mList.some((m) => m.id === selectedId))) {
        setSelectedId(mList[0].id);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to connect to PulseWatch API');
    } finally {
      setLoading(false);
    }
  }, [selectedId, windowHours]);

  useEffect(() => {
    loadAll();
    const timer = setInterval(loadAll, 15000);
    return () => clearInterval(timer);
  }, [loadAll]);

  useEffect(() => {
    if (!selectedId) {
      setChecks([]);
      return;
    }
    api.getChecks(selectedId, 60).then(setChecks).catch(() => setChecks([]));
  }, [selectedId, metricsMap]);

  const handleCreateMonitor = async (payload: CreateMonitorPayload) => {
    const created = await api.createMonitor(payload);
    setSelectedId(created.id);
    await loadAll();
  };

  const handleDeleteMonitor = async (id: string) => {
    await api.deleteMonitor(id);
    if (selectedId === id) setSelectedId(null);
    await loadAll();
  };

  const handleProbeNow = async (id: string) => {
    await api.probeMonitor(id);
    await loadAll();
  };

  const handleRefreshStats = async () => {
    await api.refreshAnalytics();
    await loadAll();
  };

  const selectedMonitor = monitors.find((m) => m.id === selectedId) ?? null;
  const selectedMetrics = selectedId ? metricsMap[selectedId] : null;
  const operationalCount = Object.values(metricsMap).filter((m) => m.currentStatus === 'Up').length;
  const activeIncidentsCount = incidents.filter((i) => i.isActive).length;
  const p95Values = Object.values(metricsMap)
    .map((m) => m.p95LatencyMs)
    .filter((v): v is number => v !== null);
  const avgP95 = p95Values.length > 0 ? Math.round(p95Values.reduce((a, b) => a + b, 0) / p95Values.length) : null;

  return (
    <div className="min-h-screen bg-slate-950 text-slate-100">
      {/* Header */}
      <header className="border-b border-slate-800/80 bg-slate-950/90 backdrop-blur">
        <div className="mx-auto flex max-w-7xl items-center justify-between px-4 py-4 sm:px-6">
          <div className="flex items-center gap-3">
            <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-sky-500/15 text-sky-400 ring-1 ring-sky-500/30">
              <Activity className="h-5 w-5" />
            </div>
            <div>
              <h1 className="text-base font-bold tracking-tight text-white">PulseWatch</h1>
              <p className="text-xs text-slate-400">Self-Hosted Uptime & API Telemetry</p>
            </div>
          </div>

          <div className="flex items-center gap-2">
            <button
              onClick={handleRefreshStats}
              className="inline-flex items-center gap-1.5 rounded-lg border border-slate-800 bg-slate-900 px-3 py-2 text-xs font-medium text-slate-300 hover:bg-slate-800"
              title="Refresh Materialized View & reload"
            >
              <RefreshCw className="h-3.5 w-3.5" />
              Refresh
            </button>
            <button
              onClick={() => setShowAddModal(true)}
              className="inline-flex items-center gap-1.5 rounded-lg bg-sky-500 px-3.5 py-2 text-xs font-semibold text-slate-950 hover:bg-sky-400"
            >
              <Plus className="h-4 w-4" />
              Add Monitor
            </button>
          </div>
        </div>
      </header>

      <main className="mx-auto max-w-7xl space-y-6 px-4 py-6 sm:px-6">
        {error && (
          <div className="rounded-lg border border-rose-500/30 bg-rose-500/10 p-3 text-xs text-rose-300">
            API Error: {error}
          </div>
        )}

        {/* KPI Cards */}
        <section className="grid grid-cols-2 gap-4 lg:grid-cols-4">
          <KpiCard label="Monitored Endpoints" value={String(monitors.length)} icon={<Activity className="h-4 w-4 text-sky-400" />} />
          <KpiCard
            label="Operational"
            value={`${operationalCount} / ${monitors.length}`}
            icon={<CheckCircle2 className="h-4 w-4 text-emerald-400" />}
          />
          <KpiCard
            label="Active Incidents"
            value={String(activeIncidentsCount)}
            icon={<AlertTriangle className={`h-4 w-4 ${activeIncidentsCount > 0 ? 'text-rose-400' : 'text-slate-400'}`} />}
          />
          <KpiCard
            label={`Fleet Avg p95 (${windowHours}h)`}
            value={avgP95 != null ? `${avgP95} ms` : '—'}
            icon={<Clock className="h-4 w-4 text-amber-400" />}
          />
        </section>

        {/* Main Split Layout */}
        <section className="grid grid-cols-1 gap-6 lg:grid-cols-12">
          {/* Monitors List */}
          <div className="space-y-3 lg:col-span-5">
            <div className="flex items-center justify-between">
              <h2 className="text-sm font-semibold text-slate-200">Endpoints</h2>
              <div className="flex gap-1 rounded-lg border border-slate-800 bg-slate-900 p-0.5 text-xs">
                {[24, 168, 720].map((h) => (
                  <button
                    key={h}
                    onClick={() => setWindowHours(h)}
                    className={`rounded-md px-2 py-1 ${
                      windowHours === h ? 'bg-sky-500/20 text-sky-400' : 'text-slate-400 hover:text-slate-200'
                    }`}
                  >
                    {h === 24 ? '24h' : h === 168 ? '7d' : '30d'}
                  </button>
                ))}
              </div>
            </div>

            {loading ? (
              <div className="rounded-xl border border-slate-800 bg-slate-900/40 p-6 text-center text-xs text-slate-500">
                Loading monitors...
              </div>
            ) : monitors.length === 0 ? (
              <div className="rounded-xl border border-dashed border-slate-800 bg-slate-900/30 p-8 text-center text-xs text-slate-400">
                No endpoints configured yet. Click <span className="font-semibold text-sky-400">Add Monitor</span> to start tracking uptime & latency.
              </div>
            ) : (
              <div className="space-y-2.5">
                {monitors.map((m) => {
                  const summary = metricsMap[m.id];
                  const isSelected = m.id === selectedId;
                  const status = summary?.currentStatus ?? 'Unknown';

                  return (
                    <div
                      key={m.id}
                      onClick={() => setSelectedId(m.id)}
                      className={`cursor-pointer rounded-xl border p-4 transition ${
                        isSelected
                          ? 'border-sky-500/60 bg-slate-900'
                          : 'border-slate-800 bg-slate-900/50 hover:border-slate-700'
                      }`}
                    >
                      <div className="flex items-start justify-between gap-2">
                        <div className="min-w-0">
                          <div className="flex items-center gap-2">
                            <StatusBadge status={status} />
                            <h3 className="truncate text-sm font-semibold text-white">{m.name}</h3>
                          </div>
                          <p className="mt-1 truncate font-mono text-xs text-slate-400">{m.url}</p>
                        </div>

                        <div className="flex items-center gap-1" onClick={(e) => e.stopPropagation()}>
                          <button
                            onClick={() => handleProbeNow(m.id)}
                            className="rounded-md p-1.5 text-slate-400 hover:bg-slate-800 hover:text-sky-400"
                            title="Probe now"
                          >
                            <Play className="h-3.5 w-3.5" />
                          </button>
                          <button
                            onClick={() => handleDeleteMonitor(m.id)}
                            className="rounded-md p-1.5 text-slate-400 hover:bg-slate-800 hover:text-rose-400"
                            title="Delete monitor"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        </div>
                      </div>

                      <div className="mt-3 flex flex-wrap items-center gap-3 text-xs text-slate-400">
                        <span>
                          SLA:{' '}
                          <strong className="text-slate-200">
                            {summary && summary.totalChecks > 0 ? `${summary.uptimePercent.toFixed(2)}%` : '—'}
                          </strong>
                        </span>
                        <span>
                          p95:{' '}
                          <strong className="text-slate-200">
                            {summary?.p95LatencyMs != null ? `${Math.round(summary.p95LatencyMs)}ms` : '—'}
                          </strong>
                        </span>
                        {summary?.sslDaysRemaining != null && (
                          <span className="inline-flex items-center gap-1 text-emerald-400">
                            <ShieldCheck className="h-3.5 w-3.5" />
                            SSL {summary.sslDaysRemaining}d
                          </span>
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </div>

          {/* Detail Inspector */}
          <div className="space-y-4 lg:col-span-7">
            {selectedMonitor && selectedMetrics ? (
              <>
                <div className="rounded-xl border border-slate-800 bg-slate-900/60 p-5">
                  <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
                    <div>
                      <h2 className="text-base font-semibold text-white">{selectedMonitor.name}</h2>
                      <p className="font-mono text-xs text-slate-400">
                        {selectedMonitor.method} {selectedMonitor.url} • every {selectedMonitor.intervalSeconds}s
                      </p>
                    </div>
                    <button
                      onClick={() => handleProbeNow(selectedMonitor.id)}
                      className="inline-flex items-center gap-1.5 rounded-lg bg-slate-800 px-3 py-1.5 text-xs font-medium text-sky-400 hover:bg-slate-700"
                    >
                      <Play className="h-3.5 w-3.5" />
                      Probe Now
                    </button>
                  </div>

                  <div className="mb-4 grid grid-cols-2 gap-3 sm:grid-cols-4">
                    <MiniStat label="SLA Uptime" value={selectedMetrics.totalChecks > 0 ? `${selectedMetrics.uptimePercent.toFixed(2)}%` : '—'} />
                    <MiniStat label="p50 Latency" value={selectedMetrics.p50LatencyMs != null ? `${Math.round(selectedMetrics.p50LatencyMs)} ms` : '—'} />
                    <MiniStat label="p95 Latency" value={selectedMetrics.p95LatencyMs != null ? `${Math.round(selectedMetrics.p95LatencyMs)} ms` : '—'} />
                    <MiniStat label="p99 Latency" value={selectedMetrics.p99LatencyMs != null ? `${Math.round(selectedMetrics.p99LatencyMs)} ms` : '—'} />
                  </div>

                  <LatencyChart checks={checks} p95={selectedMetrics.p95LatencyMs} />
                </div>

                {/* Recent Incidents */}
                <div className="rounded-xl border border-slate-800 bg-slate-900/60 p-5">
                  <h3 className="mb-3 text-sm font-semibold text-white">Recent Incidents</h3>
                  {incidents.length === 0 ? (
                    <p className="text-xs text-slate-500">No incidents recorded. All systems nominal.</p>
                  ) : (
                    <ul className="divide-y divide-slate-800 text-xs">
                      {incidents.slice(0, 8).map((inc) => (
                        <li key={inc.id} className="flex items-center justify-between py-2.5">
                          <div className="flex items-center gap-2">
                            {inc.isActive ? (
                              <XCircle className="h-4 w-4 text-rose-500" />
                            ) : (
                              <CheckCircle2 className="h-4 w-4 text-emerald-500" />
                            )}
                            <div>
                              <p className="font-medium text-slate-200">{inc.cause}</p>
                              <p className="text-[11px] text-slate-500">
                                Started {new Date(inc.startedAt).toLocaleString()}
                                {inc.resolvedAt ? ` • Resolved ${new Date(inc.resolvedAt).toLocaleString()}` : ' • Ongoing'}
                              </p>
                            </div>
                          </div>
                          <span
                            className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${
                              inc.isActive ? 'bg-rose-500/15 text-rose-400' : 'bg-emerald-500/15 text-emerald-400'
                            }`}
                          >
                            {inc.isActive ? 'ACTIVE' : 'RESOLVED'}
                          </span>
                        </li>
                      ))}
                    </ul>
                  )}
                </div>
              </>
            ) : (
              <div className="flex h-64 items-center justify-center rounded-xl border border-slate-800 bg-slate-900/40 text-xs text-slate-500">
                Select a monitor to inspect latency percentiles and telemetry.
              </div>
            )}

            <AlertChannelsPanel
              channels={alertChannels}
              onCreate={async (t, u) => {
                await api.createAlertChannel(t, u);
                await loadAll();
              }}
              onDelete={async (id) => {
                await api.deleteAlertChannel(id);
                await loadAll();
              }}
              onSendTest={() => api.sendTestAlert().then(() => undefined)}
            />
          </div>
        </section>
      </main>

      {showAddModal && (
        <AddMonitorModal onClose={() => setShowAddModal(false)} onSubmit={handleCreateMonitor} />
      )}
    </div>
  );
}

function KpiCard({ label, value, icon }: { label: string; value: string; icon: React.ReactNode }) {
  return (
    <div className="rounded-xl border border-slate-800 bg-slate-900/60 p-4">
      <div className="flex items-center justify-between text-xs text-slate-400">
        <span>{label}</span>
        {icon}
      </div>
      <div className="mt-2 text-2xl font-bold tracking-tight text-white">{value}</div>
    </div>
  );
}

function MiniStat({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-lg border border-slate-800 bg-slate-950/60 p-3">
      <p className="text-[11px] text-slate-400">{label}</p>
      <p className="mt-1 text-base font-semibold text-white">{value}</p>
    </div>
  );
}

function StatusBadge({ status }: { status: 'Up' | 'Down' | 'Unknown' }) {
  const color =
    status === 'Up'
      ? 'bg-emerald-500'
      : status === 'Down'
        ? 'bg-rose-500'
        : 'bg-slate-500';
  return <span className={`inline-block h-2.5 w-2.5 shrink-0 rounded-full ${color}`} title={status} />;
}
