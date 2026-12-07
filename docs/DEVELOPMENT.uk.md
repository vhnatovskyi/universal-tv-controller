# Розробка й релізи

[English](DEVELOPMENT.md)

- `src/App` містить інтерфейс MAUI, локальні налаштування, переклади та код платформ.
- `src/Shared` містить клієнт спарування й керування Google TV.
- У `installer` є опис інсталятора Windows, у `scripts` — сценарії збірки та перевірки, а в `.github/workflows` — CI та публікація за тегами.

Для Windows потрібні .NET 10 SDK, навантаження `maui-windows` та Inno Setup 6. Виконай із кореня репозиторію:

```powershell
./scripts/Build-Release.ps1
./scripts/Test-Installer.ps1
```

Запускай перевірку інсталятора в чистому середовищі Windows із закритим Universal TV Controller. Вона встановлює застосунок у тимчасову папку, а потім видаляє його. Для локальної збірки лише портативного ZIP виконай `./scripts/Build-Release.ps1 -SkipInstaller`.

На Mac із сумісним Xcode та .NET 10:

```sh
dotnet workload install maui-ios
dotnet build src/App/BraviaRemote.csproj -f net10.0-ios -t:Run -p:RuntimeIdentifier=iossimulator-arm64
```

Для фізичного iPhone обери сертифікат розробника та профіль підпису. Під час розробки з Windows можна використати [Pair to Mac](https://learn.microsoft.com/dotnet/maui/ios/pair-to-mac?view=net-maui-10.0).

Швидкі кнопки запуску працюють через [протокол Android TV Remote](https://github.com/sonalder-darlene/libremote-android-tv/blob/main/PROTOCOL.md). Спарування використовує порт 6467, а запуск застосунків — 6466. Дані спарування залишаються в захищеному сховищі застосунку.

Щоб випустити нову версію:

1. Вкажи однакову тричастинну версію у `version.json` і `ApplicationDisplayVersion` проєкту MAUI. Збільш `ApplicationVersion` для iOS.
2. Онови обидві мови в [нотатках до релізу](RELEASE-NOTES.md) і запусти збірку та перевірку інсталятора Windows.
3. Запуш коміт у `main` і відповідний тег `vX.Y.Z`. GitHub Actions збере Windows ZIP та інсталятор, перевірить встановлення й опублікує обидва файли разом із `SHA256SUMS.txt`. CI також збирає версію для симулятора iOS. Для публікації збірки на фізичний iPhone потрібне окреме налаштування підпису.

## Вебклієнт

Браузерний пульт використовує той самий `src/Shared`, що й MAUI, але окремий ASP.NET Core процес та сховище pairing. Дивись [локальний запуск](WEB.uk.md), [архітектуру](ARCHITECTURE.uk.md) та [специфікацію](WEB-SPECIFICATION.uk.md). Linux Docker build не потребує MAUI workloads. Наявні команди Windows release не змінено.
