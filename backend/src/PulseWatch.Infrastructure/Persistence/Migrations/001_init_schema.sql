-- PulseWatch MVP v0.1 Initial Schema
-- Designed for time-series telemetry with PostgreSQL declarative range partitioning.

CREATE TABLE IF NOT EXISTS monitors (
    id                UUID PRIMARY KEY,
    name              TEXT NOT NULL,
    url               TEXT NOT NULL,
    method            VARCHAR(10) NOT NULL DEFAULT 'GET',
    expected_status   INT NOT NULL DEFAULT 200,
    interval_seconds  INT NOT NULL DEFAULT 60,
    timeout_ms        INT NOT NULL DEFAULT 5000,
    failure_threshold INT NOT NULL DEFAULT 3,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    next_check_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_at        TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Partial index for fast due-monitor polling by the Probe Worker
CREATE INDEX IF NOT EXISTS idx_monitors_due
    ON monitors (next_check_at ASC)
    WHERE is_active = TRUE;

-- Main time-series telemetry table, range-partitioned by checked_at (monthly partitions)
CREATE TABLE IF NOT EXISTS check_results (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    monitor_id      UUID NOT NULL REFERENCES monitors(id) ON DELETE CASCADE,
    checked_at      TIMESTAMPTZ NOT NULL,
    is_up           BOOLEAN NOT NULL,
    status_code     SMALLINT,
    latency_ms      INT NOT NULL,
    ssl_expires_at  TIMESTAMPTZ,
    error_message   TEXT,
    PRIMARY KEY (id, checked_at)
) PARTITION BY RANGE (checked_at);

-- Covering B-Tree index enabling Index-Only Scans for per-monitor latency/uptime queries
CREATE INDEX IF NOT EXISTS idx_check_results_monitor_time
    ON check_results (monitor_id, checked_at DESC)
    INCLUDE (latency_ms, is_up);

-- Compact BRIN index for chronological range scans across all monitors
CREATE INDEX IF NOT EXISTS idx_check_results_checked_at_brin
    ON check_results USING brin (checked_at);

-- Idempotent helper to create monthly partitions on demand
CREATE OR REPLACE FUNCTION ensure_check_results_partition(target_date DATE)
RETURNS VOID
LANGUAGE plpgsql
AS $$
DECLARE
    month_start TIMESTAMPTZ := date_trunc('month', target_date::timestamp) AT TIME ZONE 'UTC';
    month_end   TIMESTAMPTZ := (date_trunc('month', target_date::timestamp) + INTERVAL '1 month') AT TIME ZONE 'UTC';
    part_name   TEXT := format('check_results_%s', to_char(target_date, 'YYYY_MM'));
BEGIN
    EXECUTE format(
        'CREATE TABLE IF NOT EXISTS %I PARTITION OF check_results FOR VALUES FROM (%L) TO (%L)',
        part_name,
        month_start,
        month_end
    );
END;
$$;

-- Provision partitions for previous, current, and next month + default safety partition
SELECT ensure_check_results_partition((CURRENT_DATE - INTERVAL '1 month')::DATE);
SELECT ensure_check_results_partition(CURRENT_DATE);
SELECT ensure_check_results_partition((CURRENT_DATE + INTERVAL '1 month')::DATE);

CREATE TABLE IF NOT EXISTS check_results_default
    PARTITION OF check_results DEFAULT;

-- Incident history table
CREATE TABLE IF NOT EXISTS incidents (
    id          UUID PRIMARY KEY,
    monitor_id  UUID NOT NULL REFERENCES monitors(id) ON DELETE CASCADE,
    started_at  TIMESTAMPTZ NOT NULL,
    resolved_at TIMESTAMPTZ,
    cause       TEXT NOT NULL
);

-- Guarantees at most one active incident per monitor and makes active lookups O(log n)
CREATE UNIQUE INDEX IF NOT EXISTS uq_incidents_active_monitor
    ON incidents (monitor_id)
    WHERE resolved_at IS NULL;

CREATE INDEX IF NOT EXISTS idx_incidents_monitor_started
    ON incidents (monitor_id, started_at DESC);

-- Alert channels (used for Discord/Slack webhooks in v1.0)
CREATE TABLE IF NOT EXISTS alert_channels (
    id          UUID PRIMARY KEY,
    type        VARCHAR(20) NOT NULL,
    webhook_url TEXT NOT NULL,
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
