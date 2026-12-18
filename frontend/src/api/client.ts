export interface MonitorTarget {
  id: string;
  name: string;
  url: string;
  method: string;
  expectedStatus: number;
  intervalSeconds: number;
  timeoutMs: number;
  failureThreshold: number;
  isActive: boolean;
  nextCheckAt: string;
  createdAt: string;
}

export interface CreateMonitorPayload {
  name: string;
  url: string;
  method: string;
  expectedStatus: number;
  intervalSeconds: number;
  timeoutMs: number;
  failureThreshold: number;
}

export interface CheckResult {
  id: number;
  monitorId: string;
  checkedAt: string;
  isUp: boolean;
  statusCode: number | null;
  latencyMs: number;
  sslExpiresAt: string | null;
  errorMessage: string | null;
}

export interface MonitorMetricsSummary {
  monitorId: string;
  from: string;
  to: string;
  totalChecks: number;
  upChecks: number;
  uptimePercent: number;
  avgLatencyMs: number | null;
  p50LatencyMs: number | null;
  p95LatencyMs: number | null;
  p99LatencyMs: number | null;
  maxLatencyMs: number | null;
  currentStatus: 'Up' | 'Down' | 'Unknown';
  latestSslExpiresAt: string | null;
  sslDaysRemaining: number | null;
}

export interface Incident {
  id: string;
  monitorId: string;
  startedAt: string;
  resolvedAt: string | null;
  cause: string;
  isActive: boolean;
}

export interface AlertChannel {
  id: string;
  type: 'discord' | 'slack';
  webhookUrl: string;
  isActive: boolean;
  createdAt: string;
}

async function request<T>(url: string, init?: RequestInit): Promise<T> {
  const res = await fetch(url, {
    headers: { 'Content-Type': 'application/json', ...init?.headers },
    ...init
  });
  if (!res.ok) {
    const text = await res.text();
    throw new Error(text || `HTTP ${res.status}`);
  }
  if (res.status === 204) return undefined as T;
  return res.json() as Promise<T>;
}

export const api = {
  getMonitors: () => request<MonitorTarget[]>('/api/monitors'),
  createMonitor: (payload: CreateMonitorPayload) =>
    request<MonitorTarget>('/api/monitors', { method: 'POST', body: JSON.stringify(payload) }),
  deleteMonitor: (id: string) => request<void>(`/api/monitors/${id}`, { method: 'DELETE' }),
  probeMonitor: (id: string) => request<CheckResult>(`/api/monitors/${id}/probe`, { method: 'POST' }),
  getChecks: (id: string, limit = 60) => request<CheckResult[]>(`/api/monitors/${id}/checks?limit=${limit}`),
  getMetrics: (id: string, hours = 24) => request<MonitorMetricsSummary>(`/api/monitors/${id}/metrics?hours=${hours}`),
  getIncidents: (monitorId?: string, limit = 50) =>
    request<Incident[]>(`/api/incidents?${monitorId ? `monitorId=${monitorId}&` : ''}limit=${limit}`),
  refreshAnalytics: () => request<{ refreshedAt: string }>('/api/analytics/refresh', { method: 'POST' }),
  getAlertChannels: () => request<AlertChannel[]>('/api/alerts'),
  createAlertChannel: (type: 'discord' | 'slack', webhookUrl: string) =>
    request<AlertChannel>('/api/alerts', { method: 'POST', body: JSON.stringify({ type, webhookUrl }) }),
  deleteAlertChannel: (id: string) => request<void>(`/api/alerts/${id}`, { method: 'DELETE' }),
  sendTestAlert: () => request<{ sentAt: string }>('/api/alerts/test', { method: 'POST' })
};
