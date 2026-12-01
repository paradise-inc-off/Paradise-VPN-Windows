[CmdletBinding()]
param(
    [ValidateSet("win-x64")]
    [string]$Runtime = "win-x64",
    [ValidatePattern("^\d+\.\d+\.\d+(\.\d+)?$")]
    [string]$Version = "2.0.1",
    [string]$CertificateThumbprint = $env:PARADISE_SIGNING_CERT_THUMBPRINT,
    [string]$TimestampUrl = "https://timestamp.digicert.com",
    [switch]$SkipXrayDownload,
    [switch]$SkipPublish,
    [switch]$SkipObfuscation,
    [switch]$Unsigned
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$publishDirectory = Join-Path $root "artifacts\ParadiseVPN-$Runtime"
$installerDirectory = Join-Path $root "artifacts\installer"
$installerScript = Join-Path $root "installer\ParadiseVPN.iss"
$versionParts = $Version.Split('.')
$fileVersion = if ($versionParts.Count -eq 3) { "$Version.0" } else { $Version }

if (-not $Unsigned -and [string]::IsNullOrWhiteSpace($CertificateThumbprint)) {
    throw "Set PARADISE_SIGNING_CERT_THUMBPRINT or pass -CertificateThumbprint. Use -Unsigned only for local testing."
}

if (-not $SkipPublish) {
    $publishParameters = @{
        Runtime = $Runtime
        Version = $Version
        SkipXrayDownload = $SkipXrayDownload
        SkipObfuscation = $SkipObfuscation
    }
    & (Join-Path $PSScriptRoot "Publish.ps1") @publishParameters
}

if (-not (Test-Path (Join-Path $publishDirectory "ParadiseVPN.exe") -PathType Leaf)) {
    throw "Published application was not found at $publishDirectory"
}

$runtimeHashes = Get-Content -Raw (Join-Path $root 'third_party\xray\runtime-hashes.json') | ConvertFrom-Json
foreach ($item in $runtimeHashes.PSObject.Properties) {
    $path = Join-Path (Join-Path $publishDirectory 'Xray') $item.Name
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $item.Value) {
        throw "Unexpected packaged Xray runtime file: $($item.Name)."
    }
}
foreach ($relative in @('ParadiseVPN.runtimeconfig.json', 'Tunnel\ParadiseVPN.Tunnel.runtimeconfig.json')) {
    $frameworks = (Get-Content -Raw (Join-Path $publishDirectory $relative) | ConvertFrom-Json).runtimeOptions.includedFrameworks
    $runtimeFramework = $frameworks | Where-Object { $_.name -eq 'Microsoft.NETCore.App' } | Select-Object -First 1
    if (-not $runtimeFramework -or [version]$runtimeFramework.version -lt [version]'10.0.15') {
        throw "$relative must include .NET 10.0.15 or a newer patch."
    }
}

if (-not $Unsigned) {
    & (Join-Path $PSScriptRoot "Sign-Release.ps1") `
        -Path $publishDirectory `
        -CertificateThumbprint $CertificateThumbprint `
        -TimestampUrl $TimestampUrl
}

$isccCommand = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
if ($null -ne $isccCommand) {
    $iscc = $isccCommand.Source
}
else {
    $isccCandidates = @()
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        # winget commonly installs Inno Setup per-user without adding it to PATH.
        $isccCandidates += Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"
    }
    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $isccCandidates += Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $isccCandidates += Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"
    }
    $isccCandidates = @($isccCandidates | Where-Object { Test-Path $_ -PathType Leaf })
    $iscc = $isccCandidates | Select-Object -First 1
}
if ([string]::IsNullOrWhiteSpace($iscc)) {
    throw "ISCC.exe was not found in PATH, LocalAppData or Program Files. Reopen PowerShell after installing Inno Setup 6."
}

if (Test-Path $installerDirectory) {
    Remove-Item $installerDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $installerDirectory -Force | Out-Null

$compilerArguments = @("/DAppVersion=$Version", "/DAppFileVersion=$fileVersion")
if ($Unsigned) {
    $compilerArguments += "/DUnsignedBuild=1"
}
else {
    $signToolCommand = Get-Command "signtool.exe" -ErrorAction SilentlyContinue
    if ($null -ne $signToolCommand) {
        $signTool = $signToolCommand.Source
    }
    else {
        $programFilesX86 = ${env:ProgramFiles(x86)}
        $kitsBin = Join-Path $programFilesX86 "Windows Kits\10\bin"
        $signTool = Get-ChildItem $kitsBin -Filter "signtool.exe" -File -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.DirectoryName -match "\\x64$" } |
            Sort-Object FullName -Descending |
            Select-Object -First 1 -ExpandProperty FullName
    }
    if ([string]::IsNullOrWhiteSpace($signTool)) {
        throw "signtool.exe was not found. Install the Windows SDK Signing Tools."
    }

    $normalizedThumbprint = ($CertificateThumbprint -replace "\s", "").ToUpperInvariant()
    $innoSignCommand = '$q' + $signTool + '$q sign /fd SHA256 /tr ' + $TimestampUrl +
        ' /td SHA256 /sha1 ' + $normalizedThumbprint
    if (-not (Test-Path "Cert:\CurrentUser\My\$normalizedThumbprint") -and
        (Test-Path "Cert:\LocalMachine\My\$normalizedThumbprint")) {
        $innoSignCommand += ' /sm'
    }
    $innoSignCommand += ' $f'
    $compilerArguments += "--signtool=paradisesign=$innoSignCommand"
}

& $iscc @compilerArguments $installerScript
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup compilation failed."
}

$installerPath = Join-Path $installerDirectory "ParadiseVPN-Setup-$Version-x64.exe"
if (-not (Test-Path $installerPath -PathType Leaf)) {
    throw "The expected installer was not created: $installerPath"
}

if (-not $Unsigned) {
    & (Join-Path $PSScriptRoot "Sign-Release.ps1") `
        -Path $installerPath `
        -CertificateThumbprint $CertificateThumbprint `
        -TimestampUrl $TimestampUrl
}
else {
    Write-Warning "Unsigned test build: do not distribute it and do not submit it to Microsoft Store."
}

$hash = Get-FileHash $installerPath -Algorithm SHA256
Write-Host "Release installer: $installerPath"
Write-Host "SHA-256: $($hash.Hash)"
