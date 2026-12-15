<# scan_forbidden.ps1 — TC-NET-003 / TC-SEC-002: quét công nghệ bị cấm và secret. Dùng: .\scan_forbidden.ps1 -Root C:\repo #>
param([Parameter(Mandatory)][string]$Root)
$forbidden='SignalR|Grpc|gRPC|System\.Net\.WebSockets|ClientWebSocket|WebSocketSharp|StreamJsonRpc|Protobuf.*Tools|ServiceModel'
$files=Get-ChildItem $Root -Recurse -Include *.csproj,*.cs,*.props -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '\\(bin|obj|tests)\\' }
$hits=$files | Select-String -Pattern $forbidden
Write-Host "== Forbidden network tech (TC-NET-003) =="; if($hits){$hits|ForEach-Object{"$($_.Path):$($_.LineNumber): $($_.Line.Trim())"}; "RESULT: FAIL ($($hits.Count) hits)"} else {"RESULT: no hits"}
$client=$files | Where-Object { $_.FullName -match 'Client' }
$pg=$client | Select-String -Pattern 'Npgsql|Host=.*Password=|Username=.*Password='
Write-Host "== Client must not touch PostgreSQL (TC-SEC-002) =="; if($pg){$pg|ForEach-Object{"$($_.Path):$($_.LineNumber)"}; "RESULT: FAIL"} else {"RESULT: no hits"}
$sec=Get-ChildItem $Root -Recurse -Include *.cs,*.json,*.config,*.md,*.ps1,*.sql -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '\\(bin|obj|\.git)\\' } | Select-String -Pattern '(?i)password\s*=\s*[^;\s"]{3,}'
Write-Host "== Possible committed secrets (TC-SEC-001) =="; if($sec){$sec|ForEach-Object{"$($_.Path):$($_.LineNumber)"}; "RESULT: REVIEW"} else {"RESULT: no hits"}
