import { defineConfig, devices } from "@playwright/test";
import { mkdtempSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";

const testDataDirectory = mkdtempSync(join(tmpdir(), "finance-browser-"));
const database = join(testDataDirectory, "finance.db");
const apiPort = process.env.FINANCE_TEST_API_PORT || "55082";
const frontendPort = process.env.FINANCE_TEST_PORT || "53100";
const apiUrl = `http://127.0.0.1:${apiPort}`;
const external = process.env.FINANCE_TEST_URL;
const frontendUrl = external || `http://127.0.0.1:${frontendPort}`;

export default defineConfig({
  testDir: "./tests/e2e",
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 90_000,
  expect: { timeout: 15_000 },
  use: { baseURL: frontendUrl, trace: "retain-on-failure", screenshot: "only-on-failure" },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"], channel: process.env.FINANCE_TEST_BROWSER_CHANNEL || "chromium" } }],
  webServer: external ? undefined : [
    {
      command: `dotnet "../backend/Finance.Api/bin/Debug/net10.0/Finance.Api.dll" --urls ${apiUrl}`,
      url: `${apiUrl}/health`,
      reuseExistingServer: false,
      timeout: 90_000,
      env: {
        ASPNETCORE_ENVIRONMENT: "Development",
        ConnectionStrings__FinanceDb: `Data Source=${database}`,
        DataProtection__Path: join(testDataDirectory, "keys"),
      },
    },
    {
      command: `node node_modules/next/dist/bin/next dev --hostname 127.0.0.1 --port ${frontendPort}`,
      url: `${frontendUrl}/van-hanh-finance`,
      reuseExistingServer: false,
      timeout: 120_000,
      env: { FINANCE_API_ORIGIN: apiUrl },
    },
  ],
});
