<p align="center">
  <img src="banner.png" alt="Paradise VPN" width="700">
</p>

<p align="center">
<a href="https://github.com/paradise-inc-off/Paradise-VPN-Windows/stargazers"><img src="https://img.shields.io/github/stars/paradise-inc-off/Paradise-VPN-Windows?style=for-the-badge&logo=github" alt="GitHub Stars"></a>
<a href="https://github.com/paradise-inc-off/Paradise-VPN-Windows/releases"><img src="https://img.shields.io/github/downloads/paradise-inc-off/Paradise-VPN-Windows/total?style=for-the-badge&logo=github" alt="Downloads"></a>
<a href="https://github.com/paradise-inc-off/Paradise-VPN-Windows/releases/latest"><img src="https://img.shields.io/github/v/release/paradise-inc-off/Paradise-VPN-Windows?style=for-the-badge&logo=github" alt="Latest Release"></a>
<a href="https://github.com/paradise-inc-off/Paradise-VPN-Windows/releases/latest"><img src="https://img.shields.io/github/release-date/paradise-inc-off/Paradise-VPN-Windows?style=for-the-badge&logo=github" alt="Release Date"></a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-10%20x64-0078D4?style=for-the-badge&logo=windows11&logoColor=white" alt="Windows 10">
  <img src="https://img.shields.io/badge/Windows-11%20x64-0078D4?style=for-the-badge&logo=windows11&logoColor=white" alt="Windows 11">
  <img src="https://img.shields.io/badge/C%23-WinUI%203-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt="C# and WinUI 3">
</p>

Официальный Windows-клиент **Paradise VPN** с нативным VPN-подключением, современным интерфейсом Windows 11 и управлением аккаунтом прямо из приложения.

---

## ✨ Возможности

* 🔐 Нативное VPN-подключение через Wintun TUN
* ⚡ Xray-core Native TUN
* 🌐 TCP / UDP, IPv4 / IPv6
* 🌍 Автоматический режим **Auto** и ручной выбор локации
* 👤 Вход и регистрация по Email
* ✈️ Авторизация через Telegram
* 🎁 Активация пробного периода
* 💳 Управление подпиской и оплатой
* 🎟️ Промокоды и баланс
* 💻 Управление подключёнными устройствами
* 🔁 Управление автопродлением
* 🎁 Реферальная система и подарки
* 💬 Обращения в поддержку
* 🚀 Автозапуск вместе с Windows
* 🇷🇺 Русский и 🇬🇧 English
* 🔄 Автоматическое обновление конфигурации серверов
* 🧭 Подробная диагностика VPN-подключения
* 🎨 Системный фон Mica и нативный интерфейс Windows 11

---

## 🔐 VPN

Paradise VPN использует нативный **Xray-core TUN** и сетевой адаптер **Wintun**.

```text
Приложения Windows
        ↓
Сетевой стек Windows
        ↓
Wintun TUN
        ↓
Xray-core
        ↓
Paradise VPN
        ↓
VPN-сервер
        ↓
Интернет
```

Приложение получает готовую конфигурацию от инфраструктуры Paradise VPN и поддерживает серверную балансировку, DNS, маршрутизацию и автоматический выбор серверов.

Режим **Auto** самостоятельно использует актуальную серверную конфигурацию, а при необходимости пользователь может выбрать конкретную локацию вручную.

Для операций с сетевым адаптером используется отдельный Tunnel Helper. Основной интерфейс приложения работает без прав администратора, а стандартное окно UAC появляется только при подключении к VPN.

---

## 👤 Аккаунт и подписка

Большинство функций Paradise VPN доступны без перехода в Telegram-бот или браузер:

* профиль;
* подписка;
* продление;
* способы оплаты;
* баланс;
* промокоды;
* подключённые устройства;
* автопродление;
* реферальная система;
* подарки;
* поддержка.

Новые пользователи могут зарегистрироваться и активировать доступный пробный период непосредственно в приложении.

---

## ⚡ Быстрое подключение

Подключение к Paradise VPN выполняется прямо с главного экрана приложения.

Главный экран позволяет:

* подключить последнюю выбранную локацию или режим `Auto`;
* отключить VPN повторным нажатием;
* видеть текущее состояние подключения;
* быстро перейти к выбору другой локации;
* проверить состояние подписки, баланс и количество устройств.

Windows запрашивает права администратора только при запуске VPN-подключения. После отключения сетевые маршруты и настройки DNS автоматически восстанавливаются.

---

## 🎨 Интерфейс

Приложение создано на современном Windows-стеке:

`C#` · `.NET 10` · `WinUI 3` · `Windows App SDK` · `Mica`

Интерфейс выполнен в нативном стиле Windows 11 с системным материалом Mica, адаптивными карточками, акцентным оранжевым цветом и плавными анимациями.

Поддерживаются разные размеры окна, полноэкранный режим, русский и английский языки, а также отдельный приветственный экран при первом запуске.

---

## 🛡️ Безопасность

Данные авторизации хранятся в защищённом хранилище **Windows Credential Locker**.

Основной процесс Paradise VPN не работает с правами администратора. Для управления Wintun, маршрутами и DNS используется отдельный Tunnel Helper, запускаемый только после подтверждения стандартного запроса Windows UAC.

Обмен между приложением и Tunnel Helper выполняется через защищённый локальный канал с одноразовым токеном.

Чувствительные серверные ключи, платёжные секреты и административные данные не хранятся внутри установщика.

---

## 📥 Установка

1. Откройте [Releases](https://github.com/paradise-inc-off/Paradise-VPN-Windows/releases).
2. Выберите последнюю версию.
3. Скачайте файл из раздела **Assets**.
4. Запустите установщик.
5. Завершите установку и откройте Paradise VPN.
6. Войдите в аккаунт или зарегистрируйтесь.
7. Выберите режим `Auto` или нужную локацию.
8. Нажмите **Подключить** и подтвердите стандартный запрос Windows UAC.

> До завершения Authenticode-подписи Windows SmartScreen может показывать предупреждение о неизвестном издателе. Проверяйте SHA-256 и скачивайте установщик только из официального репозитория Paradise VPN.

> Скачивайте Paradise VPN только из официального GitHub-репозитория, Microsoft Store или с официальных ресурсов Paradise VPN.

---

## 🧰 Требования

* Подключение к интернету
* Права администратора для создания VPN-подключения
* Активная подписка или доступный пробный период Paradise VPN

---

## 🔗 Официальные ресурсы

🌐 **Сайт:** https://paradisevpn.su

📢 **Telegram:** [@para_dise_vpn](https://t.me/para_dise_vpn)

🤖 **Telegram-бот:** [@paradise_vpn_bot](https://t.me/paradise_vpn_bot)

👤 **Личный кабинет:** https://cabinet.paradisevpn.su

---

<p align="center">
  <b>Paradise VPN for Windows</b><br>
  Быстро. Удобно. Нативно.
</p>

## Сборка и лицензия

Для сборки нужны Windows x64, Windows SDK, .NET SDK 10.0.404 или более свежий
патч этой ветки, Node.js с npm и Go (с возможностью загрузить toolchain 1.27.4).
Запустите `scripts/Publish.ps1 -SkipObfuscation` для сборки приложения.
Этот скрипт собирает WebView-интерфейс и пересобирает проверенный Xray.

`scripts/Build-Release.ps1 -SkipObfuscation -CertificateThumbprint <thumbprint>`
создаёт установщик с Authenticode-подписью. Для этого нужны Inno Setup,
Windows SDK Signing Tools и доверенный сертификат подписи кода с доступным
закрытым ключом. Параметр `-Unsigned` предназначен для локальной проверки.

Код клиента и скрипты сборки распространяются по [GPL-3.0-only](LICENSE.txt).
Условия для брендинга и сторонних компонентов описаны в [COPYRIGHT.md](COPYRIGHT.md)
и [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

При переходе с прежней версии проверьте, остались ли после аварийного
завершения старые файлы `config-*.json` в `%ProgramData%\ParadiseVPN\runtime`
или `proxy-*.json` в `%LOCALAPPDATA%\ParadiseVPN\runtime`. Это временные
VPN-профили. Удалите их вручную после выхода из старого клиента.
