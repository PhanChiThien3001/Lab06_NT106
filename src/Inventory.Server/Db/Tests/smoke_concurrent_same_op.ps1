param([string]$DatabaseName = 'inv_smoke')
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$emulate = Join-Path $here 'emulate_apply_sale.sql'
$clientId = 'cccccccc-0000-4000-8000-00000000000c'
$operationId = [guid]::NewGuid().ToString()
$beforeText = & psql -qAt -v ON_ERROR_STOP=1 -d $DatabaseName -c "SELECT stock_qty FROM product WHERE sku='SKU-100'"
if ($LASTEXITCODE -ne 0) { throw 'Cannot query initial stock.' }
$before = [int]$beforeText
& psql -qAt -v ON_ERROR_STOP=1 -d $DatabaseName -c 'CREATE EXTENSION IF NOT EXISTS pgcrypto'
if ($LASTEXITCODE -ne 0) { throw 'Cannot enable pgcrypto for the test database.' }
& psql -qAt -v ON_ERROR_STOP=1 -d $DatabaseName -c "INSERT INTO client_device (client_id, branch_id) SELECT '$clientId', branch_id FROM branch WHERE branch_code='BR-A' ON CONFLICT (client_id) DO NOTHING"
if ($LASTEXITCODE -ne 0) { throw 'Cannot create test client device.' }

$jobs = @()
for ($i = 1; $i -le 5; $i++) {
    $jobs += Start-Job -ArgumentList $DatabaseName, $emulate, $operationId, $clientId, $i -ScriptBlock {
        param($Db, $EmulateFile, $OpId, $Client, $Index)
        $sql = "BEGIN; SELECT '${Index}:' || pg_temp.apply_sale('$OpId','SKU-100',5,(SELECT branch_id FROM branch WHERE branch_code='BR-A'),'$Client','CONC'); SELECT pg_sleep(1); COMMIT;"
        & psql -qAt -v ON_ERROR_STOP=1 -d $Db -f $EmulateFile -c $sql 2>&1
        if ($LASTEXITCODE -ne 0) { throw "psql worker $Index failed" }
    }
}
$results = @()
try {
    foreach ($job in $jobs) { $results += Receive-Job -Job $job -Wait -ErrorAction Stop }
    $failedJobs = @($jobs | Where-Object { $_.State -eq 'Failed' })
    if ($failedJobs.Count -gt 0) { throw 'One or more psql worker jobs failed.' }
} finally {
    $jobs | Remove-Job -Force -ErrorAction SilentlyContinue
}
$lines = @($results | ForEach-Object { "$($_)" } | Where-Object { $_ -match '^[1-5]:(APPLIED|DUPLICATE)$' })
$applied = @($lines | Where-Object { $_ -match ':APPLIED$' }).Count
$duplicates = @($lines | Where-Object { $_ -match ':DUPLICATE$' }).Count
$afterText = & psql -qAt -v ON_ERROR_STOP=1 -d $DatabaseName -c "SELECT stock_qty FROM product WHERE sku='SKU-100'"
$docsText = & psql -qAt -v ON_ERROR_STOP=1 -d $DatabaseName -c "SELECT count(*) FROM document WHERE operation_id='$operationId'"
if ($LASTEXITCODE -ne 0) { throw 'Cannot query final state.' }
$after = [int]$afterText
$documents = [int]$docsText
Write-Host "stock_before=$before stock_after=$after documents=$documents applied=$applied duplicates=$duplicates"
if (($before - $after) -ne 5 -or $documents -ne 1 -or $applied -ne 1 -or $duplicates -ne 4) {
    throw 'CONCURRENT SAME PAYLOAD FAIL'
}
Write-Host 'CONCURRENT SAME PAYLOAD PASS' -ForegroundColor Green
