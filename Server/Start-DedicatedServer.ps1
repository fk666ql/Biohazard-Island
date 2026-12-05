param(
    [Parameter(Mandatory=$true)][string]$ServerUser,
    [string]$ApiUrl = 'http://127.0.0.1:8080',
    [string]$PublicAddress = '127.0.0.1',
    [int]$Port = 7777,
    [string]$LobbyName = 'Biohazard Dedicated',
    [switch]$Windowed
)
$ErrorActionPreference = 'Stop'
$serverRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectRoot = Split-Path -Parent $serverRoot
$gameExe = Join-Path $projectRoot 'BiohazardIsland.exe'
if (-not (Test-Path -LiteralPath $gameExe)) { $gameExe = Join-Path $projectRoot 'Builds\BiohazardIsland.exe' }
if (-not (Test-Path -LiteralPath $gameExe)) { throw "Game build not found beside this package or under Builds\." }
if (-not $env:BIOHAZARD_SERVER_PASSWORD) {
    $secure = Read-Host "Password for $ServerUser" -AsSecureString
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { $env:BIOHAZARD_SERVER_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}
$env:BIOHAZARD_SERVER_USER = $ServerUser
$env:BIOHAZARD_PUBLIC_ADDRESS = $PublicAddress
$env:BIOHAZARD_LOBBY_NAME = $LobbyName
$arguments = @("--api-url=$ApiUrl", "--public-address=$PublicAddress", "--port=$Port", '--dedicated')
if (-not $Windowed) { $arguments = @('-batchmode', '-nographics') + $arguments }
& $gameExe @arguments
