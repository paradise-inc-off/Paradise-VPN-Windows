# Third-party notices

Paradise VPN bundles third-party runtime components only in published builds:

- **Xray-core**, Mozilla Public License 2.0 — https://github.com/XTLS/Xray-core
- **Wintun**, WireGuard project — https://www.wintun.net/
- **Windows App SDK / WinUI 3**, Microsoft — https://github.com/microsoft/WindowsAppSDK

Build and installer tooling (not bundled as application runtime libraries):

- **Obfuscar**, MIT License — https://github.com/obfuscar/obfuscar
- **Inno Setup**, Inno Setup License — https://jrsoftware.org/isinfo.php

Review the corresponding license files from each pinned distribution before shipping a signed release. Paradise VPN application source remains proprietary unless its owner chooses another license.

## Patched Windows Xray runtime

The Windows runtime builds Xray-core v26.11.9 with Go 1.27.4 and pinned
security updates for Gorilla WebSocket, klauspost/compress and golang.org/x/crypto.
The Xray source, dependency versions, checksums and build instructions are
provided by [Get-Xray.ps1](scripts/Get-Xray.ps1) and [third_party/xray](third_party/xray).
Wintun and geodata are taken from the verified upstream Windows archive.
The elevated helper verifies the distributed bytes of Xray, Wintun and the
geodata before starting Xray.
