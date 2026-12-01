[CmdletBinding()]
param([string]$Destination = (Join-Path $PSScriptRoot '..\src\ParadiseVPN.App\Xray'))

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Destination = [IO.Path]::GetFullPath($Destination)
$metadata = Join-Path $root 'third_party\xray'
$hashes = Get-Content -Raw (Join-Path $metadata 'runtime-hashes.json') | ConvertFrom-Json
$temp = Join-Path ([IO.Path]::GetTempPath()) ('ParadiseVPN-Xray-' + [Guid]::NewGuid().ToString('N'))
$sourceSha = 'd5a47bed1b85e1cdfe3cb2f88a02e2db7144f0f8bee541d20b84fafa8fdf6c8d'
$archiveSha = '1262522266337b824f07beb8e1375786b437683b3890105469088f8e17e0a69d'

function Assert-Sha256($path, $expected) {
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected) {
        throw "SHA-256 mismatch for $path"
    }
}

$previousEnvironment = @{}
foreach ($name in @('GOOS', 'GOARCH', 'CGO_ENABLED', 'GOTOOLCHAIN', 'GOAMD64', 'GOFLAGS', 'GOWORK', 'GOEXPERIMENT')) {
    $previousEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
}
try {
    New-Item -ItemType Directory -Path $temp | Out-Null
    $source = Join-Path $temp 'xray-source.tar.gz'
    $archive = Join-Path $temp 'xray-assets.zip'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://codeload.github.com/XTLS/Xray-core/tar.gz/refs/tags/v26.11.9' -OutFile $source
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/XTLS/Xray-core/releases/download/v26.11.9/Xray-windows-64.zip' -OutFile $archive
    Assert-Sha256 $source $sourceSha
    Assert-Sha256 $archive $archiveSha

    tar -xzf $source -C $temp
    if ($LASTEXITCODE -ne 0) { throw 'Could not extract verified Xray source.' }
    $sourceDir = Join-Path $temp 'Xray-core-26.11.9'
    $runtime = Join-Path $temp 'runtime'
    Expand-Archive -LiteralPath $archive -DestinationPath $runtime
    Copy-Item -LiteralPath (Join-Path $metadata 'go.mod'), (Join-Path $metadata 'go.sum') -Destination $sourceDir -Force

    $env:GOOS = 'windows'
    $env:GOARCH = 'amd64'
    $env:CGO_ENABLED = '0'
    $env:GOTOOLCHAIN = 'go1.27.4'
    $env:GOAMD64 = 'v1'
    $env:GOFLAGS = ''
    $env:GOWORK = 'off'
    $env:GOEXPERIMENT = ''
    Push-Location $sourceDir
    try {
        go build -mod=readonly -trimpath -buildvcs=false '-ldflags=-s -w -buildid=' -o (Join-Path $runtime 'xray.exe') ./main
        if ($LASTEXITCODE -ne 0) { throw 'Patched Xray build failed.' }
    }
    finally { Pop-Location }
    foreach ($item in $hashes.PSObject.Properties) {
        Assert-Sha256 (Join-Path $runtime $item.Name) $item.Value
    }
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    foreach ($name in @('xray.exe', 'wintun.dll', 'geoip.dat', 'geosite.dat', 'LICENSE')) {
        Copy-Item -LiteralPath (Join-Path $runtime $name) -Destination $Destination -Force
    }
    Set-Content -LiteralPath (Join-Path $Destination 'VERSION') -Value 'v26.11.9-paradise' -Encoding UTF8
    @{
        version = 'v26.11.9-paradise'
        sourceSha256 = $sourceSha
        archiveSha256 = $archiveSha
        executableSha256 = $hashes.'xray.exe'
    } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Destination 'PROVENANCE.json') -Encoding UTF8
    Write-Host "Verified patched Xray installed to $Destination"
}
finally {
    foreach ($name in $previousEnvironment.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previousEnvironment[$name])
    }
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}
