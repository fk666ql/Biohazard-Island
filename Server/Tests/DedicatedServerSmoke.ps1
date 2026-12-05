param([string]$ApiUrl = 'http://127.0.0.1:8080')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $root 'Builds\BiohazardIsland.exe'
if (-not (Test-Path -LiteralPath $exe)) { $exe = Join-Path $root 'BiohazardIsland.exe' }
$logs = Join-Path $root 'Logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$stamp = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$password = 'Dedicated-Smoke-42'
$serverName = "ds$stamp"
$clientName = "dc$stamp"
$lobbyName = "Dedicated $stamp"
foreach($account in @(@($serverName,'Dedicated Server'),@($clientName,'Dedicated Client'))){
    Invoke-RestMethod -Method Post -Uri "$ApiUrl/api/auth/register" -ContentType 'application/json' -Body (@{username=$account[0];password=$password;displayName=$account[1]}|ConvertTo-Json)|Out-Null
}
function Read-SharedText([string]$path){
    $stream=[IO.FileStream]::new($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite)
    try{$reader=[IO.StreamReader]::new($stream);return $reader.ReadToEnd()}finally{$stream.Dispose()}
}
$processes=@()
try{
    $server=[Diagnostics.ProcessStartInfo]::new();$server.FileName=$exe;$server.WorkingDirectory=Split-Path -Parent $exe;$server.UseShellExecute=$false
    $server.Arguments="-batchmode -nographics --dedicated --api-url=$ApiUrl --public-address=127.0.0.1 --port=7777 -logFile `"$(Join-Path $logs 'DedicatedSmoke.log')`""
    $server.Environment['BIOHAZARD_SERVER_USER']=$serverName;$server.Environment['BIOHAZARD_SERVER_PASSWORD']=$password
    $server.Environment['BIOHAZARD_LOBBY_NAME']=$lobbyName;$server.Environment['BIOHAZARD_PUBLIC_ADDRESS']='127.0.0.1'
    $processes += [Diagnostics.Process]::Start($server)
    Start-Sleep -Seconds 8
    $client=[Diagnostics.ProcessStartInfo]::new();$client.FileName=$exe;$client.WorkingDirectory=Split-Path -Parent $exe;$client.UseShellExecute=$false
    $client.Arguments="--smoke-online-client --api-url=$ApiUrl -logFile `"$(Join-Path $logs 'DedicatedClientSmoke.log')`""
    $client.Environment['BIOHAZARD_SMOKE_LOBBY']=$lobbyName;$client.Environment['BIOHAZARD_SMOKE_CLIENT_USER']=$clientName;$client.Environment['BIOHAZARD_SMOKE_CLIENT_PASSWORD']=$password
    $processes += [Diagnostics.Process]::Start($client)
    if(-not $processes[1].WaitForExit(75000)){throw 'Dedicated client smoke timed out.'}
    $serverText=Read-SharedText (Join-Path $logs 'DedicatedSmoke.log')
    $clientText=Read-SharedText (Join-Path $logs 'DedicatedClientSmoke.log')
    if($serverText -notmatch 'BIOHAZARD_DEDICATED: DEDICATED ONLINE'){throw 'Dedicated server did not start.'}
    if($clientText -notmatch 'SMOKE_ONLINE_CLIENT_NETWORK[^\r\n]*players=1'){throw 'Client did not join dedicated server.'}
    if($clientText -notmatch 'SMOKE_ONLINE_CLIENT_RECONNECT[^\r\n]*restored=True'){throw 'Dedicated reconnect failed.'}
    if($serverText -notmatch 'BIOHAZARD_RECONNECT: restored'){throw 'Dedicated server did not restore snapshot.'}
    if($serverText -match 'Exception:' -or $clientText -match 'Exception:'){throw 'Dedicated smoke contains runtime exceptions.'}
    Write-Output 'DEDICATED_SERVER_SMOKE: PASS headless=PASS join=PASS reconnect=PASS exceptions=0'
}finally{foreach($process in $processes){if(-not $process.HasExited){$process.Kill($true)}}}
