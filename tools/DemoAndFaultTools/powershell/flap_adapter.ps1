<#
 flap_adapter.ps1 — D5: nối mạng, đợi UpMs, ngắt, đợi DownMs, lặp Cycles lần. Chạy bằng PowerShell Admin trên máy Client A.
 Ghi CSV timestamp (evidence). Nếu không có quyền: dùng hướng dẫn thủ công trong docs/DEMO_RUNBOOK.md.
 Dùng: .\flap_adapter.ps1 -Adapter "Ethernet" -UpMs 1000 -DownMs 2000 -Cycles 3 -Log ..\..\..\evidence\TC-D5-001\flap_log.csv
#>
param([Parameter(Mandatory)][string]$Adapter,[int]$UpMs=1000,[int]$DownMs=2000,[int]$Cycles=3,[string]$Log="flap_log.csv")
$ErrorActionPreference="Stop"
function Stamp($ev){ $t=(Get-Date).ToString("o"); "$t,$Adapter,$ev" | Tee-Object -FilePath $Log -Append }
if(-not (Test-Path $Log)){ "timestamp,adapter,event" | Out-File $Log -Encoding utf8 }
Enable-NetAdapter -Name $Adapter -Confirm:$false; Stamp "initial_UP"
for($i=1;$i -le $Cycles;$i++){
  Start-Sleep -Milliseconds $UpMs
  Disable-NetAdapter -Name $Adapter -Confirm:$false; Stamp "cycle_${i}_DOWN"
  Start-Sleep -Milliseconds $DownMs
  Enable-NetAdapter -Name $Adapter -Confirm:$false; Stamp "cycle_${i}_UP"
}
Stamp "final_UP_stable"
