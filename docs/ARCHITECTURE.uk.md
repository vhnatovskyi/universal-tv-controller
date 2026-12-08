# Архітектура: один репозиторій, незалежні клієнти

Рішення узгоджене з уточненням користувача 2026-12-07: desktop і web розвиваються в одному репозиторії, з однією спільною реалізацією Google TV, але різними артефактами.

```text
src/
  Shared/  Google TV wire, pairing, TLS, discovery, control, apps, volume, wake
  App/     MAUI UI + desktop/iOS platform integration
  Web/     ASP.NET Core API + server profile store
    ClientApp/  Vue 3 / Quasar / TypeScript / Vue Router
    wwwroot/    generated Vite output, not tracked
tests/
  GoogleTvProtocol/  protocol regressions (both clients)
  ReleaseInstaller/  desktop updater regressions
  WebServices/      profile persistence/validation and per-TV serialization
  WebIntegration/   real HTTP + TLS Google TV emulator + restart
Dockerfile          Web runtime; optional Linux tests target
compose.yaml        LAN deployment on ThinkCentre
```

## Чому так

Окремі репозиторії на цьому етапі вимагали б копіювати протокол або випускати окремий NuGet-пакет при кожному виправленні. Google TV pairing, TLS pinning, key mapping, volume confirmation і запуск apps ідентичні для обох клієнтів. Один ProjectReference дозволяє виправляти їх атомарно та одразу перевіряти обидва клієнти.

Не переносимо все до Shared: MAUI SecureStorage/Preferences/speech/windows installer залишаються в App. API authentication, JSON profile store, server pairing lifecycle і HTTP sessions — у Web. Не можна ділитися MAUI runtime з Linux-контейнером або віддавати TV private keys браузеру.

Спільна бібліотека не залежить від UI/ASP.NET/MAUI. Web і App посилаються на неї, не один на одного. Web додає optional CancellationToken у спільні методи, не змінюючи наявні виклики desktop. Власні дані pairing desktop і сервера розділені; спільний код не означає спільне сховище ключів.

## Build/release

| Компонент | Збірка | Артефакт |
| --- | --- | --- |
| Windows | Наявний Build-Release.ps1 / Inno Setup | EXE installer, portable ZIP, SHA256SUMS |
| Web | Docker multi-stage ASP.NET Core | Linux amd64 image, persistent volume окремо |
| iOS | Наявний MAUI build workflow | Поточний iOS процес; не змінено |

Container job використовує GitHub Environment `Production`: variable `REGISTRY_HOST` та secrets `REGISTRY_USERNAME` / `REGISTRY_PASSWORD`. Образ публікується в `<REGISTRY_HOST>/universal-tv-controller` з тегом версії і `latest`, не в GHCR. Windows job не залежить від registry credentials.

Тег версії спільний. CI Windows/iOS збережений; Linux web job доданий незалежно, без MAUI workloads. Container release job і Windows publish job можуть завершитися незалежно: це **не атомарна публікація** всіх артефактів. При помилці одного job слід повторити саме його, перевіривши фактичні артефакти. Подальше поліпшення — gate перед спільним оприлюдненням релізу, якщо потрібна сувора атомарність.

Витрати monorepo: більша загальна CI-матриця й спільний versioning. Це прийнятно для одного домашнього контролера; path filters можна додати пізніше. Виносити Shared у окремий пакет доцільно лише при незалежних release cycles або зовнішніх споживачах.

Frontend build ізольований від MAUI: Node/Vite → готові assets → .NET publish. CI перевіряє Vitest, production build і Playwright navigation проти Docker image. ASP.NET обробляє reload вкладених URL через SPA fallback, але не перетворює API 404 на HTML. [Екрани та локальна розробка](WEB-UI.uk.md).

## Походження стартового прототипу

Вебпрототип спочатку створено локально поруч з основним репозиторієм на базі commit `c181a56cb1afb286d068a135c3f3e7958bf92931`. Після зміни рішення його Web-код, тести і Docker-конфігурацію перенесено в worktree основного Git-репозиторію. Стара папка не є другим активним джерелом Shared і не потрібна для збірки. Жодного remote нового репозиторію не створено, жодної ліцензії або сторонніх прав повторного розповсюдження не додано.
