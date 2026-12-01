[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern("^[A-Za-z0-9.-]{3,50}$")]
    [string]$IdentityName,

    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$Publisher,

    [ValidateNotNullOrEmpty()]
    [string]$PublisherDisplayName = "Paradise VPN",

    [ValidatePattern("^\d+\.\d+\.\d+(\.\d+)?$")]
    [string]$Version = "2.0.1",

    [switch]$SkipXrayDownload,
    [switch]$SkipObfuscation
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$artifacts = Join-Path $root "artifacts"
$published = Join-Path $artifacts "ParadiseVPN-win-x64"
$staging = Join-Path $artifacts ".store-msix-x64"
$storeOutput = Join-Path $artifacts "store"
$template = Join-Path $root "store\AppxManifest.template.xml"
$assetSource = Join-Path $root "store\Assets"

$versionParts = @($Version.Split('.'))
if ($versionParts.Count -eq 3) {
    $packageVersion = "$Version.0"
}
else {
    $packageVersion = $Version
}

foreach ($part in $packageVersion.Split('.')) {
    $numericPart = 0
    if (-not [int]::TryParse($part, [ref]$numericPart) -or $numericPart -lt 0 -or $numericPart -gt 65535) {
        throw "Each MSIX version component must be an integer from 0 through 65535: $packageVersion"
    }
}

if (-not $Publisher.Trim().StartsWith("CN=", [StringComparison]::OrdinalIgnoreCase)) {
    throw "Publisher must be copied exactly from Partner Center and normally starts with 'CN='."
}

if (-not (Test-Path $template)) {
    throw "MSIX manifest template was not found: $template"
}
if (-not (Test-Path (Join-Path $assetSource "StoreLogo.png"))) {
    throw "MSIX visual assets were not found: $assetSource"
}

$publishParameters = @{
    Runtime = "win-x64"
    Version = $Version
    SkipXrayDownload = $SkipXrayDownload
    SkipObfuscation = $SkipObfuscation
}
& (Join-Path $PSScriptRoot "Publish.ps1") @publishParameters

if (Test-Path $staging) {
    Remove-Item $staging -Recurse -Force
}
New-Item -ItemType Directory -Path $staging, $storeOutput -Force | Out-Null
Copy-Item (Join-Path $published "*") $staging -Recurse -Force
New-Item -ItemType Directory -Path (Join-Path $staging "Assets") -Force | Out-Null
Copy-Item (Join-Path $assetSource "*") (Join-Path $staging "Assets") -Recurse -Force
Get-ChildItem $staging -Filter "*.pdb" -Recurse -File | Remove-Item -Force

[xml]$manifest = Get-Content $template -Raw
$namespaceManager = New-Object System.Xml.XmlNamespaceManager($manifest.NameTable)
$namespaceManager.AddNamespace("f", "http://schemas.microsoft.com/appx/manifest/foundation/windows10")
$identity = $manifest.SelectSingleNode("/f:Package/f:Identity", $namespaceManager)
$publisherDisplayNameNode = $manifest.SelectSingleNode("/f:Package/f:Properties/f:PublisherDisplayName", $namespaceManager)
if ($null -eq $identity -or $null -eq $publisherDisplayNameNode) {
    throw "MSIX manifest template is invalid."
}

$identity.SetAttribute("Name", $IdentityName.Trim())
$identity.SetAttribute("Publisher", $Publisher.Trim())
$identity.SetAttribute("Version", $packageVersion)
$publisherDisplayNameNode.InnerText = $PublisherDisplayName.Trim()
$manifestPath = Join-Path $staging "AppxManifest.xml"
$manifest.Save($manifestPath)

$sdkBin = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
$makeAppx = Get-ChildItem $sdkBin -Filter "makeappx.exe" -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match "\\x64\\makeappx\.exe$" } |
    Sort-Object -Property {
        try { [version]$_.Directory.Parent.Name }
        catch { [version]"0.0" }
    } -Descending |
    Select-Object -First 1
if ($null -eq $makeAppx) {
    throw "MakeAppx.exe was not found. Install Windows 11 SDK Signing Tools from Visual Studio Installer."
}

$packagePath = Join-Path $storeOutput "ParadiseVPN_$($packageVersion)_x64.msix"
if (Test-Path $packagePath) {
    Remove-Item $packagePath -Force
}

& $makeAppx.FullName pack /d $staging /p $packagePath /o
if ($LASTEXITCODE -ne 0) {
    throw "MakeAppx failed to create the Store package."
}

$hash = (Get-FileHash $packagePath -Algorithm SHA256).Hash
Write-Host ""
Write-Host "Unsigned Microsoft Store package: $packagePath"
Write-Host "SHA-256: $hash"
Write-Warning "This package is intended for Partner Center upload. Windows cannot install it locally until it is signed."
Write-Warning "Microsoft Store will sign the package after certification. Do not sign it with an unrelated certificate."
Write-Warning "The restricted allowElevation capability must be approved by Microsoft for the VPN Tunnel Helper."
