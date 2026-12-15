$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    dotnet --version | Out-Host
    dotnet restore .\InventoryOffline.sln
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed: $LASTEXITCODE" }
    dotnet build .\InventoryOffline.sln --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed: $LASTEXITCODE" }
    Write-Host 'BUILD PASS' -ForegroundColor Green
} finally { Pop-Location }
