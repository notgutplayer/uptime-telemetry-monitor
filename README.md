# PulseWatch — Self-Hosted Uptime & API Telemetry Monitor

Lightweight, single-command (`docker compose up`) uptime and latency monitoring system built with **.NET 8 (ASP.NET Core)**, **PostgreSQL (time-series partitioning + raw SQL via Dapper)**, and a concurrent background probe engine.

## Features (v0.2)
- **Layered .NET 8 Architecture:** `Domain` / `Application` / `Infrastructure` / `Api`.
- **PostgreSQL Time-Series Schema:** Declarative monthly `RANGE` partitioning on `check_results(checked_at)`, covering B-Tree index for Index-Only Scans, compact BRIN index, partial unique index for active incidents, and `monitor_hourly_stats` Materialized View (`REFRESH MATERIALIZED VIEW CONCURRENTLY`).
- **SQL Analytics Engine:** Exact SLA %, `percentile_cont` (p50/p95/p99), SQL window function `LAG()` for UP/DOWN state transitions, and pre-aggregated hourly rollups.
- **1.5M-Row Benchmark Suite:** Reproducible `EXPLAIN (ANALYZE, BUFFERS)` comparison in [`docs/benchmarks.md`](docs/benchmarks.md).
- **Concurrent Probe Worker:** Bounded `Channel<T>` worker pool with atomic `FOR UPDATE SKIP LOCKED` due-monitor claiming, HTTP status/latency probing, and cached X.509 SSL certificate expiration inspection.
- **Anti-Flapping Incident Detection:** Opens incidents only after `failureThreshold` consecutive failures and resolves them on recovery.
- **Integration Tests:** Real PostgreSQL testing via **Testcontainers**.

## Quickstart

```bash
docker compose up --build
```

- **Swagger UI:** `http://localhost:8080/swagger`
- **Health Check:** `http://localhost:8080/health`

## API Endpoints (v0.2)

| Method | Endpoint | Description |
| --- | --- | --- |
| `GET` | `/health` | Service & PostgreSQL health check |
| `GET` | `/api/monitors` | List all configured monitors |
| `POST` | `/api/monitors` | Create a new monitor |
| `GET` | `/api/monitors/{id}` | Get monitor details |
| `PUT` | `/api/monitors/{id}` | Update a monitor |
| `DELETE` | `/api/monitors/{id}` | Delete a monitor |
| `GET` | `/api/monitors/{id}/checks?limit=50` | Recent telemetry checks |
| `POST` | `/api/monitors/{id}/probe` | Trigger an immediate probe |
| `GET` | `/api/monitors/{id}/metrics?hours=24` | SLA %, avg & p50/p95/p99 latency, SSL status |
| `GET` | `/api/monitors/{id}/hourly?hours=168` | Pre-aggregated hourly stats (Materialized View) |
| `GET` | `/api/monitors/{id}/transitions?hours=168&limit=50` | UP/DOWN state transitions (`LAG()` window function) |
| `POST` | `/api/analytics/refresh` | Non-blocking `REFRESH MATERIALIZED VIEW CONCURRENTLY` |
| `GET` | `/api/incidents?monitorId=&limit=50` | Recent incident history |

## Running the 1.5M-Row SQL Benchmark

```powershell
docker compose up -d postgres
.\benchmarks\run-benchmark.ps1
```

See [`docs/benchmarks.md`](docs/benchmarks.md) for methodology, index trade-offs (Covering B-Tree vs BRIN vs Materialized View), and `EXPLAIN (ANALYZE, BUFFERS)` analysis.

## Roadmap
- [x] **v0.1:** Core backend, partitioned PostgreSQL schema, concurrent probe worker, SSL check, Testcontainers tests, Docker Compose.
- [x] **v0.2:** SQL analytics (`percentile_cont` p50/p95/p99, window functions, `monitor_hourly_stats` materialized view) + 1.5M-row benchmark suite with `EXPLAIN (ANALYZE, BUFFERS)`.
- [ ] **v1.0:** React + TypeScript + Tailwind dark-mode dashboard, Discord/Slack webhook alerts, GitHub Actions CI.
