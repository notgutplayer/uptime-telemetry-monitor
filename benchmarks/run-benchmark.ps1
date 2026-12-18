param(
    [string]$ContainerName = "pulsewatch-postgres",
    [string]$User = "pulsewatch",
    [string]$Database = "pulsewatch",
    [switch]$SkipSeed
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$resultsDir = Join-Path $scriptDir "results"
New-Item -ItemType Directory -Force -Path $resultsDir | Out-Null
$reportPath = Join-Path $resultsDir "latest-report.txt"

if (-not $SkipSeed) {
    Write-Host "Seeding 1,500,000 benchmark rows into $ContainerName..." -ForegroundColor Cyan
    Get-Content (Join-Path $scriptDir "01_seed_benchmark_data.sql") -Raw |
        docker exec -i $ContainerName psql -v ON_ERROR_STOP=1 -U $User -d $Database
}

Write-Host "Running EXPLAIN (ANALYZE, BUFFERS) benchmark suite..." -ForegroundColor Cyan
Get-Content (Join-Path $scriptDir "02_run_benchmarks.sql") -Raw |
    docker exec -i $ContainerName psql -v ON_ERROR_STOP=1 -U $User -d $Database |
    Tee-Object -FilePath $reportPath

Write-Host "`nBenchmark report saved to: $reportPath" -ForegroundColor Green
