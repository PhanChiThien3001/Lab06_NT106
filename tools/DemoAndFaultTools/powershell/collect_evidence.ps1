<# collect_evidence.ps1 — tạo thư mục evidence/<TC-ID>/ và ghi metadata máy/commit. Dùng: .\collect_evidence.ps1 -Tc TC-D3-001 -Repo C:\repo #>
param([Parameter(Mandatory)][string]$Tc,[string]$Repo=".",[string]$EvidenceRoot="..\..\..\evidence")
$d=Join-Path $EvidenceRoot $Tc; New-Item -ItemType Directory -Force $d | Out-Null
@("host=$env:COMPUTERNAME","time=$((Get-Date).ToString('o'))","commit=$(git -C $Repo rev-parse HEAD 2>$null)","os=$([Environment]::OSVersion.VersionString)") | Out-File (Join-Path $d "meta_$env:COMPUTERNAME.txt") -Encoding utf8
ipconfig | Out-File (Join-Path $d "ipconfig_$env:COMPUTERNAME.txt") -Encoding utf8
w32tm /stripchart /computer:time.windows.com /samples:1 /dataonly 2>$null | Out-File (Join-Path $d "clock_$env:COMPUTERNAME.txt") -Encoding utf8
"Evidence dir: $d"
