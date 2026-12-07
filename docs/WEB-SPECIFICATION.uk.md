# Специфікація Universal TV Controller Web

Статус: вебпрототип інтегровано в основний репозиторій, специфікація MVP актуалізована. Дата: 2026-12-07.

## 1. Мета

ThinkCentre працює як домашній сервер з одним Docker-контейнером. Користувач відкриває URL у браузері телефона, знаходить ТВ, спарює його кодом і користується пультом без мобільного застосунку, магазину застосунків, зовнішнього акаунта та хмарного сервісу.

Припущення для старту: ThinkCentre x86-64 з Linux, телевізори Google TV / Android TV з Remote Service v2, наявна домашня мережа. Вибір Linux — рекомендація, а не вже підтверджена ОС користувача. «Universal» — назва проєкту, не обіцянка підтримки Samsung Tizen, LG webOS або довільного Sony без Google TV.

## 2. Висновки з desktop-проєкту

### Уточнення вимоги: Sony IP Control вимкнений

За уточненням користувача на телевізорі вимкнене пряме IP-керування; основний і єдиний транспорт вебверсії — Google TV Remote Service v2, як у поточному клієнті. Не вимагати ввімкнення Sony IP Control, REST/IRCC або налаштування Sony pre-shared key; не додавати неявний fallback на ці API.

Google TV Remote також використовує IP-з'єднання в LAN, але окремий сервіс: mDNS для пошуку, TLS TCP 6467 для спарювання кодом і TLS TCP 6466 для команд. Ручний IP — лише альтернатива discovery для цього самого Google TV протоколу. Якщо недоступний саме Remote Service або мережеві з'єднання до ТВ заблоковані, вимкнення Sony IP Control не пояснює і не вирішує цю окрему проблему. Фактичну доступність Google TV треба перевірити на обладнанні.

Поточний клієнт — .NET MAUI для Windows/iOS. Папка Shared уже містить незалежну від MAUI бібліотеку net10.0: GoogleTvApps (спарювання, TLS, пульт, текст, apps), GoogleTvDiscovery (mDNS), GoogleTvVolume, GoogleTvSettings, GoogleTvWake, GoogleTvWire. Протокольні тести використовують локальний TLS-емулятор.

UI, SecureStorage, Preferences, speech recognition і platform-specific wake/discovery не можна просто перенести в браузер. Browser API не дає потрібного довільного TCP/TLS до Google TV та LAN mDNS; тому серверний шлюз необхідний. Наявна бібліотека повторно використовується через ProjectReference без копій протоколу та без переписування на JavaScript. Desktop і Web мають окремі UI, сховища й артефакти; рішення описано в [архітектурі](ARCHITECTURE.uk.md).

## 3. Архітектура

```mermaid
flowchart LR
    Phone[Телефон · Safari / Chrome] -->|HTTP LAN :8080 + ключ| Web[ASP.NET Core · UI та API]
    Web -->|mDNS UDP 5353| Discovery[Пошук Google TV]
    Web -->|TLS TCP 6467 · код з ТВ| Pair[Спарювання]
    Web -->|Pinned TLS TCP 6466| TV[Google TV / BRAVIA]
    Web --> Volume[(Docker volume · профілі та сертифікати)]
```

Один origin для UI/API, без CORS. ASP.NET Core Minimal API + Vue 3/Quasar 2 SPA, TypeScript і Vue Router browser history. Vite збирає локальні assets у wwwroot; Node потрібен лише під час build, не в runtime. Один контейнер, один процес, один екземпляр сервера на volume. JSON-файл з атомарною заміною достатній для кількох домашніх ТВ. MAUI runtime в образі немає. Web та MAUI посилаються на одну Shared-бібліотеку, UI-код не змішується. Карта окремих екранів і frontend architecture — [WEB-UI](WEB-UI.uk.md).

## 4. Сценарії та стан реалізації

| Сценарій | Початковий стан |
| --- | --- |
| Вхід спільним ключем сервера | Реалізовано; ключ, вибраний ТВ і несекретний контекст незавершеного pairing у sessionStorage вкладки |
| Пошук Google TV | Перенесено mDNS; реальна LAN потребує перевірки |
| Додавання вручну | Реалізовано приватні IPv4 RFC1918; DNS/IPv6 не підтримуються |
| Спарювання | Реалізовано start → code → збереження; cancel, expiry, повтор після помилки |
| Кілька телевізорів | Список, вибір, редагування назви/IP/MAC та видалення; профілі спільні для всіх телефонів |
| Основний пульт | D-pad/OK/Home/Back/Input/Settings/Power/Volume/Mute |
| Текст та shortcuts | Активне поле на ТВ; три фіксовані apps |
| Абсолютна гучність, power on/off | Реалізовано API та UI: power on/off, точна гучність, presets 3/5/10/30 |
| Активний app, live status, утримання кнопки | Наступний етап; відсутні у вебверсії |
| Wake-on-LAN | Інтегровано: MAC у профілі, окрема WoL-кнопка/API, підтвердження power state через Google TV; обладнання ще не перевірено |
| Голос | Не входить у перший MVP; можна користуватися диктуванням клавіатури телефона |
| PWA/install/offline | Не потрібні для браузерного пульта; offline не керує ТВ |

Повідомлення «Команду надіслано» не означає підтверджений стан живлення або відтворення. Для apps/power бібліотека намагається отримати підтвердження і повертає помилку, коли його немає. Offline-TV не показується як online лише тому, що профіль збережений. Пробудження залежить від моделі та налаштування «Remote start / Powered on by apps» на ТВ.

## 5. Контракт API v0.1

Відповідь профілю тепер `{id,name,address,macAddress}` (MAC nullable); старий JSON без MAC читається сумісно. PUT профілю зберігає існуючий pairing і перевіряє унікальність IP. Зміна IP не вимикає TLS pinning, тому інший телевізор не буде автоматично довіреним.

Для всіх `/api/*`: заголовок `X-Remote-Token`. JSON body, ліміт 8 KiB, відповідь помилки `{ "error": "..." }`. Сертифікат і fingerprint не входять у публічні DTO.

| Метод | Шлях | Призначення |
| --- | --- | --- |
| GET | /healthz | Readiness без секретів, публічний; перевірка доступності ТВ не виконується |
| GET | /api/tvs | Масив `{id,name,address,macAddress}` |
| PUT | /api/tvs/{id} | `{name,address,macAddress?}` → профіль без секретів |
| DELETE | /api/tvs/{id} | Видалити серверний профіль, 204 |
| POST | /api/discovery | Пошук до приблизно 5 с, масив `{name,address}` |
| POST | /api/pairings | `{name,address}` → `{id,expires}` після появи запиту коду |
| POST | /api/pairings/{id}/code | `{code}` → `{id,name,address,macAddress}` після успішного спарювання |
| DELETE | /api/pairings/{id} | Скасувати очікування коду, 204 |
| POST | /api/tvs/{id}/commands | `{action,text?,package?,volume?}` |

Дії: up/down/left/right/ok/back/home/input/settings/power/powerOn/powerOff/wake/volumeUp/volumeDown/mute/volume/setVolume/text/launch. `volume` читає й повертає `{volume}`; інші успішні дії — `{status:"sent"}`. `text`: 1–1000 символів. `setVolume`: 0–100, але реальний максимум моделі може бути менший. `launch`: лише com.google.android.youtube.tv, com.netflix.ninja, com.kyivstar.tv.androidtv.

Помилки: 400 — некоректні параметри/код; 401 — ключ; 403 — чужий Origin; 404 — відсутній профіль/session; 409 — зайнятий сервер/активне поле потрібне; 502 — ТВ недоступний або не підтвердив дію; 504 — timeout/cancel. Помилки JSON binding і перевищення body можуть мати стандартну відповідь ASP.NET Core без `{error}`; UI має fallback за статусом.

Одна активна pairing session на сервер. Очікування коду — 2 хв після handshake; `expires` відраховується від готовності ТВ прийняти код. Кінець строку, cancel і shutdown скасовують також мережевий протокол. Відключення HTTP-клієнта під час start скасовує незавершений handshake. Профіль зберігається лише після завершення протоколу. Невірний код завершує сесію, наступна спроба починається заново. Cancel закриває незавершену сесію; він не відкликає довіру на ТВ, якщо secret уже був прийнятий. Сервер не зберігає незавершений pairing.

Одна дія на конкретний ТВ; одночасні команда/редагування/видалення цього профілю отримують 409, без накопичення. Різні ТВ можуть виконувати команди паралельно. Типовий timeout бібліотеки 10 с, запуск app з fallback може займати до 24 с, setVolume — 30 с. Дискавері має окремий semaphore. Під час розриву HTTP скасовується виконання команди через linked token. Далі — постійна сесія на ТВ і обмежена черга для швидкого D-pad та кількох телефонів.

## 6. Мережа та Docker

Рекомендований production host: Linux x86-64 + Docker Engine/Compose v2. Host networking дозволяє бачити LAN-інтерфейси й надсилати mDNS запити напряму, але не гарантує відповідь конкретного ТВ. Bridge+ports недостатньо для надійного multicast discovery. На Docker Desktop host networking може потребувати окремого налаштування й не еквівалентний native Linux; гарантований fallback — manual IP за наявності маршруту до ТВ.

- TCP 8080: телефон → сервер.
- UDP 5353 / multicast 224.0.0.251: discovery (наявна реалізація просить unicast-відповідь на ephemeral UDP порт).
- TCP 6467: сервер → TV pairing.
- TCP 6466: сервер → TV control.
- UDP broadcast :9 — для окремої wake-команди, потрібна MAC та підтримка WoL на ТВ.

ТВ, сервер, телефон — без client isolation. Для різних VLAN потрібні маршрути/firewall та за потреби mDNS reflector; це не налаштовується застосунком. DHCP reservation для сервера і ТВ рекомендовано. IP, що змінився, редагується в профілі зі збереженням сертифіката того самого ТВ. Порт UI конфігурується через ASPNETCORE_URLS. Volume обов'язковий для збереження pairing після recreate. Контейнер non-root, read-only filesystem, /tmp tmpfs, capabilities dropped, restart unless-stopped.

## 7. Безпека й дані

Спільний випадковий token ≥32 символів є обов'язковим; сервер не стартує без нього. Це домашня shared-access модель, не багатокористувацький RBAC. Відкликання доступу — заміна token і перезапуск сервера. Запити з чужим Origin блокуються; CORS не вмикається, custom auth header захищає від звичайного cross-origin CSRF. CSP забороняє inline scripts і frame embedding. Статичні assets та health доступні без ключа, керування й профілі — тільки з ключем.

Секрети pairing залишаються на сервері; після першого підтвердження коду TLS перевіряє збережений fingerprint ТВ. JSON з приватними ключами не зашифрований, Linux file mode 0600 і directory 0700, необхідні приватні backups. Не логувати token, code, certificate, текст користувача. API приймає лише приватні IPv4, не довільні URL або ports. Зловмисний авторизований користувач усе ще може ініціювати з'єднання до приватних адрес на фіксованих TV-портах; це не sandbox.

HTTP в MVP не шифрує LAN-трафік телефона. Не виставляти сервер у WAN. Для недовіреної LAN — наступний hardening: HTTPS з довіреним локальним сертифікатом, browser pairing/cookie session, rate limits, обмеження Host і деталізовані дозволи. Reverse proxy потребуватиме коректного forwarded scheme для Origin-перевірки; його конфігурація зараз не входить у поставку.

## 8. UX та нефункціональні вимоги

- Safari iOS і Chrome Android, portrait від 320 CSS px, touch targets ≥48 px, доступні назви й видимий focus.
- Український UI; типові мережеві та pairing-помилки українською; частина валідаційних повідомлень ще англійською.
- Без зовнішніх fonts/scripts/CDN та runtime-потреби в інтернеті. Перше завантаження Docker images потребує інтернету.
- Секрети, профілі, pairing code не в URL; текст ТВ не потрапляє у логи.
- Не обіцяти миттєві натискання: поточна бібліотека створює TLS-сесію для кожної операції. Ціль наступного етапу: p95 <300 мс для навігації на вже підключеному ТВ; виміряти на обладнанні.
- Після серверного restart pairing потрібно почати знову, збережені профілі мають залишитися.
- Немає push-оновлення стану. SSE/WebSocket додається разом з постійною TV-сесією, а не для імітації live status.

## 9. План

### Етап 0 — виконано в цьому старті

Web інтегровано в основний Git-репозиторій зі спільним Shared, ASP.NET API, mobile UI, Dockerfile/Compose, доступом, збереженням/редагуванням профілів, WoL та точною гучністю. Додано per-TV serialization, cancellation, web TLS integration-тести, Linux CI та container release job поряд із Windows артефактами. Результати — у [WEB-VALIDATION](WEB-VALIDATION.uk.md).

### Етап 1 — вертикальна перевірка на ThinkCentre

Розгорнути на цільовому Linux, перевірити multicast і manual IP з реальним BRAVIA, спарити з Safari/Chrome, перевірити всі кнопки й повторний старт контейнера. Зафіксувати модель, firmware, версію Remote Service, ОС хоста, мережевий режим. Виправити фактичні відмінності протоколу. Це пріоритетний наступний крок.

### Етап 2 — повноцінний домашній пульт

Постійна керована сесія на кожен ТВ, reconnect/backoff, per-TV serialization, live volume/active app, cancellation/утримання кнопок без stuck key, налаштування shortcuts, локалізація помилок. Розширити наявні HTTP+TLS integration-тести на live session та багатоклієнтські сценарії. Rate limiting; розширити graceful shutdown на майбутні постійні TV-сесії (pairing вже скасовується).

### Етап 3 — зручне розгортання

Виконати підготовлені CI та container release workflows віддалено, healthcheck у Compose, pinned image digests, backup/restore, HTTPS recipe, browser sessions замість shared token, optional QR із URL (без секретів). ARM64 — лише після окремої перевірки. Cloud hosting/PWA не є передумовами.

## 10. Критерії приймання MVP на обладнанні

- [ ] На чистому Linux `docker compose up -d --build` піднімає сервер; телефон відкриває UI за IP без встановлення застосунку.
- [ ] Без token всі API недоступні; неправильний token не відкриває профілі.
- [ ] Ввімкнений ТВ знаходиться через mDNS у цільовій LAN; за блокування multicast працює manual IP.
- [ ] Правильний код зберігає профіль, хибний не зберігає, cancel/expiry дозволяють нову спробу.
- [ ] Спарювання та керування працюють через Google TV при вимкненому Sony IP Control, без Sony PSK і REST/IRCC.
- [ ] Сертифікат/приватний ключ не присутні у відповідях API/браузерному сховищі.
- [ ] D-pad, OK, Home, Back, volume/mute, power, settings, apps та текст підтверджені на моделі користувача.
- [ ] Недоступний ТВ дає зрозумілу помилку й не блокує пульт назавжди.
- [ ] Після recreate контейнера без видалення volume працює старе pairing.
- [ ] Другий телефон бачить ті самі профілі; паралельна команда не породжує неконтрольовану чергу.
- [ ] UI перевірено фізично у Safari iOS і Chrome Android; прокрутка, клавіатура, touch і portrait не перекривають керування.

Не відмічати ці пункти виконаними лише на підставі збірки, desktop-тестів чи браузерного прев'ю без телевізора.
