import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { mkdtemp } from "node:fs/promises";
import { tmpdir } from "node:os";
import { dirname, join, resolve } from "node:path";

const [financeArg, wmsArg] = process.argv.slice(2);
if (!financeArg || !wmsArg) throw new Error("Pass paths to the built Finance API and WMS API DLLs.");
const root = await mkdtemp(join(tmpdir(), "commercial-planning-"));
const financeUrl = "http://127.0.0.1:65480", wmsUrl = "http://127.0.0.1:65418";
const processes = new Set();
let checks = 0;
let logs = "";

async function start(dllArg, base, path, expected, env) {
  const dll = resolve(dllArg);
  const child = spawn("dotnet", [dll, "--urls", base], {
    cwd: dirname(dll), windowsHide: true, stdio: ["ignore", "pipe", "pipe"],
    env: { ...process.env, ASPNETCORE_ENVIRONMENT: "Development", DOTNET_ENVIRONMENT: "Development", ...env },
  });
  processes.add(child);
  child.on("error", error => { logs += error.message; });
  for (const stream of [child.stdout, child.stderr]) stream.on("data", chunk => { logs = (logs + chunk).slice(-8000); });
  const limit = Date.now() + 35000;
  while (Date.now() < limit && child.exitCode === null && child.pid) {
    const response = await fetch(base + path, { signal: AbortSignal.timeout(1000) }).catch(() => null);
    if (response?.status === expected) return child;
    await new Promise(resolve => setTimeout(resolve, 200));
  }
  throw new Error(`API did not start at ${base}.`);
}

async function stop(child) {
  if (child.pid && child.exitCode === null) {
    const exited = once(child, "exit");
    child.kill();
    await exited.catch(() => {});
  }
  processes.delete(child);
}

async function request(base, path, { method = "GET", body, cookie, csrf, status = 200 } = {}) {
  const result = await fetch(base + path, {
    method, signal: AbortSignal.timeout(10000),
    headers: {
      "X-Finance-Client": "web", ...(body ? { "Content-Type": "application/json" } : {}),
      ...(cookie ? { Cookie: cookie } : {}), ...(csrf ? { "X-CSRF-TOKEN": csrf } : {}),
    }, body: body ? JSON.stringify(body) : undefined,
  });
  const value = await result.text();
  assert.equal(result.status, status, `${method} ${path}: ${value.slice(0, 600)}`);
  checks++;
  return { data: value && JSON.parse(value), cookies: result.headers.getSetCookie().map(value => value.split(";")[0]).join("; ") };
}

const login = async username => (await request(financeUrl, "/api/auth/login", {
  method: "POST", body: { username, password: "FinanceDemo!2026" },
})).cookies;
async function loginWarehouse() {
  const csrf = await request(wmsUrl, "/api/wms/auth/csrf");
  const session = await request(wmsUrl, "/api/wms/auth/login", {
    method: "POST", body: { username: "operator", password: "WmsDemo!2026" },
    cookie: csrf.cookies, csrf: csrf.data.requestToken,
  });
  const cookie = [csrf.cookies, session.cookies].filter(Boolean).join("; ");
  const authenticated = await request(wmsUrl, "/api/wms/auth/csrf", { cookie });
  return { cookie, csrf: authenticated.data.requestToken };
}
const financeEnv = { ConnectionStrings__FinanceDb: "Data Source=" + join(root, "finance.sqlite") };
const cash = "/api/finance/planning/cash";
const daily = "/api/finance/planning/daily";
const scope = { shopCode: "TIKTOK-HCM", currency: "VND" };
const query = "?shopCode=TIKTOK-HCM&currency=VND";
const month = "2026-12-01";
const cashDoc = {
  ...scope, version: 0, weekStart: "2026-12-07", openingBalance: 1000, minimumBalance: 500,
  entries: [
    { date: "2026-12-07", direction: "In", amount: 100, description: "Payout" },
    { date: "2026-12-13", direction: "Out", amount: 700, description: "Supplier" },
    { date: "2026-12-14", direction: "In", amount: 200, description: "COD" },
    { date: "2027-03-08", direction: "Out", amount: 900, description: "Beyond week 13" },
  ],
};

try {
  const finance = await start(financeArg, financeUrl, "/api/auth/me", 401, financeEnv);
  await request(financeUrl, cash + query, { status: 401 });
  const maker = await login("maker");
  const checker = await login("checker");
  const initial = await request(financeUrl, cash + query, { cookie: maker });
  assert.equal(initial.data.version, 0);
  await request(financeUrl, cash + "?shopCode=SHOPEE-HCM&currency=VND", { cookie: maker, status: 403 });
  await request(financeUrl, cash, { method: "PUT", body: cashDoc, cookie: checker, status: 403 });
  await request(financeUrl, cash, { method: "PUT", body: { ...cashDoc, weekStart: "2026-12-06" }, cookie: maker, status: 400 });
  const forecast = (await request(financeUrl, cash, { method: "PUT", body: cashDoc, cookie: maker })).data;
  assert.equal(forecast.version, 1);
  assert.equal(forecast.report.length, 13);
  assert.deepEqual(forecast.report[0], {
    start: "2026-12-07", end: "2026-12-13", openingBalance: 1000, inflow: 100, outflow: 700, closingBalance: 400, belowMinimum: true,
  });
  assert.equal(forecast.report[1].closingBalance, 600);
  assert.equal(forecast.report[12].closingBalance, 600);
  await request(financeUrl, cash, { method: "PUT", body: cashDoc, cookie: maker, status: 409 });
  const dailyDoc = {
    ...scope, month, version: 0, rows: [
      { date: month, orders: 1, units: 2, revenue: 100000, paymentFees: 10000, adSpend: 20000, cogs: 40000, refunds: 5000, operatingCost: 5000 },
      { date: "2026-12-02", orders: 3, units: 4, revenue: 300000, paymentFees: 15000, adSpend: 30000, cogs: 100000, refunds: 0, operatingCost: 0 },
    ],
  };
  await request(financeUrl, daily, { method: "PUT", body: { ...dailyDoc, rows: [dailyDoc.rows[0], dailyDoc.rows[0]] }, cookie: maker, status: 400 });
  await request(financeUrl, daily, { method: "PUT", body: { ...dailyDoc, rows: [{ ...dailyDoc.rows[0], revenue: 1.25 }] }, cookie: maker, status: 400 });
  const profit = (await request(financeUrl, daily, { method: "PUT", body: dailyDoc, cookie: maker })).data.report;
  assert.equal(profit.days.length, 31);
  assert.equal(profit.days[0].totals.profit, 20000);
  assert.equal(profit.days[2].totals, null);
  assert.equal(profit.total.orders, 4);
  assert.equal(profit.total.aov, 100000);
  assert.equal(profit.total.cpa, 12500);
  assert.equal(profit.total.roas, 8);
  assert.equal(profit.total.profit, 175000);
  await stop(finance);
  await start(financeArg, financeUrl, "/api/auth/me", 401, financeEnv);
  const reloaded = await login("maker");
  const saved = await request(financeUrl, cash + query, { cookie: reloaded });
  const savedDaily = await request(financeUrl, daily + query + "&month=" + month, { cookie: reloaded });
  assert.equal(saved.data.version, 1);
  assert.equal(savedDaily.data.report.total.profit, 175000);
  const usd = await request(financeUrl, cash + "?shopCode=TIKTOK-HCM&currency=USD", { cookie: reloaded });
  assert.equal(usd.data.version, 0);

  await start(wmsArg, wmsUrl, "/health", 200, {
    ConnectionStrings__WmsDb: "Data Source=" + join(root, "wms.sqlite"),
    WmsSecurity__DataProtectionPath: join(root, "wms-keys"),
  });
  const warehouse = await loginWarehouse();
  const inventoryUrl = "/api/wms/inventory";
  const planUrl = "/api/wms/replenishments/plan";
  const requestsUrl = "/api/wms/replenishments";
  const before = (await request(wmsUrl, inventoryUrl, warehouse)).data;
  const existing = (await request(wmsUrl, requestsUrl, warehouse)).data;
  const input = { sku: "NXS-EAR-001", location: "A-01-02", averageDailyDemand: 30, leadDays: 4,
    safetyStock: 9, confirmedIncoming: 0, coverageDays: 2, minimumOrder: 80, packSize: 12 };
  const suggest = (body, status = 200) => request(wmsUrl, planUrl, { ...warehouse, method: "POST", body, status });
  const plan = (await suggest(input)).data;
  assert.equal(plan.inventoryPosition, 116);
  assert.equal(plan.reorderPoint, 129);
  assert.equal(plan.targetPosition, 189);
  assert.equal(plan.suggestedQuantity, 84);
  assert.equal((await suggest({ ...input, confirmedIncoming: 30 })).data.suggestedQuantity, 0);
  await suggest({ ...input, packSize: 0 }, 400);
  await suggest({ ...input, location: "missing" }, 400);
  assert.deepEqual((await request(wmsUrl, inventoryUrl, warehouse)).data, before);
  assert.deepEqual((await request(wmsUrl, requestsUrl, warehouse)).data, existing);
  const draft = (await request(wmsUrl, requestsUrl, { ...warehouse, method: "POST", status: 200,
    body: { sku: input.sku, location: input.location, quantity: plan.suggestedQuantity } })).data;
  assert.equal(draft.status, "Draft");
  assert.deepEqual((await request(wmsUrl, inventoryUrl, warehouse)).data, before);
  console.log(`Finance + WMS commercial planning passed: ${checks} HTTP checks using isolated data.`);
} catch (error) {
  console.error(logs);
  throw error;
} finally {
  await Promise.all([...processes].map(stop));
}
