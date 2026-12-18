-- PulseWatch v0.2 Benchmark Dataset Generator (1,500,000 rows across 12 months & 10 monitors)
-- Isolated inside the `bench` schema so production telemetry is never modified.

\timing on
\echo '=== [1/5] Preparing isolated bench schema ==='

DROP SCHEMA IF EXISTS bench CASCADE;
CREATE SCHEMA bench;

-- 10 synthetic monitor UUIDs (deterministic for reproducible benchmark queries)
CREATE TABLE bench.monitors (
    id   UUID PRIMARY KEY,
    name TEXT NOT NULL
);

INSERT INTO bench.monitors (id, name)
SELECT
    ('00000000-0000-0000-0000-0000000000' || lpad(i::TEXT, 2, '0'))::UUID,
    'Benchmark Endpoint #' || i
FROM generate_series(1, 10) AS i;

\echo '=== [2/5] Creating Baseline (flat) and Optimized (partitioned) tables ==='

-- BASELINE: Unpartitioned flat table with only a surrogate primary key (no time-series indexing)
CREATE TABLE bench.check_results_flat (
    id              BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    monitor_id      UUID NOT NULL,
    checked_at      TIMESTAMPTZ NOT NULL,
    is_up           BOOLEAN NOT NULL,
    status_code     SMALLINT,
    latency_ms      INT NOT NULL,
    ssl_expires_at  TIMESTAMPTZ,
    error_message   TEXT
);

-- OPTIMIZED: Declarative monthly RANGE partitioning + Covering B-Tree + BRIN
CREATE TABLE bench.check_results_part (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    monitor_id      UUID NOT NULL,
    checked_at      TIMESTAMPTZ NOT NULL,
    is_up           BOOLEAN NOT NULL,
    status_code     SMALLINT,
    latency_ms      INT NOT NULL,
    ssl_expires_at  TIMESTAMPTZ,
    error_message   TEXT,
    PRIMARY KEY (id, checked_at)
) PARTITION BY RANGE (checked_at);

-- Provision 13 monthly partitions covering the last 12 months + current month
DO $$
DECLARE
    m INT;
    month_start TIMESTAMPTZ;
    month_end   TIMESTAMPTZ;
    part_name   TEXT;
BEGIN
    FOR m IN 0..13 LOOP
        month_start := date_trunc('month', now() AT TIME ZONE 'UTC' - make_interval(months => m)) AT TIME ZONE 'UTC';
        month_end   := month_start + INTERVAL '1 month';
        part_name   := format('check_results_part_%s', to_char(month_start AT TIME ZONE 'UTC', 'YYYY_MM'));
        EXECUTE format(
            'CREATE TABLE IF NOT EXISTS bench.%I PARTITION OF bench.check_results_part FOR VALUES FROM (%L) TO (%L)',
            part_name, month_start, month_end
        );
    END LOOP;
END $$;

CREATE TABLE bench.check_results_part_default
    PARTITION OF bench.check_results_part DEFAULT;

\echo '=== [3/5] Generating 1,500,000 chronological telemetry rows into baseline table ==='

-- Generates 1,500,000 rows evenly spread across the past 365 days in chronological order.
-- ~99.2% uptime, realistic bimodal latency (20-140ms normal, 400-1800ms tail spikes).
INSERT INTO bench.check_results_flat (
    monitor_id, checked_at, is_up, status_code, latency_ms, ssl_expires_at, error_message
)
SELECT
    ('00000000-0000-0000-0000-0000000000' || lpad(((g % 10) + 1)::TEXT, 2, '0'))::UUID AS monitor_id,
    (now() - INTERVAL '365 days') + ((g::DOUBLE PRECISION / 1500000.0) * INTERVAL '365 days') AS checked_at,
    (g % 125 <> 0) AS is_up,
    CASE WHEN g % 125 <> 0 THEN 200::SMALLINT ELSE 503::SMALLINT END AS status_code,
    CASE
        WHEN g % 125 = 0 THEN 1200 + ((g * 37) % 800)
        WHEN g % 25  = 0 THEN 250  + ((g * 19) % 450)
        ELSE 25 + ((g * 13) % 95)
    END AS latency_ms,
    now() + INTERVAL '60 days' AS ssl_expires_at,
    CASE WHEN g % 125 = 0 THEN 'Expected HTTP 200, got 503' ELSE NULL END AS error_message
FROM generate_series(1, 1500000) AS g;

\echo '=== [4/5] Loading identical 1,500,000 rows into partitioned table & creating indexes ==='

INSERT INTO bench.check_results_part (
    monitor_id, checked_at, is_up, status_code, latency_ms, ssl_expires_at, error_message
)
SELECT
    monitor_id, checked_at, is_up, status_code, latency_ms, ssl_expires_at, error_message
FROM bench.check_results_flat
ORDER BY checked_at ASC;

-- Covering B-Tree for per-monitor Index-Only Scans
CREATE INDEX idx_bench_part_monitor_time
    ON bench.check_results_part (monitor_id, checked_at DESC)
    INCLUDE (latency_ms, is_up);

-- Compact BRIN index for chronological global time scans
CREATE INDEX idx_bench_part_checked_at_brin
    ON bench.check_results_part USING brin (checked_at);

-- Pre-aggregated hourly Materialized View
CREATE MATERIALIZED VIEW bench.monitor_hourly_stats AS
SELECT
    monitor_id,
    date_trunc('hour', checked_at) AS bucket_hour,
    COUNT(*)::INT AS total_checks,
    COUNT(*) FILTER (WHERE is_up)::INT AS up_checks,
    ROUND(AVG(latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS avg_latency_ms,
    ROUND(percentile_cont(0.50) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS p50_latency_ms,
    ROUND(percentile_cont(0.95) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS p95_latency_ms,
    ROUND(percentile_cont(0.99) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS p99_latency_ms
FROM bench.check_results_part
GROUP BY monitor_id, date_trunc('hour', checked_at);

CREATE UNIQUE INDEX uq_bench_hourly_stats_pk
    ON bench.monitor_hourly_stats (monitor_id, bucket_hour DESC);

\echo '=== [5/5] Running VACUUM ANALYZE (builds Visibility Map for Index-Only Scans) ==='

VACUUM ANALYZE bench.check_results_flat;
VACUUM ANALYZE bench.check_results_part;
VACUUM ANALYZE bench.monitor_hourly_stats;

SELECT
    (SELECT COUNT(*) FROM bench.check_results_flat) AS flat_rows,
    (SELECT COUNT(*) FROM bench.check_results_part) AS partitioned_rows,
    (SELECT COUNT(*) FROM bench.monitor_hourly_stats) AS hourly_rollup_rows;
