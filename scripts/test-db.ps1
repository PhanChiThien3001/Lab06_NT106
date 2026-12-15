param(
    [string]$DatabaseName = 'inv_smoke'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    foreach ($tool in @('createdb', 'dropdb', 'psql')) {
        if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool not found. Install PostgreSQL 16 and add its bin folder to PATH." }
    }
    & dropdb --if-exists $DatabaseName
    if ($LASTEXITCODE -ne 0) { throw 'dropdb failed' }
    & createdb $DatabaseName
    if ($LASTEXITCODE -ne 0) { throw 'createdb failed' }
    $migrations = @(
        'src/Inventory.Server/Db/Migrations/001_initial_schema.sql',
        'src/Inventory.Server/Db/Migrations/002_v0_2_contract_and_ledger_fixes.sql',
        'src/Inventory.Server/Db/Migrations/003_ledger_exact_payload_constraints.sql'
    )
    foreach ($file in $migrations) {
        & psql -v ON_ERROR_STOP=1 -d $DatabaseName -f $file
        if ($LASTEXITCODE -ne 0) { throw "Migration failed: $file" }
    }
    & psql -v ON_ERROR_STOP=1 -d $DatabaseName -f 'src/Inventory.Server/Db/Seed/dev_seed.sql'
    if ($LASTEXITCODE -ne 0) { throw 'Seed failed' }
    Push-Location 'src/Inventory.Server/Db/Tests'
    try {
        & psql -v ON_ERROR_STOP=1 -d $DatabaseName -f 'smoke_d3_d5.sql'
        if ($LASTEXITCODE -ne 0) { throw 'SQL logic smoke failed' }
        Write-Host 'SQL LOGIC SMOKE PASS' -ForegroundColor Green
        & .\smoke_concurrent_same_op.ps1 -DatabaseName $DatabaseName
        if ($LASTEXITCODE -ne 0) { throw 'Concurrent idempotency smoke failed' }
        Write-Host 'ALL DATABASE SMOKE TESTS PASS' -ForegroundColor Green
    } finally { Pop-Location }
} finally { Pop-Location }
