# PostgreSQL Time-Series Performance Case Study (1.5M Rows)

This document details the indexing, partitioning, and pre-aggregation strategy used in **PulseWatch** and provides a reproducible benchmark comparing an unoptimized baseline schema against the production time-series design.

## 1. Dataset & Experimental Setup

- **Rows:** `1,500,000` telemetry checks generated chronologically across **12 months** and **10 monitors** (`benchmarks/01_seed_benchmark_data.sql`).
- **Distribution:** ~99.2% uptime, realistic bimodal latency (25–120 ms normal traffic, 250–700 ms slow spikes, 1,200–2,000 ms failure timeouts).
- **Isolation:** Both schemas are created inside a dedicated `bench` schema so benchmarks can be re-run without affecting production tables.
- **Planner hygiene:** `VACUUM ANALYZE` is executed on all benchmark tables prior to measurement to populate PostgreSQL's **Visibility Map** (required for `Heap Fetches: 0` Index-Only Scans) and up-to-date planner statistics.

## 2. Schema Comparison

| Strategy | Table Structure | Indexes / Rollups | Target Access Pattern |
| --- | --- | --- | --- |
| **Baseline** (`bench.check_results_flat`) | Single unpartitioned heap | `PRIMARY KEY (id)` only | Forces full `Seq Scan` over all 1.5M rows |
| **Optimized** (`bench.check_results_part`) | Declarative monthly `RANGE (checked_at)` partitions | 1. Covering B-Tree `(monitor_id, checked_at DESC) INCLUDE (latency_ms, is_up)`<br>2. Compact BRIN `(checked_at)` | 1. Partition pruning + **Index-Only Scan** for per-monitor SLA & percentiles<br>2. Tiny KB-sized **BRIN** for global chronological time-window scans |
| **Rollup** (`bench.monitor_hourly_stats`) | Materialized View (`date_trunc('hour', checked_at)`) | `UNIQUE INDEX (monitor_id, bucket_hour DESC)` | Sub-millisecond 7–30 day dashboard charts + non-blocking `REFRESH MATERIALIZED VIEW CONCURRENTLY` |

## 3. Architectural Trade-Offs Explained

1. **Why Covering B-Tree (`INCLUDE (latency_ms, is_up)`)?**
   - Computing SLA (`COUNT(*) FILTER (WHERE is_up)`) and percentiles (`percentile_cont`) only needs `monitor_id`, `checked_at`, `latency_ms`, and `is_up`.
   - Including the payload columns in the B-Tree leaf pages allows PostgreSQL to execute an **Index-Only Scan**, reading only index pages instead of performing thousands of random heap lookups.
2. **Why BRIN (`USING brin (checked_at)`) alongside B-Tree?**
   - Telemetry rows are append-only in chronological order, meaning `checked_at` has near-1.0 physical correlation with heap block order.
   - A BRIN index stores only min/max summaries per 128-page block range — occupying **kilobytes instead of tens of megabytes** — while still pruning ~98% of blocks for global time-window scans (e.g., all outages in the last 7 days across all monitors).
3. **Why Declarative Range Partitioning?**
   - **Partition Pruning** eliminates irrelevant historical months at planning/execution time.
   - **Retention (`DROP TABLE check_results_YYYY_MM`)** is an instant metadata operation rather than a `DELETE` that causes table bloat and heavy `VACUUM` I/O.
4. **Why `REFRESH MATERIALIZED VIEW CONCURRENTLY`?**
   - Standard `REFRESH MATERIALIZED VIEW` acquires an `ACCESS EXCLUSIVE` lock, blocking dashboard reads.
   - With `UNIQUE INDEX (monitor_id, bucket_hour DESC)`, `CONCURRENTLY` computes a diff and updates rows while readers continue querying uninterrupted.

## 4. How to Reproduce

Start PostgreSQL via Docker Compose and run the benchmark script:

```powershell
# Start PostgreSQL
docker compose up -d postgres

# Windows (PowerShell)
.\benchmarks\run-benchmark.ps1

# Linux / macOS
./benchmarks/run-benchmark.sh
```

The raw `EXPLAIN (ANALYZE, BUFFERS)` output is saved to `benchmarks/results/latest-report.txt`.

## 5. Measured Results (1.5M Rows, PostgreSQL 16 in Docker)

Recorded from `benchmarks/results/latest-report.txt` via `EXPLAIN (ANALYZE, BUFFERS)`:

| Benchmark Query | Baseline (Flat Table) | Optimized (Partition + Index) | Materialized View | Speedup / Buffer Reduction |
| --- | --- | --- | --- | --- |
| **1. 30-day p50/p95/p99 + SLA (1 monitor)** | `43.90 ms` (`Parallel Seq Scan`, **14,027** buffers) | `4.04 ms` (`Subplans Removed: 12`, `Index-Only Scan`, `Heap Fetches: 0`, **82** buffers) | `0.41 ms` (`Index Scan`, **15** buffers) | **10.9x** (Index-Only) / **107.9x** (MatView)<br>**171x–935x** fewer buffers |
| **2. 7-day global outages (all monitors)** | `46.17 ms` (`Parallel Seq Scan`, **14,131** buffers) | `13.79 ms` (`Subplans Removed: 13`, `Bitmap Index Scan` on **BRIN**, **303** buffers) | N/A | **3.3x** faster<br>**46.6x** fewer buffers |
| **3. 30-day `LAG()` state transitions** | `60.64 ms` (`Parallel Seq Scan + Sort`, **14,133** buffers) | `7.64 ms` (`Subplans Removed: 12`, `Merge Append` + `Index-Only Scan Backward`, `Heap Fetches: 0`, **84** buffers) | N/A | **7.9x** faster (eliminated input sort)<br>**168x** fewer buffers |

### Index Storage Footprint (`pg_size_pretty`)

| Object | Size | Engineering Takeaway |
| --- | --- | --- |
| Flat Table (Heap + PK) | **142 MB** | Baseline unpartitioned table |
| Partitioned Table (All Partitions Heap) | **110 MB** | Raw heap across 14 partitions |
| Covering B-Tree Index (All Partitions) | **71 MB** | Enables `Heap Fetches: 0` Index-Only Scans & sort-free window functions |
| BRIN Index on `checked_at` (All Partitions) | **360 kB** | **~200x smaller than B-Tree** while cutting 7-day global scan I/O by **46.6x** |
| Materialized View (`monitor_hourly_stats`) | **11 MB** | Delivers **0.41 ms** 30-day rollups (**108x** speedup) |
