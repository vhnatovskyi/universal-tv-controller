import { fileURLToPath, URL } from "node:url";
import { defineConfig } from "vitest/config";
import vue from "@vitejs/plugin-vue";
import { quasar, transformAssetUrls } from "@quasar/vite-plugin";

export default defineConfig({
  plugins: [vue({ template: { transformAssetUrls } }), quasar()],
  build: {
    outDir: fileURLToPath(new URL("../wwwroot", import.meta.url)),
    emptyOutDir: true,
  },
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      "/api": "http://localhost:8080",
      "/healthz": "http://localhost:8080",
    },
  },
  test: { environment: "node", clearMocks: true, include: ["tests/**/*.test.ts"] },
});
