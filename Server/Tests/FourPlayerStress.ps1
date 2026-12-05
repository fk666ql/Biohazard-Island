param(
    [int]$Duration = 1800,
    [string]$ApiUrl = 'http://127.0.0.1:8080',
    [string]$RunName = 'Stress'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $root 'Builds\BiohazardIsland.exe'
if (-not (Test-Path -LiteralPath $exe)) { $exe = Join-Path $root 'BiohazardIsland.exe' }
$logRoot = Join-Path $root 'Logs'
if (-not (Test-Path $exe)) { throw "Build missing: $exe" }
New-Item -ItemType Directory -Force -Path $logRoot | Out-Null
$health = Invoke-RestMethod -Uri "$ApiUrl/health"
if ($health.status -ne 'ok') { throw 'Online API is unavailable.' }

$stamp = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$password = 'Stress-Crew-42'
$accounts = @()
for ($i = 0; $i -lt 4; $i++) {
    $username = ($i -eq 0 ? "sh$stamp" : "sc$i$stamp")
    $auth = Invoke-RestMethod -Method Post -Uri "$ApiUrl/api/auth/register" -ContentType 'application/json' -Body (@{
        username = $username; password = $password; displayName = "Stress $i"
    } | ConvertTo-Json)
    $accounts += @{ Username = $username; Password = $password; Id = $auth.user.id }
}

function Read-SharedText([string]$path){
    $stream=[IO.FileStream]::new($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite)
    try{$reader=[IO.StreamReader]::new($stream);return $reader.ReadToEnd()}finally{$stream.Dispose()}
}
$processes = @()
$samples = [Collections.Generic.List[object]]::new()
$watch = [Diagnostics.Stopwatch]::StartNew()
try {
    for ($i = 0; $i -lt 4; $i++) {
        $start = [Diagnostics.ProcessStartInfo]::new()
        $start.FileName = $exe
        $start.WorkingDirectory = Split-Path -Parent $exe
        $start.UseShellExecute = $false
        $role = $i -eq 0 ? '--stress-online-host' : '--stress-online-client'
        $logName = $i -eq 0 ? "${RunName}Host.log" : "${RunName}Client$i.log"
        $log = Join-Path $logRoot $logName
        $start.Arguments = "$role --bot --stress-seconds=$Duration --api-url=$ApiUrl -logFile `"$log`""
        $start.Environment['BIOHAZARD_STRESS_LOBBY'] = "QA4 $stamp"
        $start.Environment[$i -eq 0 ? 'BIOHAZARD_STRESS_HOST_USER' : 'BIOHAZARD_STRESS_CLIENT_USER'] = $accounts[$i].Username
        $start.Environment[$i -eq 0 ? 'BIOHAZARD_STRESS_HOST_PASSWORD' : 'BIOHAZARD_STRESS_CLIENT_PASSWORD'] = $password
        $process = [Diagnostics.Process]::Start($start)
        $processes += $process
        Start-Sleep -Seconds ($i -eq 0 ? 6 : 2)
    }

    $nextSample = 30
    while (-not $processes[0].HasExited) {
        if ($watch.Elapsed.TotalSeconds -gt $Duration + 180) { throw 'Stress test timed out before host completion.' }
        for ($i = 1; $i -lt 4; $i++) {
            if ($processes[$i].HasExited -and -not $processes[0].HasExited -and $watch.Elapsed.TotalSeconds -lt $Duration - 20) {
                throw "Client $i exited early with code $($processes[$i].ExitCode)."
            }
        }
        if ($watch.Elapsed.TotalSeconds -ge $nextSample) {
            $nextSample += 30
            $sampleProcesses = @($processes | Where-Object { -not $_.HasExited } | ForEach-Object {
                $_.Refresh()
                @{ id = $_.Id; cpuSeconds = [math]::Round($_.TotalProcessorTime.TotalSeconds, 2); workingSetMB = [math]::Round($_.WorkingSet64 / 1MB, 1) }
            })
            $samples.Add(@{ elapsedSeconds = [math]::Floor($watch.Elapsed.TotalSeconds); processes = $sampleProcesses })
            $runningHostText = Read-SharedText (Join-Path $logRoot "${RunName}Host.log")
            if ($runningHostText -match 'Exception:') { throw "Runtime exception detected at $($watch.Elapsed.TotalSeconds) seconds; stress aborted." }
        }
        Start-Sleep -Seconds 5
    }
    for ($i = 1; $i -lt 4; $i++) {
        if (-not $processes[$i].WaitForExit(90000)) { throw "Client $i did not exit after host completion." }
    }

    $logs = @($processes | ForEach-Object { $_.StartInfo.Arguments })
    $hostLog = Join-Path $logRoot "${RunName}Host.log"
    $hostText = [IO.File]::ReadAllText($hostLog)
    if ($hostText -notmatch "STRESS_HOST_COMPLETE duration=$Duration") { throw 'Host completion marker missing.' }
    if ($hostText -match 'Exception:') { throw 'Runtime or Netcode exception found in host log.' }
    if ($Duration -ge 420 -and $hostText -notmatch 'STRESS_HOST_COMPLETE[^\r\n]*victories=[1-9]') { throw 'No full ten-wave victory was recorded.' }
    for ($i = 1; $i -lt 4; $i++) {
        $clientText = [IO.File]::ReadAllText((Join-Path $logRoot "${RunName}Client$i.log"))
        if ($clientText -notmatch "STRESS_CLIENT_COMPLETE duration=$Duration") { throw "Client $i completion marker missing." }
        if ($clientText -notmatch 'players=4') { throw "Client $i never observed four players." }
    }
    if ($hostText -notmatch 'players=4') { throw 'Host never observed four players.' }
    $completeLine = ($hostText -split "\r?\n" | Where-Object { $_ -like '*STRESS_HOST_COMPLETE*' } | Select-Object -Last 1)
    $result = [ordered]@{
        run = $RunName; requestedSeconds = $Duration; actualSeconds = [math]::Round($watch.Elapsed.TotalSeconds, 1)
        result = 'PASS'; summary = $completeLine; processSamples = $samples
    }
    $result | ConvertTo-Json -Depth 6 | Set-Content -Path (Join-Path $logRoot "$RunName-performance.json") -Encoding utf8
    Write-Output "FOUR_PLAYER_STRESS: PASS run=$RunName $completeLine"
}
finally {
    foreach ($process in $processes) {
        if (-not $process.HasExited) { $process.Kill($true); $process.WaitForExit(5000) | Out-Null }
    }
}
