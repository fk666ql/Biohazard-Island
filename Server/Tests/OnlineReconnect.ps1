param([string]$ApiUrl = 'http://127.0.0.1:8080')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $root 'Builds\BiohazardIsland.exe'
if (-not (Test-Path -LiteralPath $exe)) { $exe = Join-Path $root 'BiohazardIsland.exe' }
$logs = Join-Path $root 'Logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$stamp = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$password = 'Online-Smoke-42'
$hostName = "oh$stamp"
$clientName = "oc$stamp"
foreach ($account in @(@($hostName,'Smoke Host'),@($clientName,'Smoke Client'))) {
    Invoke-RestMethod -Method Post -Uri "$ApiUrl/api/auth/register" -ContentType 'application/json' -Body (@{
        username=$account[0];password=$password;displayName=$account[1]
    } | ConvertTo-Json) | Out-Null
}
$processes = @()
try {
    for ($i=0;$i -lt 2;$i++) {
        $start=[Diagnostics.ProcessStartInfo]::new()
        $start.FileName=$exe;$start.WorkingDirectory=Split-Path -Parent $exe;$start.UseShellExecute=$false
        $role=$i -eq 0 ? '--smoke-online-host' : '--smoke-online-client'
        $label=$i -eq 0 ? 'Host' : 'Client'
        $start.Arguments="$role --api-url=$ApiUrl -logFile `"$(Join-Path $logs "OnlineSmoke$label.log")`""
        $start.Environment['BIOHAZARD_SMOKE_LOBBY']="Smoke $stamp"
        $start.Environment[$i -eq 0 ? 'BIOHAZARD_SMOKE_HOST_USER' : 'BIOHAZARD_SMOKE_CLIENT_USER']=$i -eq 0 ? $hostName : $clientName
        $start.Environment[$i -eq 0 ? 'BIOHAZARD_SMOKE_HOST_PASSWORD' : 'BIOHAZARD_SMOKE_CLIENT_PASSWORD']=$password
        $processes += [Diagnostics.Process]::Start($start)
        if($i -eq 0){Start-Sleep -Seconds 2}
    }
    if(-not $processes[1].WaitForExit(70000)){throw 'Online client smoke timed out.'}
    if(-not $processes[0].WaitForExit(20000)){throw 'Online host smoke timed out.'}
    $client=[IO.File]::ReadAllText((Join-Path $logs 'OnlineSmokeClient.log'))
    $server=[IO.File]::ReadAllText((Join-Path $logs 'OnlineSmokeHost.log'))
    if($client -notmatch 'SMOKE_ONLINE_CLIENT_NETWORK[^\r\n]*players=2'){throw 'Client did not join the online host.'}
    if($client -notmatch 'SMOKE_ONLINE_CLIENT_RECONNECT[^\r\n]*restored=True[^\r\n]*weapon=1'){throw 'Reconnected player or weapon was not restored.'}
    if($server -notmatch 'BIOHAZARD_RECONNECT: restored'){throw 'Server did not restore a retained seat.'}
    if($server -notmatch 'SMOKE_ONLINE_HOST_NETWORK[^\r\n]*players=2[^\r\n]*account=Smoke Host'){throw 'Host player identity was not spawned correctly.'}
    if($client -match 'Exception:' -or $server -match 'Exception:'){throw 'Netcode or runtime exception found in online smoke logs.'}
    $line=($client -split "\r?\n" | Where-Object {$_ -like '*SMOKE_ONLINE_CLIENT_RECONNECT*'} | Select-Object -Last 1)
    Write-Output "ONLINE_RECONNECT_SMOKE: PASS $line"
} finally {
    foreach($process in $processes){if(-not $process.HasExited){$process.Kill($true)}}
}
