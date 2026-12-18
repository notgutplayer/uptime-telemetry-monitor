-- PulseWatch v0.2 Analytics Schema
-- Pre-aggregated hourly rollups for fast dashboard queries over 7–30 day windows.

CREATE MATERIALIZED VIEW IF NOT EXISTS monitor_hourly_stats AS
SELECT
    monitor_id,
    date_trunc('hour', checked_at) AS bucket_hour,
    COUNT(*)::INT AS total_checks,
    COUNT(*) FILTER (WHERE is_up)::INT AS up_checks,
    ROUND(AVG(latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS avg_latency_ms,
    ROUND(percentile_cont(0.50) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS p50_latency_ms,
    ROUND(percentile_cont(0.95) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS p95_latency_ms,
    ROUND(percentile_cont(0.99) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS p99_latency_ms
FROM check_results
GROUP BY monitor_id, date_trunc('hour', checked_at)
WITH DATA;

-- Unique index is required for non-blocking REFRESH MATERIALIZED VIEW CONCURRENTLY
CREATE UNIQUE INDEX IF NOT EXISTS uq_monitor_hourly_stats_pk
    ON monitor_hourly_stats (monitor_id, bucket_hour DESC);
