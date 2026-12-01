# Сборка Paradise VPN для Windows

Сборка поддерживает Windows x64. Установите .NET SDK, указанный в
[`global.json`](global.json), Windows SDK, Node.js с npm и Go. Go должен
поддерживать загрузку toolchain 1.27.4. Для запуска приложения требуется
WebView2 Runtime.

В PowerShell из корня проекта соберите веб-интерфейс и приложение одной командой.

```powershell
.\scripts\Publish.ps1 -SkipObfuscation
```

Скрипт загружает проверенные данные, пересобирает Xray с закреплёнными
зависимостями и создаёт `artifacts\ParadiseVPN-win-x64`.

Для установщика нужны Inno Setup и Windows SDK Signing Tools.

```powershell
.\scripts\Build-Release.ps1 -SkipObfuscation -CertificateThumbprint '<thumbprint>'
```

Сертификат подписи кода должен быть доступен в Windows. Для локальной
проверки можно передать `-Unsigned` вместо отпечатка. Для проверки режима
TUN установите приложение в Program Files.

```powershell
dotnet run --project .\tests\ParadiseVPN.Checks -c Release -- --portable
```
