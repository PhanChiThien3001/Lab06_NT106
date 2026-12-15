<#
 offline_timer.ps1 — D2: ngắt adapter và ghi thời điểm T0. Sau đó người test ghi thời điểm UI A hiện Offline (hoặc quay video có đồng hồ).
 Offline_latency = T_ui_offline - T0  (yêu cầu <= 5 s)
 Dùng: .\offline_timer.ps1 -Adapter "Ethernet" -Action down|up
#>
param([Parameter(Mandatory)][string]$Adapter,[ValidateSet("down","up")][string]$Action="down")
$t=(Get-Date).ToString("o")
if($Action -eq "down"){ Disable-NetAdapter -Name $Adapter -Confirm:$false } else { Enable-NetAdapter -Name $Adapter -Confirm:$false }
"$t adapter=$Adapter action=$Action host=$env:COMPUTERNAME"
