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
npm run build --prefix src/Web/ClientApp
docker build --target tests -t universal-tv-controller:web-tests .
docker build -t universal-tv-controller:web-dev .
# Для запущеного сервера з його TVREMOTE_ACCESS_TOKEN:
./scripts/Test-Web.ps1 -BaseUrl http://localhost:8080
```

Portable build не потребує Inno Setup: `./scripts/Build-Release.ps1 -SkipInstaller`. Повторна збірка тієї самої версії у непорожній dist навмисно відхиляється скриптом; використовуй іншу OutputDirectory.

[Критерії приймання на обладнанні](WEB-SPECIFICATION.uk.md#10-критерії-приймання-mvp-на-обладнанні) залишаються невідміченими. Ні емулятор, ні збірка не доводять доступність Google TV у конкретній домашній мережі. Початкові локальні перевірки виконано до створення PR. Гілку надалі опубліковано для PR; релізний tag, EXE installer publication і registry push у цьому завданні не виконувались.

## Оновлення registry

Release container job підключено до GitHub Environment `Production`, `REGISTRY_HOST=registry.hoo-ly.com`, з environment secrets `REGISTRY_USERNAME` і `REGISTRY_PASSWORD`. Наявність імен секретів і значення host перевірено через GitHub API; значення секретів не читалися. YAML та формування image name перевіряються локально; реальна авторизація й push перевіряться під час тегованого релізу. Жодних вимкнень TLS або змін environment protection rules не додано.

## Оновлення Vue + Quasar UI

Початкові перевірки таблиці вище стосуються попереднього статичного UI. Актуальний frontend тепер у ClientApp, генерований wwwroot не комітиться.

- PASS: 29 Vitest перевірок auth/transport, timeout/cancellation, IP/MAC/name validation на Windows і Linux Node build stage.
- PASS: vue-tsc strict typecheck та Vite production build.
- PASS: 8 Playwright сценаріїв у встановленому Edge: login/guards/logout, empty state, окремі маршрути, deep-link reload, D-pad/app commands, текст і помилки, точна гучність, power page, profile edit/delete confirmation, discovery/pairing success/cancel/reload та компактний мобільний пульт.
- PASS: mobile regression у viewport 393×659, 393×724, 393×600 та 320×600 із симульованими safe-area відступами: один заголовок пристрою, повернення вгорі, живлення всередині картки, весь блок керування притиснутий до нижньої навігації без перекриття та горизонтального/вертикального прокручування. Це перевірка Edge з розмірами iPhone, не запуск Safari на фізичному iPhone.
- PASS: адаптивність 320/390 px та desktop 1440 px; основні кнопки пульта вище нижньої навігації, без горизонтального overflow; локальний font іконок завантажується. Знімок мобільного пульта оглянуто після завершення анімації.
- PASS: Docker production image з Node build stage; Node і frontend source не потрібні у runtime.
- PASS: .NET protocol/service/HTTP+TLS integration suites у Linux; integration suite також перевіряє SPA history fallback, наявність реального module asset та JSON 404 для помилкового API URL.
- PASS: HTTP smoke нового Vue runtime, включно з прямим відкриттям вкладеного маршруту.

Playwright використовує синтетичні API-відповіді та не надсилає команд на справжній ТВ. Browser navigation не замінює physical TV acceptance. Перевірка справжнього TLS протоколу виконується окремо .NET емулятором. Серверні API та Shared протокол під час UI-перенесення не переписувалися.

Команди актуального frontend:

```sh
npm ci --prefix src/Web/ClientApp
npm test --prefix src/Web/ClientApp
npm run build --prefix src/Web/ClientApp
# Для ізольованого runtime на 18080:
npm run test:e2e --prefix src/Web/ClientApp
```

У CI Playwright отримує Chromium, runtime збирається з production Dockerfile, test container видаляється через always() cleanup. Ці нові CI steps підготовлено локально; результат віддаленого запуску слід дивитися в PR.

## QR-вхід, гучність у тулбарі та публікація main

- PASS: 30 Vitest перевірок та strict frontend build.
- PASS: 11 Playwright сценаріїв у Edge: додано 8-цифровий код, QR без другого кроку входу, очищення fragment навіть за помилки, відновлення cookie-сесії, logout, QR на підключеному пристрої, гучність праворуч і невідомий рівень без вигаданого нуля. Основний пульт зі сіткою застосунків 3×2 перевірено у коротких viewport із safe areas без скролів.
- PASS: реальний LAN URL QR → Kestrel → HttpOnly/SameSite cookie → список ТВ, відновлення після очищення sessionStorage та logout у headless Edge. Без синтетичних API-відповідей і без команд керування реальним ТВ; сканування фізичною камерою iPhone не виконувалося.
- PASS: HTTP integration на Windows і Linux Docker: одноразовість QR/ручного коду, replay і підроблена cookie, expiry, IP/global rate limits, захищене створення QR, foreign Origin, cookie після restart, logout. На Windows додатково перевірено скасування cookie зміною ключа сервера.
- PASS: WebServices на Windows/Linux — фонова гучність переривається командою користувача, lease звільняється; звичайні команди того самого ТВ не виконуються паралельно.
- PASS: Linux Docker test target — Google TV protocol, WebServices, WebIntegration, frontend tests/build. Останню зміну frontend watcher для повторного QR у вже відкритій вкладці додатково перевірено 11 сценаріями Edge та strict build на Windows.
- PASS: actionlint 1.7.12 для CI/Release; Compose config; наявність Production registry host і двох імен secrets через GitHub API без читання значень.

CI тепер публікує образ main після успішного web job, без очікування release tag; PR не отримує registry secrets. Фактичний push у приватний registry має виконатися після злиття цієї зміни в main. Локальна перевірка workflow не доводить правильність секретного пароля чи права push; поза GitHub credentials не витягувалися.
