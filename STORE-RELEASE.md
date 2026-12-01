# Paradise VPN: публикация через Microsoft Store MSIX

Основной Store-релиз собирается как **unsigned MSIX x64**. Сертификат покупать не нужно: после успешной сертификации Microsoft Store подписывает пакет сертификатом Microsoft. Обычный EXE-инсталлятор остаётся отдельным каналом распространения и не затронут.

> Важно: VPN использует отдельный `ParadiseVPN.Tunnel.exe`, который запрашивает UAC только после нажатия «Подключить». Поэтому пакет объявляет restricted capability `allowElevation`. Microsoft должна отдельно одобрить эту возможность; наличие capability в manifest не гарантирует принятия приложения.

## 1. Создать правильный продукт в Partner Center

Для MSIX нужен продукт типа **MSIX or PWA app**. Ранее созданный черновик типа **EXE or MSI app** нельзя переключить на MSIX и в его разделе «Управление пакетами» нельзя загрузить `.msix`.

Если EXE/MSI-продукт ещё не опубликован:

1. Откройте его страницу **Product setup** и удалите черновик.
2. Создайте новый продукт: **New product → MSIX or PWA app**.
3. Зарезервируйте имя `Paradise VPN`.

Если после удаления имя остаётся занятым, не создавайте другое написание бренда: откройте обращение в Partner Center Support и попросите освободить reservation.

## 2. Скопировать Store Identity

В новом MSIX-продукте откройте **Product identity / Package identity** и скопируйте без изменений:

- **Identity name** — похоже на `12345Publisher.ParadiseVPN`;
- **Publisher** — строка вида `CN=...`;
- **Publisher display name**.

Эти значения не являются секретами, но должны в точности совпадать с Partner Center. Не подставляйте название компании вручную и не используйте Publisher от собственного сертификата.

## 3. Заранее запросить allowElevation

До отправки пакета напишите на `reportapp@microsoft.com`. Готовый английский шаблон находится в [STORE-ALLOWELEVATION-REQUEST.md](STORE-ALLOWELEVATION-REQUEST.md).

Приложите:

- Partner Center product name и Product ID;
- описание пользовательского сценария подключения;
- объяснение, почему повышение требуется только Tunnel Helper;
- подтверждение, что основное окно запускается без прав администратора;
- ссылку на privacy policy и сайт поддержки.

Сохраните ответ Microsoft — его можно упомянуть в certification notes.

## 4. Собрать Store MSIX

Откройте PowerShell в корне проекта и выполните:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Build-StoreMsix.ps1 `
    -IdentityName "ТОЧНОЕ_IDENTITY_NAME_ИЗ_PARTNER_CENTER" `
    -Publisher "CN=ТОЧНЫЙ_PUBLISHER_ИЗ_PARTNER_CENTER" `
    -PublisherDisplayName "Paradise VPN" `
    -Version 0.3.1
```

Для повторной сборки без повторного скачивания Xray:

```powershell
.\scripts\Build-StoreMsix.ps1 `
    -IdentityName "ТОЧНОЕ_IDENTITY_NAME" `
    -Publisher "CN=ТОЧНЫЙ_PUBLISHER" `
    -PublisherDisplayName "Paradise VPN" `
    -Version 0.3.1 `
    -SkipXrayDownload
```

Скрипт:

1. публикует App и Tunnel как self-contained `win-x64`;
2. обфусцирует `ParadiseVPN.Core.dll` и `ParadiseVPN.Tunnel.dll`;
3. добавляет Xray, Wintun, Store assets и MSIX manifest;
4. удаляет PDB из публичного пакета;
5. создаёт `artifacts\store\ParadiseVPN_0.3.1.0_x64.msix`;
6. выводит SHA-256.

`ParadiseVPN.dll` намеренно не обфусцируется, чтобы не повредить WinUI XAML/XBF. Карта Obfuscar остаётся приватной в `artifacts\symbols\<версия>`.

Для сборки нужен Windows 11 SDK с `MakeAppx.exe`. Если скрипт его не найдёт, откройте **Visual Studio Installer → Modify → Individual components** и добавьте актуальный Windows 11 SDK/Signing Tools.

## 5. Как тестировать

Итоговый MSIX специально не подписан. Его нельзя устанавливать двойным щелчком до обработки Store — это ожидаемое поведение.

- До отправки продолжайте функциональный тест через рабочий EXE Setup.
- Для проверки структуры MSIX используйте Windows App Certification Kit.
- После публикации установите именно скрытый/private Store-релиз и повторите полный smoke-test.

Не подписывайте Store MSIX случайным самоподписанным или коммерческим сертификатом: Publisher сертификата должен совпадать с Store Identity. Microsoft подпишет одобренный пакет бесплатно.

## 6. Загрузить пакет

В новом MSIX-продукте:

1. Создайте submission.
2. В разделе **Packages** перетащите `.msix` из `artifacts\store`.
3. Укажите рынки, бесплатную цену, языки `ru-RU` и `en-US`.
4. Заполните privacy policy URL, support URL, описание и возрастной рейтинг.
5. Загрузите чистые скриншоты без панели Live Visual Tree.
6. В **Certification notes** вставьте текст из [STORE-CERTIFICATION-NOTES.md](STORE-CERTIFICATION-NOTES.md), добавьте временный тестовый аккаунт с активной подпиской и, если уже получено, номер одобрения `allowElevation`.

Сначала публикуйте как **private audience** или пакетный flight. После установки из Store проверьте:

- запуск, вход, регистрацию и смену языка;
- имена и флаги локаций;
- подключение Auto и ручной локации после UAC;
- изменение внешнего IP и DNS;
- отключение и восстановление маршрутов;
- автозапуск через Windows StartupTask;
- YooKassa и Telegram Stars;
- обновление поверх предыдущей Store-версии;
- удаление через «Установленные приложения».

## 7. Версии и обновления

MSIX использует четырёхкомпонентную версию. `0.3.1` автоматически превращается в `0.3.1.0`. Для следующей отправки увеличьте версию, например до `0.3.2`.

Store сам раздаёт дифференциальные обновления. Не заменяйте опубликованный пакет той же версией и не включайте в Store-версию собственный автообновлятор EXE.

## EXE-инсталлятор остаётся доступен

Для локального теста или отдельного web-канала по-прежнему используется:

```powershell
.\scripts\Build-Release.ps1 -Version 0.3.1 -Unsigned
```

Но публичная раздача EXE вне Store требует доверенной Authenticode-подписи. Бесплатная Store-подпись распространяется только на MSIX, полученный пользователем из Microsoft Store.

## Официальная документация

- [Microsoft: signing options for MSIX](https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview)
- [Microsoft: app capability declarations and restricted capabilities](https://learn.microsoft.com/en-us/windows/uwp/packaging/app-capability-declarations)
- [Microsoft: StartupTask for packaged desktop apps](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.startuptask)
- [Microsoft: distribute a Win32 app through Store](https://learn.microsoft.com/en-us/windows/apps/distribute-through-store/how-to-distribute-your-win32-app-through-microsoft-store)
