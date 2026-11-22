import { defineConfig } from "@playwright/test";
import { fileURLToPath } from "node:url";

export default defineConfig({
  testDir: ".",
  globalSetup: fileURLToPath(new URL("./forward-to-host.mjs", import.meta.url)),
  outputDir: "../../TestResults/visual",
  snapshotPathTemplate: "{testDir}/reference/{arg}{ext}",
  forbidOnly: !!process.env.CI,
  updateSnapshots: "none",
  use: {
    // localhost: adresa la care Keycloak trimite înapoi după intrare (docker/keycloak/logistics-realm.json)
    baseURL: process.env.LOGISTICS_VISUAL_URL ?? "http://localhost:5319",
    browserName: "chromium",
    trace: "retain-on-failure",
    viewport: { width: 1200, height: 720 },
    deviceScaleFactor: 1,
    locale: "ro-RO",
    timezoneId: "Europe/Bucharest",
  },
  expect: {
    toHaveScreenshot: {
      stylePath: fileURLToPath(new URL("./stable-screenshot.css", import.meta.url)),
      threshold: 0.1,
      maxDiffPixelRatio: 0.001,
    },
  },
});
