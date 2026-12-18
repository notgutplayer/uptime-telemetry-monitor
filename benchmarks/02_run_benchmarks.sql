-- PulseWatch v0.2 SQL Performance Benchmark Suite
-- Compares Baseline (unpartitioned heap) vs Optimized (partitioning + Covering B-Tree + BRIN + Materialized View)
-- using EXPLAIN (ANALYZE, BUFFERS).

\pset pager off

\echo '=============================================================================='
\echo 'BENCHMARK 1: 30-Day SLA & Latency Percentiles (p50/p95/p99) for Single Monitor'
\echo '=============================================================================='

\echo '--- 1A. BASELINE: Flat unpartitioned table (Seq Scan) ---'
EXPLAIN (ANALYZE, BUFFERS)
SELECT
    COUNT(*) AS total_checks,
    COUNT(*) FILTER (WHERE is_up) AS up_checks,
    ROUND(percentile_cont(0.50) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2) AS p50,
    ROUND(percentile_cont(0.95) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2) AS p95,
    ROUND(percentile_cont(0.99) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2) AS p99
FROM bench.check_results_flat
WHERE monitor_id = '00000000-0000-0000-0000-000000000001'::UUID
  AND checked_at >= now() - INTERVAL '30 days';

\echo '--- 1B. OPTIMIZED: Partition Pruning + Covering B-Tree (Index-Only Scan) ---'
EXPLAIN (ANALYZE, BUFFERS)
SELECT
    COUNT(*) AS total_checks,
    COUNT(*) FILTER (WHERE is_up) AS up_checks,
    ROUND(percentile_cont(0.50) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2) AS p50,
    ROUND(percentile_cont(0.95) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2) AS p95,
    ROUND(percentile_cont(0.99) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2) AS p99
FROM bench.check_results_part
WHERE monitor_id = '00000000-0000-0000-0000-000000000001'::UUID
  AND checked_at >= now() - INTERVAL '30 days';

\echo '--- 1C. MATERIALIZED VIEW: Pre-aggregated hourly rollups (30 days) ---'
EXPLAIN (ANALYZE, BUFFERS)
SELECT
    SUM(total_checks) AS total_checks,
    SUM(up_checks) AS up_checks,
    ROUND(AVG(p50_latency_ms)::NUMERIC, 2) AS avg_hourly_p50,
    ROUND(AVG(p95_latency_ms)::NUMERIC, 2) AS avg_hourly_p95,
    ROUND(MAX(p99_latency_ms)::NUMERIC, 2) AS max_hourly_p99
FROM bench.monitor_hourly_stats
WHERE monitor_id = '00000000-0000-0000-0000-000000000001'::UUID
  AND bucket_hour >= date_trunc('hour', now() - INTERVAL '30 days');

\echo '=============================================================================='
\echo 'BENCHMARK 2: Global 7-Day Outage Scan Across All Monitors (BRIN vs Seq Scan)'
\echo '=============================================================================='

\echo '--- 2A. BASELINE: Flat table ---'
EXPLAIN (ANALYZE, BUFFERS)
SELECT monitor_id, COUNT(*) AS failed_checks, AVG(latency_ms) AS avg_fail_latency
FROM bench.check_results_flat
WHERE checked_at >= now() - INTERVAL '7 days'
  AND is_up = FALSE
GROUP BY monitor_id;

\echo '--- 2B. OPTIMIZED: Partition Pruning + BRIN index on checked_at ---'
EXPLAIN (ANALYZE, BUFFERS)
SELECT monitor_id, COUNT(*) AS failed_checks, AVG(latency_ms) AS avg_fail_latency
FROM bench.check_results_part
WHERE checked_at >= now() - INTERVAL '7 days'
  AND is_up = FALSE
GROUP BY monitor_id;

\echo '=============================================================================='
\echo 'BENCHMARK 3: Window Function LAG() State Transitions (30 Days, Single Monitor)'
\echo '=============================================================================='

\echo '--- 3A. BASELINE: Flat table ---'
EXPLAIN (ANALYZE, BUFFERS)
WITH ordered AS (
    SELECT
        checked_at,
        is_up,
        LAG(is_up) OVER (ORDER BY checked_at ASC) AS prev_is_up
    FROM bench.check_results_flat
    WHERE monitor_id = '00000000-0000-0000-0000-000000000001'::UUID
      AND checked_at >= now() - INTERVAL '30 days'
)
SELECT checked_at, prev_is_up, is_up
FROM ordered
WHERE prev_is_up IS NOT NULL AND prev_is_up <> is_up
ORDER BY checked_at DESC
LIMIT 50;

\echo '--- 3B. OPTIMIZED: Partition Pruning + Covering B-Tree (Index-Only Scan) ---'
EXPLAIN (ANALYZE, BUFFERS)
WITH ordered AS (
    SELECT
        checked_at,
        is_up,
        LAG(is_up) OVER (ORDER BY checked_at ASC) AS prev_is_up
    FROM bench.check_results_part
    WHERE monitor_id = '00000000-0000-0000-0000-000000000001'::UUID
      AND checked_at >= now() - INTERVAL '30 days'
)
SELECT checked_at, prev_is_up, is_up
FROM ordered
WHERE prev_is_up IS NOT NULL AND prev_is_up <> is_up
ORDER BY checked_at DESC
LIMIT 50;

\echo '=============================================================================='
\echo 'BENCHMARK 4: Storage & Index Footprint (B-Tree vs BRIN vs Materialized View)'
\echo '=============================================================================='

SELECT
    'Flat Table (Heap + PK)' AS object_name,
    pg_size_pretty(pg_total_relation_size('bench.check_results_flat')) AS total_size
UNION ALL
SELECT
    'Partitioned Table (All Partitions Heap)',
    pg_size_pretty(SUM(pg_relation_size(c.oid)))
FROM pg_inherits i
JOIN pg_class c ON c.oid = i.inhrelid
WHERE i.inhparent = 'bench.check_results_part'::regclass
UNION ALL
SELECT
    'Covering B-Tree Index (All Partitions)',
    pg_size_pretty(SUM(pg_relation_size(idx.indexrelid)))
FROM pg_inherits i
JOIN pg_index idx ON idx.indrelid = i.inhrelid
JOIN pg_class ic ON ic.oid = idx.indexrelid
JOIN pg_am am ON am.oid = ic.relam
WHERE i.inhparent = 'bench.check_results_part'::regclass
  AND am.amname = 'btree'
  AND NOT idx.indisprimary
UNION ALL
SELECT
    'BRIN Index on checked_at (All Partitions)',
    pg_size_pretty(SUM(pg_relation_size(idx.indexrelid)))
FROM pg_inherits i
JOIN pg_index idx ON idx.indrelid = i.inhrelid
JOIN pg_class ic ON ic.oid = idx.indexrelid
JOIN pg_am am ON am.oid = ic.relam
WHERE i.inhparent = 'bench.check_results_part'::regclass
  AND am.amname = 'brin'
UNION ALL
SELECT
    'Materialized View (monitor_hourly_stats)',
    pg_size_pretty(pg_total_relation_size('bench.monitor_hourly_stats'));
