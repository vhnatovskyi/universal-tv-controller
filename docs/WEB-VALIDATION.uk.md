# Перевірки вебверсії у спільному репозиторії

Дата: 2026-12-07. Джерело: гілка `feature/lan-web-controller` основного репозиторію, ізольований worktree. Windows хост: .NET SDK 11 з target net10.0 та MAUI Windows; Linux перевірки: .NET SDK/runtime 10 у Docker Desktop Linux engine. Це не цільовий ThinkCentre.

| Перевірка | Результат |
| --- | --- |
| Web Release build | PASS, 0 warnings / 0 errors |
| MAUI Windows Release build | PASS, 0 warnings / 0 errors; використовує той самий Shared після змін cancellation |
| Windows portable release | PASS `Build-Release.ps1 -SkipInstaller`; ZIP містить PE UniversalTvController.exe, SHA256SUMS збігається |
| EXE installer / встановлення | НЕ ЗАПУСКАЛОСЯ: Inno Setup на хості відсутній; існуючий installer workflow залишено |
| iOS build | НЕ ЗАПУСКАВСЯ локально: потрібен macOS/Xcode; існуючий CI job залишено |
| GoogleTvProtocol | PASS на Windows і Linux: settings hold/release, Sony feature 16, power confirmation, apps, volume targets/hold cancellation, text input, wake-packet validation |
| ReleaseInstaller regression suite | PASS: checksum/download failures, cancellation, cleanup |
| WebServices | PASS на Windows і Linux: private IPv4 boundaries, pairing persistence, edit/delete, MAC validation, duplicate-IP rejection, secret-free DTOs, corrupt-store fail-fast, per-TV concurrency, release after failure |
| WebIntegration | PASS на Windows і Linux: справжній Kestrel HTTP → TLS Google TV pairing → PIN hash proof → persistent profile → новий web host → команда Up |
| Негативні web TLS сценарії | PASS: malformed/wrong PIN, одночасний pairing →409, cancel без збереження, невідомий сертифікат ТВ відхиляється, shutdown закриває pairing socket |
| JS syntax | PASS `node --check` |
| Linux Docker test target | PASS усі три test suites в `docker build --target tests` |
| Linux runtime image | PASS `docker build -t universal-tv-controller:web-dev .`; без MAUI та desktop source у build context COPY |
| Runtime container | PASS non-root uid/gid 1654; read-only root, tmpfs, cap-drop; /data 0700, profiles.json 0600 |
| HTTP smoke | PASS auth 401, foreign Origin 403, LAN validation 400, missing profile 404, UI/health, DTO без secrets; до й після restart з profile volume |
| Compose | PASS config validation; host-network discovery на native Linux ще потребує цільової LAN |
| Browser UI | PASS реальний вхід; синтетичний QA-профіль, редагування назви/IP/MAC через UI/API, нормалізація MAC, увімкнення WoL лише за MAC; reload зберігає вибір |
| Browser viewport | PASS 320×844, 390×844, 768×844: без горизонтального overflow |
| CI/release конфігурація | PASS YAML parse, збережені desktop jobs, додані web/container jobs; GitHub Actions віддалено НЕ запускалися |
| Реальний ТВ / discovery / WoL / фізичні Safari iOS та Chrome Android | НЕ ПЕРЕВІРЕНО: потрібне обладнання та цільова мережа |

Емулятор використовує справжні сертифікати, Google TV framing, PIN proof і TLS pinning. Лише тестовий DI-клас перенаправляє валідовану приватну IP на loopback; production не має такого перемикача. Сервісний unit-test підтверджує паралельність різних ТВ, але не замінює вимірювання двох фізичних телевізорів.

Browser QA використовує окремий disposable volume і явно синтетичний профіль без дійсного сертифіката ТВ. Жодного pairing/control-запиту до реального телевізора під час QA не робилося. Preview-контейнер і його volume після перевірки видаляються, token не зберігається в коді. Локальний image і Windows ZIP залишаються як результати збірки.

## Відтворення

Виконувати з кореня репозиторію, test suites — послідовно через фіксовані loopback TCP 6466/6467:

```powershell
dotnet build src/Web/TvRemote.Web.csproj -c Release
dotnet build src/App/BraviaRemote.csproj -f net10.0-windows10.0.19041.0 -p:BraviaWindowsOnly=true -c Release
dotnet run --project tests/GoogleTvProtocol/GoogleTvProtocol.csproj -c Release
dotnet run --project tests/WebServices/WebServices.csproj -c Release
dotnet run --project tests/WebIntegration/WebIntegration.csproj -c Release
dotnet run --project tests/ReleaseInstaller/ReleaseInstaller.csproj -c Release
node --check src/Web/wwwroot/app.js
docker build --target tests -t universal-tv-controller:web-tests .
docker build -t universal-tv-controller:web-dev .
# Для запущеного сервера з його TVREMOTE_ACCESS_TOKEN:
./scripts/Test-Web.ps1 -BaseUrl http://localhost:8080
```

Portable build не потребує Inno Setup: `./scripts/Build-Release.ps1 -SkipInstaller`. Повторна збірка тієї самої версії у непорожній dist навмисно відхиляється скриптом; використовуй іншу OutputDirectory.

[Критерії приймання на обладнанні](WEB-SPECIFICATION.uk.md#10-критерії-приймання-mvp-на-обладнанні) залишаються невідміченими. Ні емулятор, ні збірка не доводять доступність Google TV у конкретній домашній мережі. Початкові локальні перевірки виконано до створення PR. Гілку надалі опубліковано для PR; релізний tag, EXE installer publication і registry push у цьому завданні не виконувались.

## Оновлення registry

Release container job підключено до GitHub Environment `Production`, `REGISTRY_HOST=registry.hoo-ly.com`, з environment secrets `REGISTRY_USERNAME` і `REGISTRY_PASSWORD`. Наявність імен секретів і значення host перевірено через GitHub API; значення секретів не читалися. YAML та формування image name перевіряються локально; реальна авторизація й push перевіряться під час тегованого релізу. Жодних вимкнень TLS або змін environment protection rules не додано.
