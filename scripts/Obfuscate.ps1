[CmdletBinding()]
param(
    [string]$PublishDirectory,
    [ValidatePattern("^\d+\.\d+\.\d+(\.\d+)?$")]
    [string]$Version = "2.0.0"
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if ([string]::IsNullOrWhiteSpace($PublishDirectory)) {
    $PublishDirectory = Join-Path $root "artifacts\ParadiseVPN-win-x64"
}

$PublishDirectory = (Resolve-Path $PublishDirectory).Path
$coreAssembly = Join-Path $PublishDirectory "ParadiseVPN.Core.dll"
$tunnelDirectory = Join-Path $PublishDirectory "Tunnel"
$tunnelAssembly = Join-Path $tunnelDirectory "ParadiseVPN.Tunnel.dll"

foreach ($requiredFile in @($coreAssembly, $tunnelAssembly)) {
    if (-not (Test-Path $requiredFile -PathType Leaf)) {
        throw "Required assembly was not found: $requiredFile"
    }
}

$workDirectory = Join-Path $root "artifacts\.obfuscation"
$inputDirectory = Join-Path $workDirectory "input"
$outputDirectory = Join-Path $workDirectory "output"
$configPath = Join-Path $workDirectory "obfuscar.xml"
$mappingPath = Join-Path $outputDirectory "Mapping.xml"
$toolManifest = Join-Path $root ".config\dotnet-tools.json"

# Windows propagates Mark-of-the-Web from a downloaded ZIP to extracted files.
# The .NET CLI refuses to read a blocked local-tool manifest, so unblock only
# this pinned manifest (never the whole source tree) before restoring Obfuscar.
if ($null -ne (Get-Command "Unblock-File" -ErrorAction SilentlyContinue)) {
    Unblock-File -LiteralPath $toolManifest
}

if (Test-Path $workDirectory) {
    Remove-Item $workDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $inputDirectory, $outputDirectory -Force | Out-Null

Copy-Item $coreAssembly (Join-Path $inputDirectory "ParadiseVPN.Core.dll") -Force
Copy-Item $tunnelAssembly (Join-Path $inputDirectory "ParadiseVPN.Tunnel.dll") -Force

function ConvertTo-XmlAttribute([string]$Value) {
    return [System.Security.SecurityElement]::Escape($Value)
}

$inputXml = ConvertTo-XmlAttribute $inputDirectory
$outputXml = ConvertTo-XmlAttribute $outputDirectory
$publishXml = ConvertTo-XmlAttribute $PublishDirectory
$tunnelXml = ConvertTo-XmlAttribute $tunnelDirectory
$coreInputXml = ConvertTo-XmlAttribute (Join-Path $inputDirectory "ParadiseVPN.Core.dll")
$tunnelInputXml = ConvertTo-XmlAttribute (Join-Path $inputDirectory "ParadiseVPN.Tunnel.dll")
$mappingXml = ConvertTo-XmlAttribute $mappingPath

$config = @"
<?xml version="1.0" encoding="utf-8"?>
<Obfuscator>
  <Var name="InPath" value="$inputXml" />
  <Var name="OutPath" value="$outputXml" />
  <Var name="KeepPublicApi" value="true" />
  <Var name="HidePrivateApi" value="true" />
  <Var name="HideStrings" value="true" />
  <Var name="RenameProperties" value="false" />
  <Var name="RenameEvents" value="false" />
  <Var name="SkipGenerated" value="true" />
  <Var name="ReuseNames" value="true" />
  <Var name="LogFile" value="$mappingXml" />
  <Var name="XmlMapping" value="true" />
  <AssemblySearchPath path="$publishXml" />
  <AssemblySearchPath path="$tunnelXml" />
  <Module file="$coreInputXml">
    <SkipNamespace name="ParadiseVPN.Core.Models*" />
  </Module>
  <Module file="$tunnelInputXml" />
</Obfuscator>
"@

[System.IO.File]::WriteAllText(
    $configPath,
    $config,
    [System.Text.UTF8Encoding]::new($false))

Push-Location $root
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet tool restore failed." }

    dotnet tool run obfuscar.console $configPath
    if ($LASTEXITCODE -ne 0) { throw "Obfuscar failed." }
}
finally {
    Pop-Location
}

$obfuscatedCore = Join-Path $outputDirectory "ParadiseVPN.Core.dll"
$obfuscatedTunnel = Join-Path $outputDirectory "ParadiseVPN.Tunnel.dll"
foreach ($obfuscatedFile in @($obfuscatedCore, $obfuscatedTunnel)) {
    if (-not (Test-Path $obfuscatedFile -PathType Leaf)) {
        throw "Obfuscar did not create the expected file: $obfuscatedFile"
    }
}

# The app and helper each load their own copy of Core, so both must be identical.
Copy-Item $obfuscatedCore $coreAssembly -Force
Copy-Item $obfuscatedCore (Join-Path $tunnelDirectory "ParadiseVPN.Core.dll") -Force
Copy-Item $obfuscatedTunnel $tunnelAssembly -Force

Get-ChildItem $PublishDirectory -Filter "*.pdb" -File -Recurse | Remove-Item -Force

$symbolsDirectory = Join-Path $root "artifacts\symbols\$Version"
New-Item -ItemType Directory -Path $symbolsDirectory -Force | Out-Null
if (Test-Path $mappingPath -PathType Leaf) {
    Copy-Item $mappingPath (Join-Path $symbolsDirectory "Obfuscar-Mapping.xml") -Force
}

Write-Host "Core and Tunnel were obfuscated successfully."
Write-Host "Private Obfuscar map: $(Join-Path $symbolsDirectory 'Obfuscar-Mapping.xml')"
Write-Host "ParadiseVPN.dll was intentionally left unobfuscated to preserve WinUI XAML bindings."
