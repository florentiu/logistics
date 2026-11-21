import { defineConfig } from "@playwright/test";
import { fileURLToPath } from "node:url";

export default defineConfig({
  testDir: ".",
  outputDir: "../../TestResults/visual",
  snapshotPathTemplate: "{testDir}/reference/{arg}{ext}",
  forbidOnly: !!process.env.CI,
  updateSnapshots: "none",
  use: {
    baseURL: process.env.LOGISTICS_VISUAL_URL ?? "http://127.0.0.1:5319",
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
