#!/usr/bin/env bash
set -euo pipefail

CONTAINER_NAME="${CONTAINER_NAME:-pulsewatch-postgres}"
DB_USER="${DB_USER:-pulsewatch}"
DB_NAME="${DB_NAME:-pulsewatch}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
RESULTS_DIR="$SCRIPT_DIR/results"
mkdir -p "$RESULTS_DIR"
REPORT_PATH="$RESULTS_DIR/latest-report.txt"

if [[ "${SKIP_SEED:-0}" != "1" ]]; then
  echo "Seeding 1,500,000 benchmark rows into $CONTAINER_NAME..."
  docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "$SCRIPT_DIR/01_seed_benchmark_data.sql"
fi

echo "Running EXPLAIN (ANALYZE, BUFFERS) benchmark suite..."
docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "$SCRIPT_DIR/02_run_benchmarks.sql" | tee "$REPORT_PATH"

echo "Benchmark report saved to: $REPORT_PATH"
