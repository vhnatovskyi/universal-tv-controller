# Вебпульт: Vue + Quasar

## Один екран — одна задача

Замість довгої сторінки з усіма елементами використовується Vue 3 + Quasar 2, TypeScript та Vue Router з browser history. На телефоні — нижня навігація всередині телевізора, на великому екрані — бічна панель. Основний пульт залишається компактним: D-pad, OK, Home/Back/Input і гучність. Додаткові дії не подовжують його екран.

| Маршрут | Призначення |
| --- | --- |
| `/login` | Ключ доступу до сервера |
| `/tvs` | Список спарованих телевізорів, вибір пристрою |
| `/add` | Пошук Google TV у мережі |
| `/add/manual` | Введення назви та приватної IPv4-адреси |
| `/pair` | Запит і підтвердження коду з екрана ТВ |
| `/tvs/:id/remote` | Основний пульт |
| `/tvs/:id/apps` | Запуск YouTube, Netflix, Київстар ТБ |
| `/tvs/:id/text` | Введення тексту клавіатурою телефона |
| `/tvs/:id/volume` | Читання рівня, точне значення та presets |
| `/tvs/:id/power` | Увімкнення, вимкнення, Wake-on-LAN |
| `/tvs/:id/settings` | Назва, IP, MAC, збереження та підтверджене видалення |

Пряме відкриття URL і reload обробляє ASP.NET SPA fallback. Невідомий API маршрут повертає JSON 404, а не HTML. Frontend auth guard лише покращує UX; справжня перевірка ключа залишається на всіх серверних `/api/*`.

## Поведінка

- Loading, порожні списки, помилки та недоступний профіль мають окремі стани.
- Збережений профіль позначається як спарований, не як гарантовано online. Гучність не вигадується до відповіді ТВ.
- Усередині пульта є одна верхня панель: повернення до телевізорів, назва пристрою та статус останньої команди. Кнопка живлення — праворуч угорі картки керування.
- На телефоні весь блок керування (D-pad, навігаційні кнопки, гучність і додаткові дії) вирівняно донизу над вкладками для доступу однією рукою. Висота враховує динамічний viewport Safari та safe areas; за нестандартно довгих помилок сторінка може природно прокручуватися, без обрізання вмісту.
- Код/сертифікат телевізора не записуються у browser storage. Там є ключ на час вкладки, вибраний ТВ та несекретні device/session/expiry дані для відновлення незавершеного pairing після reload.
- Вихід з pairing-сторінки скасовує сесію; незавершені запити перериваються при виході зі сторінки. Серверний timeout залишається резервним захистом після закриття вкладки.
- Невдале надсилання тексту не стирає введений текст. Видалення профілю потребує підтвердження.
- Шрифти іконок та всі assets постачаються в образі, без CDN. Підтримано видимий keyboard focus і `prefers-reduced-motion`.

## Структура

Frontend: `src/Web/ClientApp`. `src/pages` містить route-level SFC, `src/components` — shell/спільні компоненти, `src/composables` — скасування задач і TV-контекст, `src/stores` — session і профілі, `src/api.ts` — типізований HTTP transport. Пакети зафіксовано lockfile.

`src/Web/wwwroot` — **генерований** Vite output; його не редагують і не комітять. ASP.NET build/publish автоматично виконує npm restore/build, якщо frontend змінився, і включає готові assets у publish. MAUI проєкт не залежить від Node/Vue/Quasar.

Docker має окремий Node 24 build stage: npm ci → frontend tests → typecheck/build. .NET stage отримує готовий wwwroot і збирає лише Web + Shared. У runtime немає Node та node_modules. `SkipFrontendBuild=true` використовується лише коли assets вже підготовлено окремим stage.

Quasar потребує inline styles для layout компонентів; CSP дозволяє їх лише для styles. Scripts залишаються `self`, без `unsafe-inline`/`unsafe-eval`; шрифти іконок — `self`.

## Розробка

Потрібні Node 24 (Node 22.12+ також підтримується залежностями) та .NET SDK із кореневого global.json. MAUI workloads для Web не потрібні.

```sh
npm ci --prefix src/Web/ClientApp
npm test --prefix src/Web/ClientApp
npm run build --prefix src/Web/ClientApp
dotnet run --project src/Web/TvRemote.Web.csproj --urls http://localhost:8080
```

Ключ `TVREMOTE_ACCESS_TOKEN` та каталог `TVREMOTE_DATA` налаштовуються на backend, як у [загальній інструкції](WEB.uk.md); вони не вбудовуються у frontend bundle.

Для hot reload: backend на 8080, в іншому терміналі `npm run dev --prefix src/Web/ClientApp`. Vite відкривається на 5173 і проксіює `/api` на backend; окремий CORS не потрібен. Docker Desktop multicast-обмеження від зміни UI не зникають: на Windows для LAN discovery використовуй нативний backend, на Linux — Compose host networking.

## Перевірки

29 Vitest тестів: auth headers/expiry, network/timeout/cancellation, JSON/empty responses, IP/MAC/name validation. Playwright suite: login/guards/logout, reload вкладених маршрутів, компактний пульт, commands, apps/text/volume/power, pairing success/cancel/reload, profile edits/delete, mobile/desktop navigation. API замінено тестовими відповідями; справжні ТВ не керуються.

```sh
# Спочатку запусти ізольований runtime на localhost:18080.
# UI_TEST_URL дозволяє змінити адресу тестового сервера.
npm run test:e2e --prefix src/Web/ClientApp
```

На Windows тести використовують встановлений Edge; на Linux — Chromium (`npx playwright install --with-deps chromium` з ClientApp). CI запускає їх проти production Docker image, після завершення прибирає test container. Перевірка browser history та фізично опублікованого JS bundle також додана в .NET HTTP/TLS integration suite.
