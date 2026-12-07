import { defineConfig } from "@playwright/test";
import { fileURLToPath, URL } from "node:url";

export default defineConfig({
  testDir: "./e2e",
  outputDir: fileURLToPath(
    new URL("../../../outputs/ui-e2e/", import.meta.url),
  ),
  workers: 1,
  retries: 0,
  reporter: "list",
  use: {
    baseURL: process.env.UI_TEST_URL ?? "http://127.0.0.1:18080",
    viewport: { width: 390, height: 844 },
    channel:
      process.env.PLAYWRIGHT_CHANNEL ||
      (process.platform === "win32" ? "msedge" : undefined),
    screenshot: "only-on-failure",
  },
});
