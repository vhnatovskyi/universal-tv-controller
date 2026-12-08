# Локальна вебверсія Universal TV Controller

Сервер на ThinkCentre, керування Google TV / Sony BRAVIA з Safari/Chrome на телефоні без встановлення застосунку. **Це частина основного репозиторію**, а не окрема копія протоколу. Desktop MAUI та ASP.NET Core мають прямий ProjectReference на одну [Shared-бібліотеку](../src/Shared/BraviaRemote.Shared.csproj).

Sony IP Control може залишатися вимкненим: використовуємо Google TV Remote Service зі спарюванням кодом, без Sony REST/IRCC та PSK. Ручне введення IP лише задає адресу для Google TV; серверу потрібен доступ до цього сервісу на ТВ.

## Документи

- [Специфікація й roadmap](WEB-SPECIFICATION.uk.md)
- [Архітектурне рішення: один репозиторій, два артефакти](ARCHITECTURE.uk.md)
- [Перевірки й обмеження](WEB-VALIDATION.uk.md)
- [Сторінки Vue/Quasar і frontend-розробка](WEB-UI.uk.md)

## ThinkCentre: Linux + Docker Compose

Рекомендовано Linux x86-64, Docker Engine та Compose v2, Ethernet на сервері й DHCP reservation для сервера/ТВ. Телефон, сервер та ТВ мають бачити одне одного в LAN; guest Wi-Fi/client isolation можуть блокувати зв'язок.

Команди виконуються з кореня репозиторію:

```sh
cp .env.example .env
# Заміни значення у .env на випадковий ключ: openssl rand -hex 32
docker compose up -d --build
```

Відкрий на телефоні `http://<LAN-IP-ThinkCentre>:8080` та введи **8-цифровий код входу** з журналу запуску (`docker compose logs tvremote`). Він одноразовий і дійсний 5 хвилин. На вже підключеному пристрої натисни значок QR у списку телевізорів: звичайна камера іншого телефона відкриє вибір пульта без введення ключа. Поруч із QR є код для ручного введення. Для відновлення доступу залишається згорнутий «Вхід адміністратора» з ключем із `.env` або перезапуск сервера для нового стартового коду.

Після входу знайди ТВ або вкажи його IP вручну, почни спарювання та введи 6 символів з екрана ТВ. **Код входу в браузер і код спарювання ТВ — різні речі.** Сервер спаровується окремо від desktop-клієнта й має власний сертифікат.

Браузер запам’ятовується на 30 днів через HttpOnly/SameSite cookie; QR не містить постійного ключа. QR і ручний код одного запрошення взаємно одноразові; діють 5 хвилин, перебір обмежено. Код у QR передається у URL fragment та прибирається до обміну на сесію. Ключі захисту cookie зберігаються у volume `/data/browser-keys`, тому cookie працює після restart. «Вийти» прибирає cookie цього браузера; зміна `TVREMOTE_ACCESS_TOKEN` скасовує всі попередні браузерні сесії.

Для QR з правильною адресою, особливо за reverse proxy або у Docker Desktop, задай у `.env` `TVREMOTE_PUBLIC_URL=http://<LAN-IP-ThinkCentre>:8080`. Це адреса для домашньої мережі без шляху. Без неї використовується адреса відкритого сервера; для `localhost` сервер намагається підставити LAN IPv4 з активного мережевого інтерфейсу.

Compose використовує **host networking** для mDNS. `ports:` не потрібен. Потрібні TCP 8080 телефон → сервер, TCP 6466/6467 сервер → ТВ, UDP mDNS `224.0.0.251:5353`. Для WoL додатково UDP broadcast :9. Вхідний 8080 дозволь у firewall лише з домашньої підмережі. Автоматичний пошук у Docker Desktop Windows/macOS не гарантовано; орієнтир — native Linux, fallback — ручний IP.

HTTP у preview не шифрує ключ і текст між телефоном та сервером: використовуй довірену LAN, не відкривай порт у WAN. Для недовіреної мережі потрібен HTTPS. Канал сервер → ТВ використовує TLS із pinning сертифіката після спарювання. Увесь UI локальний, без CDN та хмарного акаунта; після завантаження образу інтернет для роботи сервера не потрібен.

## Автоматичний deploy через GitHub Actions: WebUI

Після публікації перевіреного образу з `main` job `Deploy WebUI` запускається
на self-hosted Linux x64 runner з label `universal-tv-controller` (`think-center`).
Він використовує GitHub Environment **WebUI**, завантажує образ за незмінним digest
та запускає Compose-сервіс на **http://<LAN-IP-ThinkCentre>:5101**.
Windows/iOS-збірки та публікація образу в Environment `Production` не змінюються.
Deploy не запускається з pull requests або інших гілок.

Налаштування **Settings → Environments → WebUI**:

- Secret `TVREMOTE_ACCESS_TOKEN`: випадковий ключ щонайменше з 32 символів
  (`openssl rand -hex 32`). Це постійний серверний ключ, не GitHub runner token.
- Secrets `REGISTRY_USERNAME`, `REGISTRY_PASSWORD`: дані для читання приватного
  registry. Secrets з Environment `Production` автоматично не передаються у
  `WebUI`; додай їх окремо. Для публічного образу обидва можна не задавати.
- Variable `REGISTRY_HOST`: за замовчуванням `registry.hoo-ly.com`; має збігатися
  з registry у `Production`.
- Variable `TVREMOTE_PORT`: за замовчуванням **5101**.
- Variable `TVREMOTE_PUBLIC_URL` (необов'язково): `http://<LAN-IP-ThinkCentre>:5101`
  для LAN-посилань/QR та посилання на GitHub deployment. `localhost` тут не підходить.

На машині runner потрібні Docker Engine, Compose v2, Bash і curl. Користувач
служби runner має виконувати `docker info` без sudo. Якщо додаєш його до групи
`docker`, перезапусти **лише службу цього runner-а**, щоб вона отримала нові групи.
Дозволь вхідний TCP **5101** у firewall з домашньої підмережі.

Для ручного запуску: **Actions → Deploy WebUI → Run workflow → main**.
Параметр `tag` — `latest`, `sha-xxxxxxxxxxxx` або опублікований `vX.Y.Z`.
Попередній опублікований тег можна використати для ручного повернення версії.
Автоматичний deploy отримує digest саме від CI, а не mutable `latest`.
Виклик reusable workflow з CI має містити `secrets: inherit`, інакше секрети
Environment `WebUI` можуть надходити порожніми, хоча ручний deploy працює.

Використовуються [Compose overlay](../compose.webui.yaml) і
[deployment script](../scripts/Deploy-WebUI.sh) зі стабільним project name
`universal-tv-controller-webui`. Сервіс працює незалежно від завершення Actions
job, перезапускається після reboot (`unless-stopped`), а pairing і browser keys
зберігаються у volume `universal-tv-controller-webui_tvremote-data`.
Це окремий volume: дані попереднього ручного Compose-запуску автоматично не мігрують.
Workflow не виконує `down -v`, глобальний Docker prune або зупинку чужих контейнерів.
Паралельні deployments серіалізовано; успіх підтверджує `/healthz` на порту 5101
(або заданому `TVREMOTE_PORT`). Невдале завантаження образу не зупиняє поточний сервіс;
при помилці вже запущеної нової версії автоматичного rollback немає.

Для першого входу отримай одноразовий код **локально на сервері**:

```sh
docker logs --since 5m universal-tv-controller-webui-tvremote-1
```

Код дійсний 5 хвилин після старту. Якщо прострочений — перезапусти цей контейнер
і перечитай logs. Після входу додавай телефон через сторінку «Підключити телефон».
Workflow навмисно не публікує application logs з кодами входу в Actions.

## Що реалізовано

- Адаптивний український Vue + Quasar UI зі сторінковим роутингом: окремі екрани входу, списку ТВ, пошуку, pairing, пульта, застосунків, тексту, гучності, живлення й профілю.
- mDNS discovery, ручний IPv4 RFC1918, спарювання кодом; 2 хв на введення, cancel і завершення при shutdown.
- Профілі та сертифікати у persistent volume; редагування назви/IP/MAC без втрати pairing.
- D-pad, OK, Home, Back, input, settings, power toggle та явне on/off.
- Гучність ±, mute, читання рівня, точне значення 0–100 і presets 3/5/10/30 (не вище реального максимуму ТВ).
- Текст у відкрите поле ТВ, YouTube/Netflix/Київстар ТБ.
- Окреме пробудження WoL за збереженою MAC; успіх лише після підтвердження power state через Google TV.
- Одна дія на конкретний ТВ, різні ТВ — паралельно; без необмеженої черги. Одна pairing session на сервер.
- Збереження вибраного ТВ на час вкладки; мережеві помилки й обмежений час HTTP-очікування.

WoL залежить від моделі/мережі й налаштування Remote start / Powered on by apps на ТВ. Явне «Увімкнути» використовує Google TV POWER, а «Пробудити (WoL)» — magic packet без повторних power toggle. MAC можна залишити порожньою; тоді WoL-кнопка недоступна. Зміна IP працює для того самого спарованого ТВ; заміна телевізора вимагає нового pairing. Підтримки Sony REST/IRCC немає і не потрібно.

Постійні TV-сесії, live active-app/volume, утримання кнопок та browser session замість shared token залишаються в roadmap. Реальний телевізор та фізичні Safari/Chrome ще не перевірені.

## Дані й оновлення

```sh
docker compose down
docker compose up -d --build
```

Не додавай `-v` до down, якщо хочеш зберегти pairing. Файл `/data/profiles.json` у named volume `tvremote-data` містить приватні ключі, не зашифрований; Linux directory mode 0700, file mode 0600. Backup слід зберігати як секрет. Контейнер non-root, read-only root filesystem, tmpfs для /tmp, capabilities dropped. Видалення профілю на сервері не відкликає його сертифікат на ТВ; за потреби видали довірений пульт і в налаштуваннях телевізора.

## Розробка та перевірки

Потрібні .NET SDK з кореневого global.json та Node 24 для frontend-збірки (або Docker, який містить обидва build stages). Для Web не потрібні MAUI workloads. ASP.NET build/publish автоматично збирає Vue/Quasar assets. У runtime-образі немає Node, frontend sources чи desktop. Подробиці та карта маршрутів — у [WEB-UI](WEB-UI.uk.md).

```powershell
$keyBytes = New-Object byte[] 32
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($keyBytes)
$rng.Dispose()
$env:TVREMOTE_ACCESS_TOKEN = -join ($keyBytes | ForEach-Object { $_.ToString('x2') })
# Подивись ключ локально для входу: $env:TVREMOTE_ACCESS_TOKEN
$env:TVREMOTE_DATA = "$PWD/data"
dotnet run --project src/Web/TvRemote.Web.csproj --urls http://0.0.0.0:8080
```

В іншому терміналі:

```powershell
dotnet build src/Web/TvRemote.Web.csproj -c Release
dotnet run --project tests/GoogleTvProtocol/GoogleTvProtocol.csproj -c Release
dotnet run --project tests/WebServices/WebServices.csproj -c Release
dotnet run --project tests/WebIntegration/WebIntegration.csproj -c Release
npm test --prefix src/Web/ClientApp
npm run build --prefix src/Web/ClientApp
# Для запущеного сервера, з його TVREMOTE_ACCESS_TOKEN:
./scripts/Test-Web.ps1 -BaseUrl http://localhost:8080
```

Протокольні та web integration тести займають TCP 6466/6467 на loopback; запускай їх послідовно. Немає звернень до справжнього ТВ: приватні IP у тестовому API перенаправляє на loopback тільки тестова DI-реєстрація. У production немає налаштування для обходу LAN-валідації.

```sh
# Усі три набори тестів у Linux:
docker build --target tests -t universal-tv-controller:web-tests .
# Лише runtime-образ:
docker build -t universal-tv-controller:web-dev .
```

## Артефакти одного релізу

Після успішного web job у CI гілки `main` окремий job публікує `<REGISTRY_HOST>/universal-tv-controller:sha-<12 символів SHA>` і `:latest` через GitHub Environment **Production**. У pull request образ не публікується й registry-секрети не передаються. Прострочений CI run публікує лише SHA-тег, якщо `main` уже змінився; публікації серіалізовані. Для ручного повторення доступний запуск CI через Actions → CI → Run workflow на `main`.

Наявний Windows release workflow зберігає EXE installer/portable ZIP/checksums. Незалежний container job того самого тега `vX.Y.Z` використовує **Production**, перевіряє версію, запускає Linux-тести та публікує `<REGISTRY_HOST>/universal-tv-controller:vX.Y.Z` і `:latest`. Шлях образу не містить GitHub owner; registry host приводиться до нижнього регістру. Для контрольованого оновлення краще фіксувати версію або SHA.

Налаштування **Settings → Environments → Production**:

- Variable `REGISTRY_HOST`: `registry.hoo-ly.com` (без `https://` і без шляху; порт можна вказати).
- Secrets `REGISTRY_USERNAME`, `REGISTRY_PASSWORD`: облікові дані з правом push до registry. Workflow не використовує GitHub token для входу в цей registry.
- За наявності required reviewers або обмежень tags/branches у Production job чекатиме схвалення або відповідного тега. Налаштування захисту workflow не змінює.

З поточною конфігурацією образи: `registry.hoo-ly.com/universal-tv-controller:vX.Y.Z` і `:latest`. Для завантаження приватного образу на ThinkCentre виконай `docker login registry.hoo-ly.com` з обліковими даними читача. Для використання готового образу заміни `build: .` у Compose на `image: registry.hoo-ly.com/universal-tv-controller:vX.Y.Z`, вказавши реальну опубліковану версію; решту LAN/volume/environment налаштувань збережи.

Це опис підготовленого workflow, **не твердження про вже опублікований image**. Зміни опубліковано в гілці PR; релізний тег, публікацію образу та Windows-релізу в цьому завданні не запускали. Локальний Compose за замовчуванням збирає з вихідного коду.
