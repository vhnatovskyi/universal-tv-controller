import { test, expect, type Page } from "@playwright/test";
import { fileURLToPath, URL } from "node:url";

const tvId = "00000000-0000-0000-0000-000000000001";
const root = `/tvs/${tvId}`;
const fakeToken = "qa-only-not-a-real-server-credential";
let browserErrors: string[];
test.beforeEach(({ page }) => {
  browserErrors = [];
  page.on("pageerror", (e) => browserErrors.push(e.message));
});
test.afterEach(() => {
  expect(browserErrors).toEqual([]);
});

// Only deterministic browser API doubles; never pair/control an actual LAN TV.
async function backend(page: Page, empty = false) {
  const model = {
    profiles: empty
      ? []
      : [
          {
            id: tvId,
            name: "Вітальня",
            address: "192.168.50.21",
            macAddress: null as string | null,
          },
        ],
    commands: [] as Record<string, unknown>[],
    cancelled: 0,
    cookieAuth: false,
    inviteUsed: false,
    volume: 12,
  };
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const method = request.method();
    let status = 200;
    let data: unknown = {};
    if (path === "/api/access/redeem") {
      const code = String(request.postDataJSON().code).replace(/[\s-]/g, "");
      if (!model.inviteUsed && ["12345678", "testqrsecret"].includes(code)) {
        model.cookieAuth = true;
        model.inviteUsed = true;
        data = { authenticated: true };
      } else {
        status = 400;
        data = { error: "Код недійсний або прострочений." };
      }
    } else if (
      !model.cookieAuth &&
      (!request.headers()["x-remote-token"] ||
        request.headers()["x-remote-token"] === "bad-key")
    ) {
      status = 401;
      data = { error: "Потрібен правильний ключ доступу." };
    } else if (path === "/api/access/session") data = { authenticated: true };
    else if (path === "/api/access/logout") {
      model.cookieAuth = false;
      status = 204;
    } else if (path === "/api/access/invitations") {
      model.inviteUsed = false;
      data = {
        code: "12345678",
        url: "http://192.168.50.10:8082/login#invite=testqrsecret",
        expires: new Date(Date.now() + 300000).toISOString(),
      };
    } else if (path === "/api/tvs") data = model.profiles;
    else if (path === "/api/discovery")
      data = [{ name: "BRAVIA 3", address: "192.168.50.21" }];
    else if (path === "/api/pairings")
      data = {
        id: "qa-session",
        expires: new Date(Date.now() + 120000).toISOString(),
      };
    else if (path.endsWith("/code")) {
      model.profiles = [
        {
          id: tvId,
          name: "Вітальня",
          address: "192.168.50.21",
          macAddress: null,
        },
      ];
      data = model.profiles[0];
    } else if (path.startsWith("/api/pairings/") && method === "DELETE") {
      model.cancelled++;
      status = 204;
    } else if (path.endsWith("/commands")) {
      const body = request.postDataJSON();
      model.commands.push(body);
      if (body.action === "setVolume") model.volume = body.volume;
      if (body.action === "volumeUp") model.volume++;
      if (body.action === "volumeDown") model.volume--;
      if (body.text === "Помилка") {
        status = 409;
        data = { error: "Спочатку відкрий текстове поле на телевізорі." };
      } else
        data =
          body.action === "volume"
            ? { volume: model.volume }
            : { status: "sent" };
    } else if (method === "PUT") {
      const body = request.postDataJSON();
      model.profiles[0] = {
        ...model.profiles[0]!,
        ...body,
        macAddress: body.macAddress
          ? body.macAddress.replace(/-/g, ":").toUpperCase()
          : null,
      };
      data = model.profiles[0];
    } else if (method === "DELETE") {
      model.profiles = [];
      status = 204;
    } else {
      status = 404;
      data = { error: "Not found" };
    }
    await route.fulfill({
      status,
      contentType: "application/json",
      body: status === 204 ? "" : JSON.stringify(data),
    });
  });
  return model;
}
async function login(page: Page) {
  await page.goto("/login");
  await page.getByText("Вхід адміністратора", { exact: true }).click();
  await page.getByLabel("Ключ доступу", { exact: true }).fill(fakeToken);
  await page.getByRole("button", { name: "Увійти", exact: true }).click();
  await expect(page).toHaveURL(/\/tvs$/);
}
async function remote(page: Page) {
  await page
    .getByRole("link")
    .filter({
      has: page.getByRole("heading", { name: "Вітальня", exact: true }),
    })
    .click();
  await expect(page).toHaveURL(`${page.url().split("/tvs")[0]}${root}/remote`);
  await expect(
    page.getByRole("button", { name: "Вгору", exact: true }),
  ).toBeVisible();
}

test("login validation, guarded deep link, logout and empty list", async ({
  page,
}) => {
  await backend(page, true);
  await page.goto(`${root}/remote`);
  await expect(page).toHaveURL(/\/login$/);
  await page.getByText("Вхід адміністратора", { exact: true }).click();
  await page.getByLabel("Ключ доступу", { exact: true }).fill("bad-key");
  await page.getByRole("button", { name: "Увійти", exact: true }).click();
  await expect(page.getByRole("alert")).toContainText("правильний ключ");
  await page.getByLabel("Ключ доступу", { exact: true }).fill(fakeToken);
  await page.getByRole("button", { name: "Увійти", exact: true }).click();
  await expect(
    page.getByRole("heading", { name: "Тут буде твій телевізор" }),
  ).toBeVisible();
  await page.getByRole("button", { name: "Вийти", exact: true }).click();
  await expect(page).toHaveURL(/\/login$/);
});

test("compact remote, command mapping, separate screens and reload", async ({
  page,
}) => {
  const model = await backend(page);
  await login(page);
  await remote(page);
  await expect(page.getByRole("textbox")).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Netflix", exact: true }),
  ).toHaveCount(1);
  await page.getByRole("button", { name: "Вгору", exact: true }).click();
  await expect(page.getByRole("status")).toContainText("Надіслано: Вгору");
  expect(
    model.commands.filter((command) => command.action !== "volume"),
  ).toEqual([{ action: "up" }]);
  for (const app of [
    { name: "YouTube", package: "com.google.android.youtube.tv" },
    { name: "Netflix", package: "com.netflix.ninja" },
    { name: "Київстар ТБ", package: "com.kyivstar.tv.androidtv" },
    { name: "MEGOGO", package: "com.megogo.application" },
    { name: "SWEET.TV", package: "tv.sweet.tvplayer" },
  ]) {
    await page.getByRole("button", { name: app.name, exact: true }).click();
    await expect(page.getByRole("status")).toContainText(
      `Надіслано: ${app.name}`,
    );
    expect(model.commands.at(-1)).toEqual({
      action: "launch",
      package: app.package,
    });
  }
  await page.reload();
  await expect(
    page.getByRole("button", { name: "Підтвердити", exact: true }),
  ).toBeVisible();
  for (const width of [320, 390]) {
    await page.setViewportSize({ width, height: 844 });
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    const volume = await page
      .getByRole("button", { name: "Збільшити гучність", exact: true })
      .boundingBox();
    expect(volume!.y + volume!.height).toBeLessThan(844 - 72);
  }
  await page.evaluate(() => document.fonts.ready);
  expect(
    await page.evaluate(() => document.fonts.check('24px "Material Icons"')),
  ).toBe(true);
  await expect(page.locator(".page-screen")).toHaveCSS("opacity", "1");
  await page.screenshot({
    path: fileURLToPath(
      new URL("../../../../outputs/remote-mobile.png", import.meta.url),
    ),
    fullPage: true,
    animations: "disabled",
  });
  await page.getByRole("link", { name: "Усі застосунки", exact: true }).click();
  await expect(page).toHaveURL(/\/apps$/);
  await page.getByRole("button").filter({ hasText: "Netflix" }).click();
  await expect
    .poll(() => model.commands.at(-1)?.package)
    .toBe("com.netflix.ninja");
});

test("text retains content on TV rejection and clears only after success", async ({
  page,
}) => {
  const model = await backend(page);
  await login(page);
  await page.goto(`${root}/text`);
  const input = page.getByLabel("Текст для телевізора", { exact: true });
  await input.fill("Помилка");
  await page
    .getByRole("button", { name: "Надіслати на ТВ", exact: true })
    .click();
  await expect(page.getByRole("alert")).toContainText("відкрий текстове поле");
  await expect(input).toHaveValue("Помилка");
  await input.fill("Дюна");
  await page
    .getByRole("button", { name: "Надіслати на ТВ", exact: true })
    .click();
  await expect(input).toHaveValue("");
  expect(model.commands.at(-1)).toEqual({ action: "text", text: "Дюна" });
});

test("volume presets and dedicated power screen do not share the remote canvas", async ({
  page,
}) => {
  const model = await backend(page);
  await login(page);
  await page.goto(`${root}/volume`);
  await page
    .getByRole("button", { name: "Зчитати з телевізора", exact: true })
    .click();
  await expect(page.locator(".volume-number")).toContainText("12");
  await page
    .getByRole("button", { name: "Встановити гучність 30", exact: true })
    .click();
  await expect(page.locator(".volume-number")).toContainText("30");
  expect(model.commands).toContainEqual({ action: "setVolume", volume: 30 });
  await page.goto(`${root}/power`);
  await expect(
    page.getByRole("button", { name: "Пробудити через мережу", exact: true }),
  ).toBeDisabled();
  await expect(
    page.getByRole("button", { name: "Вгору", exact: true }),
  ).toHaveCount(0);
});

test("discovery → code screen → back cancels pairing; manual input stays on its own route", async ({
  page,
}) => {
  const model = await backend(page);
  await login(page);
  await page.goto("/add");
  await page.getByRole("button").filter({ hasText: "BRAVIA 3" }).click();
  await expect(page).toHaveURL(/\/pair$/);
  await page
    .getByRole("button", { name: "Показати код на ТВ", exact: true })
    .click();
  await expect(
    page.getByLabel("Код з телевізора", { exact: true }),
  ).toBeVisible();
  await page.reload();
  await expect(page).toHaveURL(/\/pair$/);
  await expect(
    page.getByLabel("Код з телевізора", { exact: true }),
  ).toBeVisible();
  await expect(
    page.getByLabel("Код з телевізора", { exact: true }),
  ).toHaveValue("");
  await page.getByRole("link", { name: "Назад", exact: true }).click();
  await expect(page).toHaveURL(/\/add$/);
  await expect.poll(() => model.cancelled).toBe(1);
  await page.getByRole("link").filter({ hasText: "Знаєш IP-адресу?" }).click();
  await expect(page).toHaveURL(/\/add\/manual$/);
  await page.getByLabel("Назва телевізора", { exact: true }).fill("Спальня");
  await page.getByLabel("Локальна IP-адреса", { exact: true }).fill("8.8.8.8");
  await page.getByRole("button", { name: "Продовжити", exact: true }).click();
  await expect(page).toHaveURL(/\/add\/manual$/);
  await expect(
    page.getByText("Вкажи приватну IPv4-адресу", { exact: true }),
  ).toBeVisible();
});

test("profile edits, delete confirmation and responsive desktop navigation", async ({
  page,
}) => {
  const model = await backend(page);
  await login(page);
  await page.goto(`${root}/settings`);
  await page.getByLabel("Назва телевізора", { exact: true }).fill("Спальня");
  await page
    .getByLabel("MAC-адреса", { exact: true })
    .fill("02-11-22-33-44-55");
  await page
    .getByRole("button", { name: "Зберегти зміни", exact: true })
    .click();
  await expect.poll(() => model.profiles[0]?.name).toBe("Спальня");
  await expect(page.getByLabel("MAC-адреса", { exact: true })).toHaveValue(
    "02:11:22:33:44:55",
  );
  await page.setViewportSize({ width: 1440, height: 1000 });
  await expect(page.getByRole("complementary")).toBeVisible();
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
  await page
    .getByRole("button", { name: "Видалити профіль", exact: true })
    .click();
  await expect(page.getByRole("dialog")).toBeVisible();
  await page.getByRole("button", { name: "Залишити", exact: true }).click();
  expect(model.profiles).toHaveLength(1);
  await page
    .getByRole("button", { name: "Видалити профіль", exact: true })
    .click();
  await page.getByRole("button", { name: "Видалити", exact: true }).click();
  await expect(page).toHaveURL(/\/tvs$/);
  await expect(
    page.getByRole("heading", { name: "Тут буде твій телевізор" }),
  ).toBeVisible();
});

test("successful TV code pairing enters the new remote without cancelling it", async ({
  page,
}) => {
  const model = await backend(page, true);
  await login(page);
  await page.goto("/add");
  await page.getByRole("button").filter({ hasText: "BRAVIA 3" }).click();
  await page
    .getByRole("button", { name: "Показати код на ТВ", exact: true })
    .click();
  await page.getByLabel("Код з телевізора", { exact: true }).fill("ABC123");
  await page
    .getByRole("button", { name: "Спарувати телевізор", exact: true })
    .click();
  await expect(page).toHaveURL(new RegExp(`${root}/remote$`));
  await expect(
    page.getByRole("button", { name: "Вгору", exact: true }),
  ).toBeVisible();
  expect(model.cancelled).toBe(0);
});

test("iPhone 15 usable Safari viewport has one device toolbar and no remote scrolling", async ({
  page,
}) => {
  await backend(page);
  await login(page);
  await remote(page);
  await expect(page.locator(".page-screen")).toHaveCSS("opacity", "1");
  await expect(
    page.getByRole("heading", { name: "Вітальня", exact: true }),
  ).toHaveCount(1);
  await expect(
    page.getByRole("link", { name: "Домашній пульт — головна" }),
  ).toHaveCount(0);
  await expect(
    page
      .locator(".app-header")
      .getByRole("link", { name: "До моїх телевізорів", exact: true }),
  ).toBeVisible();
  await expect(
    page
      .locator(".remote-card")
      .getByRole("button", { name: "Живлення телевізора", exact: true }),
  ).toBeVisible();
  for (const size of [
    { width: 393, height: 659, top: 59, bottom: 34 },
    { width: 393, height: 724, top: 0, bottom: 34 },
    { width: 393, height: 600, top: 0, bottom: 34 },
    { width: 320, height: 600, top: 0, bottom: 0 },
  ]) {
    await page.setViewportSize({ width: size.width, height: size.height });
    await page.evaluate(({ top, bottom }) => {
      document.documentElement.style.setProperty("--app-safe-top", `${top}px`);
      document.documentElement.style.setProperty(
        "--app-safe-bottom",
        `${bottom}px`,
      );
    }, size);
    await expect
      .poll(() =>
        page.evaluate(() => ({
          horizontal: document.documentElement.scrollWidth > innerWidth,
          vertical: document.documentElement.scrollHeight > innerHeight + 1,
        })),
      )
      .toEqual({ horizontal: false, vertical: false });
    const footer = await page
      .getByRole("navigation", { name: "Керування телевізором" })
      .boundingBox();
    const lastControl = await page
      .getByRole("button", { name: "Опції ТВ", exact: true })
      .boundingBox();
    expect(lastControl!.y + lastControl!.height).toBeLessThanOrEqual(footer!.y);
    // The whole control panel sits at the bottom, not only the directional pad.
    const controlGroup = await page.locator(".remote-more").boundingBox();
    expect(
      footer!.y - controlGroup!.y - controlGroup!.height,
    ).toBeLessThanOrEqual(12);
    const card = await page.locator(".remote-card").boundingBox();
    const shortcuts = page.locator(".remote-shortcuts");
    const tiles = await shortcuts.locator(".app-shortcut").all();
    expect(tiles).toHaveLength(6);
    const boxes = await Promise.all(tiles.map((tile) => tile.boundingBox()));
    expect(boxes[0]!.y).toBe(boxes[1]!.y);
    expect(boxes[2]!.y).toBe(boxes[3]!.y);
    expect(boxes[4]!.y).toBe(boxes[5]!.y);
    expect(boxes[2]!.y).toBeGreaterThan(boxes[0]!.y);
    expect(boxes[4]!.y).toBeGreaterThan(boxes[2]!.y);
    for (let column = 0; column < 2; column++) {
      expect(boxes[column]!.x).toBe(boxes[column + 2]!.x);
      expect(boxes[column]!.x).toBe(boxes[column + 4]!.x);
    }
    for (const box of boxes) expect(box!.height).toBeGreaterThanOrEqual(44);
    const grid = await shortcuts.boundingBox();
    expect(grid!.y + grid!.height).toBeLessThanOrEqual(card!.y);
    const up = await page
      .getByRole("button", { name: "Вгору", exact: true })
      .boundingBox();
    expect(up!.y).toBeGreaterThanOrEqual(card!.y);
    expect(card!.y + card!.height).toBeLessThanOrEqual(controlGroup!.y);
    const power = await page
      .getByRole("button", { name: "Живлення телевізора", exact: true })
      .boundingBox();
    expect(power!.x + power!.width).toBeLessThanOrEqual(size.width);
    expect(
      (await page
        .getByRole("button", { name: "Вгору", exact: true })
        .boundingBox())!.height,
    ).toBeGreaterThanOrEqual(44);
  }
  await page.setViewportSize({ width: 393, height: 659 });
  await page.evaluate(() => {
    document.documentElement.style.setProperty("--app-safe-top", "59px");
    document.documentElement.style.setProperty("--app-safe-bottom", "34px");
  });
  await page.screenshot({
    path: fileURLToPath(
      new URL("../../../../outputs/iphone15-compact.png", import.meta.url),
    ),
    fullPage: true,
    animations: "disabled",
  });
});

test("manual browser code, cookie restoration and logout need no administrator key", async ({
  page,
}) => {
  const model = await backend(page);
  await page.goto("/login");
  await expect(
    page.getByLabel("Ключ доступу", { exact: true }),
  ).not.toBeVisible();
  await page.getByLabel("Код входу", { exact: true }).fill("87654321");
  await page
    .getByRole("button", { name: "Відкрити пульти", exact: true })
    .click();
  await expect(page.getByRole("alert")).toContainText("недійсний");
  await page.getByLabel("Код входу", { exact: true }).fill("1234 5678");
  await page
    .getByRole("button", { name: "Відкрити пульти", exact: true })
    .click();
  await expect(page).toHaveURL(/\/tvs$/);
  expect(model.cookieAuth).toBe(true);
  await page.evaluate(() => sessionStorage.clear());
  await page.reload();
  await expect(
    page.getByRole("heading", { name: "Вітальня", exact: true }),
  ).toBeVisible();
  await page.getByRole("button", { name: "Вийти", exact: true }).click();
  await expect(page).toHaveURL(/\/login$/);
  await page.reload();
  await expect(page).toHaveURL(/\/login$/);
});

test("camera QR link opens TV selection directly and removes its credential even on failure", async ({
  page,
}) => {
  const model = await backend(page);
  const requests: string[] = [];
  page.on("request", (request) => requests.push(request.url()));
  await page.goto("/login#invite=testqrsecret");
  await expect(page).toHaveURL(/\/tvs$/);
  await expect(
    page.getByRole("heading", { name: "Вітальня", exact: true }),
  ).toBeVisible();
  expect(model.inviteUsed).toBe(true);
  expect(
    requests
      .filter((url) => url.includes("/api/"))
      .some((url) => url.includes("testqrsecret")),
  ).toBe(false);
  await page.getByRole("button", { name: "Вийти", exact: true }).click();
  await expect(page).toHaveURL(/\/login$/);
  await page.goto("/login#invite=testqrsecret");
  await expect(page.getByRole("alert")).toContainText("недійсний");
  expect(new URL(page.url()).hash).toBe("");
});

test("connected device displays a local QR and manual code; toolbar volume is real and right aligned", async ({
  page,
}) => {
  const model = await backend(page);
  await login(page);
  await page
    .getByRole("link", { name: "Підключити телефон", exact: true })
    .click();
  await expect(
    page.getByRole("img", { name: "QR-код входу до пульта" }),
  ).toBeVisible();
  await expect(page.locator(".access-code")).toContainText("1234 5678");
  await expect(page.getByRole("img")).toHaveAttribute(
    "src",
    /^data:image\/png;base64,/,
  );
  await page.goto("/tvs");
  await remote(page);
  const volume = page.locator(".app-toolbar .toolbar-volume");
  await expect(volume).toHaveText("volume_up12");
  const position = await volume.boundingBox();
  const toolbar = await page.locator(".app-toolbar").boundingBox();
  expect(position!.x).toBeGreaterThan(toolbar!.x + toolbar!.width / 2);
  await page
    .getByRole("button", { name: "Збільшити гучність", exact: true })
    .click();
  await expect(volume).toHaveAttribute("aria-label", "Поточна гучність: 13");
  expect(model.volume).toBe(13);
  await page.route("**/api/tvs/*/commands", async (route) => {
    if (route.request().postDataJSON().action === "volume")
      await route.fulfill({
        status: 502,
        contentType: "application/json",
        body: JSON.stringify({ error: "TV unavailable" }),
      });
    else await route.fallback();
  });
  await page.reload();
  await expect(volume).toHaveAttribute(
    "aria-label",
    "Поточна гучність невідома",
  );
  await expect(volume).toContainText("—");
});

test("power shortcuts toggle once without leaving the current page and show failures", async ({
  page,
}) => {
  const model = await backend(page);
  await login(page);
  await remote(page);
  const power = page.getByRole("button", {
    name: "Живлення телевізора",
    exact: true,
  });
  await power.click();
  await expect
    .poll(() => model.commands.filter((c) => c.action === "power").length)
    .toBe(1);
  await expect(power).toBeEnabled();
  await expect(page).toHaveURL(`${root}/remote`);
  await page.goto(`${root}/apps`);
  await power.click();
  await expect
    .poll(() => model.commands.filter((c) => c.action === "power").length)
    .toBe(2);
  await expect(power).toBeEnabled();
  await expect(page).toHaveURL(`${root}/apps`);
  let release!: () => void;
  const waiting = new Promise<void>((resolve) => {
    release = resolve;
  });
  let requests = 0;
  await page.route("**/api/tvs/*/commands", async (route, request) => {
    if (request.postDataJSON().action !== "power") return route.fallback();
    requests++;
    await waiting;
    await route.fulfill({
      status: 502,
      json: { error: "ТВ не підтвердив стан живлення." },
    });
  });
  await power.click();
  await expect(power).toBeDisabled();
  expect(requests).toBe(1);
  release();
  await expect(page.getByRole("alert")).toContainText(
    "ТВ не підтвердив стан живлення.",
  );
  await expect(power).toBeEnabled();
  await expect(page).toHaveURL(`${root}/apps`);
});
