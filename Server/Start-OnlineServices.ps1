param(
    [string]$PublicAddress = '127.0.0.1',
    [string]$ListenUrl = 'http://0.0.0.0:8080',
    [string]$CertificatePath = '',
    [string]$CertificatePassword = ''
)
$ErrorActionPreference = 'Stop'
$serverRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$env:Server__PublicAddress = $PublicAddress
$env:ASPNETCORE_URLS = $ListenUrl
if ($CertificatePath) {
    $env:ASPNETCORE_Kestrel__Certificates__Default__Path = (Resolve-Path $CertificatePath).Path
    $env:ASPNETCORE_Kestrel__Certificates__Default__Password = $CertificatePassword
}
$published = Join-Path $serverRoot 'Publish\BiohazardIsland.Server.exe'
if (Test-Path $published) {
    & $published
} else {
    dotnet run -c Release --project (Join-Path $serverRoot 'BiohazardIsland.Server\BiohazardIsland.Server.csproj') --urls $ListenUrl
}
