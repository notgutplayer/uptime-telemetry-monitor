import type { CheckResult } from '../api/client';

interface LatencyChartProps {
  checks: CheckResult[];
  p95?: number | null;
}

export function LatencyChart({ checks, p95 }: LatencyChartProps) {
  const ordered = [...checks].reverse();

  if (ordered.length === 0) {
    return (
      <div className="flex h-48 items-center justify-center rounded-lg border border-slate-800 bg-slate-900/50 text-sm text-slate-500">
        No telemetry samples yet. Click "Probe Now" or wait for the background worker.
      </div>
    );
  }

  const width = 680;
  const height = 180;
  const padX = 36;
  const padY = 18;
  const maxLatency = Math.max(100, ...ordered.map((c) => c.latencyMs), p95 ?? 0);

  const points = ordered.map((c, idx) => {
    const x =
      ordered.length === 1
        ? width / 2
        : padX + (idx / (ordered.length - 1)) * (width - padX * 2);
    const y = height - padY - (c.latencyMs / maxLatency) * (height - padY * 2);
    return { x, y, check: c };
  });

  const linePath = points.map((p, i) => `${i === 0 ? 'M' : 'L'} ${p.x.toFixed(1)} ${p.y.toFixed(1)}`).join(' ');
  const areaPath =
    `${linePath} L ${points[points.length - 1].x.toFixed(1)} ${height - padY} ` +
    `L ${points[0].x.toFixed(1)} ${height - padY} Z`;

  const p95Y =
    p95 != null ? height - padY - (p95 / maxLatency) * (height - padY * 2) : null;

  return (
    <div className="rounded-lg border border-slate-800 bg-slate-900/60 p-4">
      <div className="mb-2 flex items-center justify-between text-xs text-slate-400">
        <span>Response Latency (ms) — last {ordered.length} probes</span>
        {p95 != null && (
          <span className="text-amber-400">p95 threshold: {Math.round(p95)} ms</span>
        )}
      </div>
      <svg viewBox={`0 0 ${width} ${height}`} className="h-44 w-full overflow-visible">
        <defs>
          <linearGradient id="latencyFill" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="#38bdf8" stopOpacity="0.35" />
            <stop offset="100%" stopColor="#38bdf8" stopOpacity="0.02" />
          </linearGradient>
        </defs>

        {/* Horizontal grid lines */}
        {[0, 0.5, 1].map((ratio) => {
          const y = height - padY - ratio * (height - padY * 2);
          const label = Math.round(ratio * maxLatency);
          return (
            <g key={ratio}>
              <line x1={padX} y1={y} x2={width - padX} y2={y} stroke="#1e293b" strokeWidth="1" />
              <text x={padX - 6} y={y + 3} textAnchor="end" className="fill-slate-500 text-[10px]">
                {label}
              </text>
            </g>
          );
        })}

        {/* p95 dashed line */}
        {p95Y != null && (
          <line
            x1={padX}
            y1={p95Y}
            x2={width - padX}
            y2={p95Y}
            stroke="#f59e0b"
            strokeDasharray="4 4"
            strokeWidth="1.2"
          />
        )}

        <path d={areaPath} fill="url(#latencyFill)" />
        <path d={linePath} fill="none" stroke="#38bdf8" strokeWidth="2" />

        {points.map((p) => (
          <circle
            key={p.check.id}
            cx={p.x}
            cy={p.y}
            r={p.check.isUp ? 2.8 : 4.2}
            className={p.check.isUp ? 'fill-sky-400' : 'fill-rose-500'}
          >
            <title>
              {`${new Date(p.check.checkedAt).toLocaleTimeString()} — ${p.check.isUp ? 'UP' : 'DOWN'} (${p.check.latencyMs}ms${p.check.statusCode ? `, HTTP ${p.check.statusCode}` : ''})`}
            </title>
          </circle>
        ))}
      </svg>
    </div>
  );
}
