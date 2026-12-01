[CmdletBinding()]
param(
    [ValidateSet("win-x64")]
    [string]$Runtime = "win-x64",
    [ValidatePattern("^\d+\.\d+\.\d+(\.\d+)?$")]
    [string]$Version = "2.0.1",
    [switch]$SkipXrayDownload,
    [switch]$SkipObfuscation
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$artifacts = Join-Path $root "artifacts"
$output = Join-Path $artifacts "ParadiseVPN-$Runtime"
$staging = Join-Path $artifacts ".staging-$Runtime"
$appStage = Join-Path $staging "app"
$tunnelStage = Join-Path $staging "tunnel"
$versionParts = $Version.Split('.')
$fileVersion = if ($versionParts.Count -eq 3) { "$Version.0" } else { $Version }

# A failed UI startup may leave a windowless test process alive. Stop only the
# process launched from this artifact directory before replacing its files.
Get-Process -Name "ParadiseVPN" -ErrorAction SilentlyContinue | ForEach-Object {
    $testProcess = $_
    try {
        if (-not [string]::IsNullOrWhiteSpace($testProcess.Path) -and
            $testProcess.Path.StartsWith($output, [StringComparison]::OrdinalIgnoreCase)) {
            Stop-Process -Id $testProcess.Id -Force
            $testProcess.WaitForExit(5000)
        }
    }
    catch {
        Write-Warning "Could not stop the previous test process $($testProcess.Id): $($_.Exception.Message)"
    }
}

if (-not $SkipXrayDownload) {
    & (Join-Path $PSScriptRoot "Get-Xray.ps1")
}

$xray = Join-Path $root 'src\ParadiseVPN.App\Xray'
$hashes = Get-Content -Raw (Join-Path $root 'third_party\xray\runtime-hashes.json') | ConvertFrom-Json
foreach ($item in $hashes.PSObject.Properties) {
    $path = Join-Path $xray $item.Name
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $item.Value) {
        throw "Unexpected Xray runtime file: $($item.Name). Run scripts\Get-Xray.ps1."
    }
}

Push-Location (Join-Path $root 'src\ParadiseVPN.App\web')
try {
    npm.cmd ci
    if ($LASTEXITCODE -ne 0) { throw 'UI package restore failed.' }
    npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'UI build failed.' }
}
finally { Pop-Location }

if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
if (Test-Path $output) { Remove-Item $output -Recurse -Force }
New-Item -ItemType Directory -Path $appStage, $tunnelStage, $output -Force | Out-Null

dotnet publish (Join-Path $root "src\ParadiseVPN.App\ParadiseVPN.App.csproj") `
    -c Release -r $Runtime --self-contained true -p:PublishSingleFile=false `
    -p:PublishTrimmed=false -p:PublishReadyToRun=false -p:EnableMsixTooling=true `
    -p:Version=$Version -p:AssemblyVersion=$fileVersion -p:FileVersion=$fileVersion `
    -p:InformationalVersion=$Version -o $appStage
if ($LASTEXITCODE -ne 0) { throw "ParadiseVPN.App publish failed." }

dotnet publish (Join-Path $root "src\ParadiseVPN.Tunnel\ParadiseVPN.Tunnel.csproj") `
    -c Release -r $Runtime --self-contained true -p:PublishSingleFile=false `
    -p:Version=$Version -p:AssemblyVersion=$fileVersion -p:FileVersion=$fileVersion `
    -p:InformationalVersion=$Version -o $tunnelStage
if ($LASTEXITCODE -ne 0) { throw "ParadiseVPN.Tunnel publish failed." }

Copy-Item (Join-Path $appStage "*") $output -Recurse -Force
New-Item -ItemType Directory -Path (Join-Path $output "Tunnel"), (Join-Path $output "Xray") -Force | Out-Null
Copy-Item (Join-Path $tunnelStage "*") (Join-Path $output "Tunnel") -Recurse -Force
Copy-Item (Join-Path $root "src\ParadiseVPN.App\Xray\*") (Join-Path $output "Xray") -Recurse -Force
foreach ($name in @('LICENSE.txt', 'COPYRIGHT.md', 'THIRD-PARTY-NOTICES.md')) {
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination $output -Force
}

if (-not $SkipObfuscation) {
    & (Join-Path $PSScriptRoot "Obfuscate.ps1") -PublishDirectory $output -Version $Version
}

Write-Host "Paradise VPN published to $output"
Write-Host "Use Build-Release.ps1 and a trusted Authenticode certificate to publish an installer."
