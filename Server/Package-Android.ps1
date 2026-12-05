$ErrorActionPreference = 'Stop'
$serverRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $serverRoot
$android = Join-Path $root 'Builds\Android'
$apk = Join-Path $android 'BiohazardIsland.apk'
$output = Join-Path $root 'Builds\BiohazardIsland-Android.zip'
if (-not (Test-Path -LiteralPath $apk)) { throw 'Build the Android APK first.' }
$staging = Join-Path $env:TEMP ("BiohazardIsland-Android-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging | Out-Null
try {
    Copy-Item -LiteralPath $apk -Destination $staging
    Copy-Item -LiteralPath (Join-Path $android '安装说明.txt') -Destination $staging
    Copy-Item -LiteralPath (Join-Path $android 'Licenses') -Destination $staging -Recurse
    if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Force -Confirm:$false }
    Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $output -CompressionLevel Optimal
    $hash = Get-FileHash -LiteralPath $output -Algorithm SHA256
    $size = (Get-Item -LiteralPath $output).Length
    Write-Output "ANDROID_PACKAGE: PASS path=$output bytes=$size sha256=$($hash.Hash)"
} finally {
    Remove-Item -LiteralPath $staging -Recurse -Force -Confirm:$false
}
