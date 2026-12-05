param([string]$BaseUrl = 'http://127.0.0.1:8080')
$ErrorActionPreference = 'Stop'
function Assert-Check([bool]$Condition, [string]$Message) { if (-not $Condition) { throw $Message } }
function Invoke-Status([scriptblock]$Request) {
    try { & $Request | Out-Null; return 200 }
    catch { return [int]$_.Exception.Response.StatusCode }
}

$health = Invoke-RestMethod -Uri "$BaseUrl/health"
Assert-Check ($health.status -eq 'ok') 'Health check failed.'
$stamp = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$username = "qa$stamp"
$password = 'Correct-Horse-42'
$registration = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/auth/register" -ContentType 'application/json' -Body (@{
    username = $username; password = $password; displayName = 'QA Operator'
} | ConvertTo-Json)
Assert-Check ($registration.token.Length -eq 64) 'Registration did not issue a secure token.'
$headers = @{ Authorization = "Bearer $($registration.token)" }
Assert-Check ((Invoke-Status { Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/auth/register" -ContentType 'application/json' -Body (@{username=$username;password=$password} | ConvertTo-Json) }) -eq 409) 'Duplicate username was accepted.'
Assert-Check ((Invoke-Status { Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/auth/login" -ContentType 'application/json' -Body (@{username=$username;password='wrong-password'} | ConvertTo-Json) }) -eq 401) 'Wrong password was accepted.'

$me = Invoke-RestMethod -Uri "$BaseUrl/api/auth/me" -Headers $headers
Assert-Check ($me.user.username -eq $username) 'Bearer session validation failed.'
$run = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/profile/run" -Headers $headers -ContentType 'application/json' -Body (@{
    wave = 10; kills = 321; samples = 45; victory = $true; weapon = 2
} | ConvertTo-Json)
Assert-Check ($run.victories -eq 1 -and $run.bestWave -eq 10 -and $run.totalKills -eq 321) 'Cloud run was not persisted correctly.'
$profile = Invoke-RestMethod -Uri "$BaseUrl/api/profile" -Headers $headers
Assert-Check ($profile.accountXp -eq $run.accountXp) 'Cloud profile reload failed.'

$lobby = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/lobby/create" -Headers $headers -ContentType 'application/json' -Body (@{
    name = 'QA Island'; address = '127.0.0.1'; port = 7777; maxPlayers = 4
} | ConvertTo-Json)
Assert-Check ($lobby.secret.Length -eq 36 -and $lobby.code.Length -eq 6) 'Lobby credentials were not issued.'
$publicList = Invoke-RestMethod -Uri "$BaseUrl/api/lobby/list" -Headers $headers
Assert-Check ($publicList.lobbies.Count -eq 1 -and $null -eq $publicList.lobbies[0].secret) 'Public lobby list leaked a secret.'
$join = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/lobby/join" -Headers $headers -ContentType 'application/json' -Body (@{lobbyIdOrCode=$lobby.code} | ConvertTo-Json)
Assert-Check ($join.lobby.id -eq $lobby.id -and $join.accountId -eq $registration.user.id) 'Code join failed.'
Assert-Check ((Invoke-Status { Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/lobby/heartbeat" -Headers $headers -ContentType 'application/json' -Body (@{lobbyId=$lobby.id;secret='invalid';players=2;wave=1;state='COMBAT'} | ConvertTo-Json) }) -eq 404) 'Invalid lobby secret was accepted.'
$heartbeat = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/lobby/heartbeat" -Headers $headers -ContentType 'application/json' -Body (@{lobbyId=$lobby.id;secret=$lobby.secret;players=2;wave=1;state='COMBAT'} | ConvertTo-Json)
Assert-Check $heartbeat.updated 'Heartbeat failed.'
Assert-Check ((Invoke-Status { Invoke-RestMethod -Uri "$BaseUrl/api/lobby/list" }) -eq 401) 'Anonymous lobby list was accepted.'
$closed = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/lobby/close" -Headers $headers -ContentType 'application/json' -Body (@{lobbyId=$lobby.id;secret=$lobby.secret} | ConvertTo-Json)
Assert-Check $closed.closed 'Lobby close failed.'
Write-Output "ONLINE_API_SMOKE: PASS user=$username auth=PASS cloudSave=PASS lobby=PASS security=PASS"
