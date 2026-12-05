param([string]$OutputZip = '')
$ErrorActionPreference = 'Stop'
$serverRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $serverRoot
$builds = Join-Path $root 'Builds'
if ([string]::IsNullOrWhiteSpace($OutputZip)) { $OutputZip = Join-Path $builds 'BiohazardIsland-Windows.zip' }
$gameExe = Join-Path $builds 'BiohazardIsland.exe'
$serverExe = Join-Path $serverRoot 'Publish\BiohazardIsland.Server.exe'
if (-not (Test-Path -LiteralPath $gameExe)) { throw 'Build the Windows game first.' }
if (-not (Test-Path -LiteralPath $serverExe)) { throw 'Publish the online service first.' }
$staging = Join-Path $env:TEMP ("BiohazardIsland-Release-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging | Out-Null
try {
    foreach ($item in Get-ChildItem -LiteralPath $builds -Force) {
        if ($item.Name -in @('BiohazardIsland-Windows.zip','BiohazardIsland-Android.zip','Android','Shots','Biohazard Island_BurstDebugInformation_DoNotShip')) { continue }
        Copy-Item -LiteralPath $item.FullName -Destination (Join-Path $staging $item.Name) -Recurse -Force
    }
    Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $staging
    Copy-Item -LiteralPath (Join-Path $root 'DEVELOPMENT_PROGRESS.md') -Destination $staging
    $packageServer = New-Item -ItemType Directory -Path (Join-Path $staging 'Server')
    foreach ($name in @('Start-OnlineServices.ps1','Start-DedicatedServer.ps1','README.md')) {
        Copy-Item -LiteralPath (Join-Path $serverRoot $name) -Destination $packageServer.FullName
    }
    $publishTarget = New-Item -ItemType Directory -Path (Join-Path $packageServer.FullName 'Publish')
    Get-ChildItem -LiteralPath (Join-Path $serverRoot 'Publish') -File | Where-Object { $_.Extension -ne '.pdb' } |
        Copy-Item -Destination $publishTarget.FullName -Force
    $testsTarget = New-Item -ItemType Directory -Path (Join-Path $packageServer.FullName 'Tests')
    Get-ChildItem -LiteralPath (Join-Path $serverRoot 'Tests') -Filter '*.ps1' -File | Copy-Item -Destination $testsTarget.FullName -Force
    # 明确排除账号数据、日志、凭证、令牌、源码构建缓存和截图。
    if (Test-Path -LiteralPath $OutputZip) { Remove-Item -LiteralPath $OutputZip -Force -Confirm:$false }
    Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $OutputZip -CompressionLevel Optimal
    $hash = Get-FileHash -LiteralPath $OutputZip -Algorithm SHA256
    $size = (Get-Item -LiteralPath $OutputZip).Length
    Write-Output ("RELEASE_PACKAGE: PASS path={0} bytes={1} sha256={2}" -f $OutputZip,$size,$hash.Hash)
} finally {
    Remove-Item -LiteralPath $staging -Recurse -Force -Confirm:$false
}
