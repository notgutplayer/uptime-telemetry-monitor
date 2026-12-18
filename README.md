# PulseWatch — Self-Hosted Uptime & API Telemetry Monitor

[![CI](https://github.com/notgutplayer/uptime-telemetry-monitor/actions/workflows/ci.yml/badge.svg)](https://github.com/notgutplayer/uptime-telemetry-monitor/actions/workflows/ci.yml)

**PulseWatch** is a lightweight, single-command (`docker compose up`) uptime and latency telemetry platform built with **.NET 8 (ASP.NET Core)**, **PostgreSQL 16 (time-series partitioning + raw SQL via Dapper)**, and a **React + TypeScript + Tailwind CSS** dark-mode dashboard.

Designed as an engineering portfolio project focusing on **Databases & Systems Engineering (BDIS)**, it includes a reproducible **1.5M-row SQL performance benchmark** comparing unpartitioned heaps against declarative range partitioning, covering B-Tree Index-Only Scans, compact BRIN indexes, and concurrently refreshed Materialized Views.

![PulseWatch Dark-Mode Dashboard](docs/dashboard.png)

---

## Architecture

```mermaid
flowchart LR
    UI["React + TS Dashboard\n(Nginx :3000)"] -->|/api/*| API["ASP.NET Core 8 API\n(:8080)"]
    API --> DB[("PostgreSQL 16\nPartitioned check_results\n+ Materialized Views")]
    Worker["Concurrent Probe Worker\n(Channel<T> + HttpClient)"] -->|FOR UPDATE SKIP LOCKED| DB
    Worker -->|HTTP + X.509 SSL| Targets["Monitored Endpoints"]
    Worker -->|Incident Open/Resolved| Alerts["Discord / Slack Webhooks"]
```

### Key Engineering Highlights
- **Clean Layered Backend (.NET 8):** `Domain` / `Application` / `Infrastructure` / `Api`.
- **PostgreSQL Time-Series Design:**
  - Declarative monthly `RANGE (checked_at)` partitioning on `check_results` with automatic partition provisioning (`ensure_check_results_partition`).
  - **Covering B-Tree** `(monitor_id, checked_at DESC) INCLUDE (latency_ms, is_up)` enabling **Index-Only Scans**.
  - Compact **BRIN** index `(checked_at)` for global chronological scans at a fraction of B-Tree storage cost.
  - **Partial Unique Index** `uq_incidents_active_monitor` guaranteeing at most one open incident per monitor at the database level.
  - **`monitor_hourly_stats` Materialized View** refreshed without read locks via `REFRESH MATERIALIZED VIEW CONCURRENTLY`.
- **Concurrent Probe Engine:** Bounded `Channel<T>` worker pool using `FOR UPDATE SKIP LOCKED` for race-free multi-worker scheduling, HTTP status/latency measurement, cached X.509 SSL expiry inspection, and anti-flapping incident detection (`failureThreshold`).
- **Real Database Integration Tests:** Automated tests using **Testcontainers.PostgreSql** running in GitHub Actions CI.

---

## Quickstart

```bash
docker compose up --build
```

- **Web Dashboard:** `http://localhost:3000`
- **Swagger / OpenAPI:** `http://localhost:8080/swagger`
- **Health Check:** `http://localhost:8080/health`

---

## API Reference

| Method | Endpoint | Description |
| --- | --- | --- |
| `GET` | `/health` | Service & PostgreSQL connectivity health check |
| `GET` | `/api/monitors` | List all configured monitors |
| `POST` | `/api/monitors` | Create a new endpoint monitor |
| `PUT` | `/api/monitors/{id}` | Update monitor settings |
| `DELETE` | `/api/monitors/{id}` | Delete a monitor (cascades telemetry & incidents) |
| `GET` | `/api/monitors/{id}/checks?limit=50` | Recent raw telemetry probes |
| `POST` | `/api/monitors/{id}/probe` | Trigger an immediate probe |
| `GET` | `/api/monitors/{id}/metrics?hours=24` | Exact SLA %, avg & `percentile_cont` p50/p95/p99, SSL days left |
| `GET` | `/api/monitors/{id}/hourly?hours=168` | Pre-aggregated hourly stats from `monitor_hourly_stats` |
| `GET` | `/api/monitors/{id}/transitions?hours=168` | UP/DOWN state transitions via SQL `LAG()` window function |
| `POST` | `/api/analytics/refresh` | Trigger non-blocking `REFRESH MATERIALIZED VIEW CONCURRENTLY` |
| `GET` | `/api/incidents?monitorId=&limit=50` | Recent incident history |
| `GET / POST / DELETE` | `/api/alerts` | Manage Discord / Slack webhook alert channels |
| `POST` | `/api/alerts/test` | Send a test notification to all active webhook channels |

---

## 1.5M-Row SQL Performance Benchmark

Measured on PostgreSQL 16 (1,500,000 telemetry rows across 12 months & 10 monitors) with `EXPLAIN (ANALYZE, BUFFERS)`:

| Query | Baseline (Flat Heap) | Partitioned + Indexes | Materialized View | Improvement |
| --- | --- | --- | --- | --- |
| **30-day p50/p95/p99 + SLA** | `43.90 ms` (14,027 buffers) | `4.04 ms` (`Index-Only Scan`, 82 buffers) | `0.41 ms` (15 buffers) | **10.9x–107.9x** faster, **171x–935x** less I/O |
| **7-day global outages** | `46.17 ms` (14,131 buffers) | `13.79 ms` (**360 kB BRIN**, 303 buffers) | — | **3.3x** faster, **46.6x** less I/O |
| **30-day `LAG()` transitions** | `60.64 ms` (14,133 buffers) | `7.64 ms` (`Index-Only Scan`, 84 buffers) | — | **7.9x** faster, **168x** less I/O |

Reproduce in one command:

```powershell
docker compose up -d postgres
.\benchmarks\run-benchmark.ps1
```

See [`docs/benchmarks.md`](docs/benchmarks.md) for the full methodology, storage footprint (`71 MB` Covering B-Tree vs `360 kB` BRIN), and `EXPLAIN (ANALYZE, BUFFERS)` breakdown.

---

## Running Tests Locally

```powershell
# Unit tests only (no Docker required)
dotnet test backend/PulseWatch.sln --filter Category!=Integration

# Full suite including Testcontainers PostgreSQL integration tests (requires Docker)
dotnet test backend/PulseWatch.sln
```
