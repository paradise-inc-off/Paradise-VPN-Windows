[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Path,
    [Parameter(Mandatory = $true)]
    [string]$CertificateThumbprint,
    [string]$TimestampUrl = "https://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"
$thumbprint = ($CertificateThumbprint -replace "\s", "").ToUpperInvariant()
if ($thumbprint -notmatch "^[0-9A-F]{40}$") {
    throw "CertificateThumbprint must contain the 40-character SHA-1 certificate thumbprint used by signtool /sha1."
}

$certificate = $null
$storeName = $null
foreach ($candidateStore in @("CurrentUser", "LocalMachine")) {
    $candidatePath = "Cert:\$candidateStore\My\$thumbprint"
    if (Test-Path $candidatePath) {
        $certificate = Get-Item $candidatePath
        $storeName = $candidateStore
        break
    }
}

if ($null -eq $certificate) {
    throw "Code-signing certificate $thumbprint was not found in CurrentUser or LocalMachine Personal store."
}
if (-not $certificate.HasPrivateKey) {
    throw "The selected certificate does not have an accessible private key."
}
$codeSigningOid = "1.3.6.1.5.5.7.3.3"
if (-not ($certificate.EnhancedKeyUsageList | Where-Object { $_.ObjectId.Value -eq $codeSigningOid })) {
    throw "The selected certificate is not valid for Code Signing."
}
if ($certificate.NotAfter -le (Get-Date)) {
    throw "The selected certificate has expired."
}

$signToolCommand = Get-Command "signtool.exe" -ErrorAction SilentlyContinue
if ($null -ne $signToolCommand) {
    $signTool = $signToolCommand.Source
}
else {
    $programFilesX86 = ${env:ProgramFiles(x86)}
    if ([string]::IsNullOrWhiteSpace($programFilesX86)) {
        throw "signtool.exe was not found. Install the Windows SDK Signing Tools."
    }
    $kitsBin = Join-Path $programFilesX86 "Windows Kits\10\bin"
    $signTool = Get-ChildItem $kitsBin -Filter "signtool.exe" -File -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.DirectoryName -match "\\x64$" } |
        Sort-Object FullName -Descending |
        Select-Object -First 1 -ExpandProperty FullName
    if ([string]::IsNullOrWhiteSpace($signTool)) {
        throw "signtool.exe was not found. Install the Windows SDK Signing Tools."
    }
}

$resolvedPath = (Resolve-Path $Path).Path
function Test-PortableExecutable([System.IO.FileInfo]$Candidate) {
    $stream = $null
    try {
        $stream = [System.IO.File]::OpenRead($Candidate.FullName)
        if ($stream.Length -lt 2) { return $false }
        return ($stream.ReadByte() -eq 0x4D -and $stream.ReadByte() -eq 0x5A)
    }
    catch {
        return $false
    }
    finally {
        if ($null -ne $stream) { $stream.Dispose() }
    }
}

if (Test-Path $resolvedPath -PathType Container) {
    # Keep the byte-identical native runtime required by the helper.
    $pinnedNative = @('xray.exe', 'wintun.dll') | ForEach-Object {
        Join-Path (Join-Path $resolvedPath 'Xray') $_
    }
    $files = @(Get-ChildItem $resolvedPath -File -Recurse |
        Where-Object { $_.FullName -notin $pinnedNative -and (Test-PortableExecutable $_) } |
        Sort-Object FullName)
}
else {
    $files = @(Get-Item $resolvedPath)
    if (-not (Test-PortableExecutable $files[0])) {
        throw "The selected file is not a Portable Executable: $resolvedPath"
    }
}

if ($files.Count -eq 0) {
    throw "No executable files were found at $resolvedPath"
}

foreach ($file in $files) {
    $existingSignature = Get-AuthenticodeSignature $file.FullName
    if ($existingSignature.Status -eq "Valid") {
        Write-Host "Already signed, preserving signature: $($file.FullName)"
        continue
    }
    if ($existingSignature.Status -ne "NotSigned") {
        throw "Refusing to sign a file with status $($existingSignature.Status): $($file.FullName)"
    }

    $arguments = @(
        "sign",
        "/fd", "SHA256",
        "/tr", $TimestampUrl,
        "/td", "SHA256",
        "/sha1", $thumbprint
    )
    if ($storeName -eq "LocalMachine") {
        $arguments += "/sm"
    }
    $arguments += $file.FullName

    & $signTool @arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Authenticode signing failed: $($file.FullName)"
    }

    & $signTool "verify" "/pa" "/all" $file.FullName
    if ($LASTEXITCODE -ne 0) {
        throw "Authenticode verification failed: $($file.FullName)"
    }
}

Write-Host "Authenticode signing completed for $resolvedPath"
