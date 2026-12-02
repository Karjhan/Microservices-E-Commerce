import { expect, test, type APIRequestContext, type Page } from "@playwright/test";
import { presetRange, type DateRange } from "../../src/lib/period";

const GATEWAY_URL = process.env.NEXT_PUBLIC_API_GATEWAY_URL ?? "http://localhost:8080";
const ADMIN_EMAIL = process.env.E2E_ADMIN_EMAIL ?? "admin@store.local";
const ADMIN_PASSWORD = process.env.E2E_ADMIN_PASSWORD;

const EMPTY_PERIOD: DateRange = { from: "2020-01-01", to: "2020-01-07" };

async function signIn(page: Page) {
  await page.goto("/login");
  await page.fill("#email", ADMIN_EMAIL);
  await page.fill("#password", ADMIN_PASSWORD!);
  await page.getByRole("button", { name: "Sign in", exact: true }).click();
  await page.waitForURL((url) => !url.pathname.startsWith("/login"));
}

async function adminToken(request: APIRequestContext): Promise<string> {
  const response = await request.post(`${GATEWAY_URL}/auth/login`, {
    data: { email: ADMIN_EMAIL, password: ADMIN_PASSWORD },
  });
  expect(response.ok()).toBe(true);
  return (await response.json()).accessToken as string;
}

async function api<T>(request: APIRequestContext, token: string, path: string): Promise<T> {
  const response = await request.get(`${GATEWAY_URL}${path}`, { headers: { Authorization: `Bearer ${token}` } });
  expect(response.ok(), `${path} -> ${response.status()}`).toBe(true);
  return (await response.json()) as T;
}

interface Summary {
  grossRevenue: number;
  orderCount: number;
  averageOrderValue: number;
  ordersByStatus: { status: string; count: number }[];
  previous: { grossRevenue: number; orderCount: number } | null;
}

async function openDashboard(page: Page) {
  await signIn(page);
  await page.goto("/admin/dashboard");
  await expect(page.getByRole("heading", { name: "Dashboard", exact: true })).toBeVisible();
}

async function applyCustom(page: Page, range: DateRange) {
  await page.getByRole("button", { name: "Custom", exact: true }).click();
  await page.fill("#period-from", range.from);
  await page.fill("#period-to", range.to);
  await page.getByRole("button", { name: "Apply", exact: true }).click();
}

test.describe("admin dashboard", () => {
  test.skip(!ADMIN_PASSWORD, "Set E2E_ADMIN_PASSWORD to the development admin password.");

  test("shows the figures the services report for the default period", async ({ page, request }) => {
    const token = await adminToken(request);
    const range = presetRange("30d");
    const qs = `from=${range.from}&to=${range.to}`;
    const summary = await api<Summary>(request, token, `/orders/admin/reports/summary?${qs}&compare=previous`);
    const refunds = await api<{ refundedAmount: number }>(request, token, `/payments/admin/reports/summary?${qs}`);

    await openDashboard(page);

    await expect(page.getByTestId("kpi-revenue")).toHaveAttribute("data-value", String(summary.grossRevenue));
    await expect(page.getByTestId("kpi-orders")).toHaveAttribute("data-value", String(summary.orderCount));
    await expect(page.getByTestId("kpi-average-order-value")).toHaveAttribute(
      "data-value",
      String(summary.averageOrderValue)
    );
    await expect(page.getByTestId("kpi-refunds")).toHaveAttribute("data-value", String(refunds.refundedAmount));
    await expect(page.getByTestId("kpi-revenue").getByTestId("kpi-change")).toBeVisible();

    if (summary.ordersByStatus.some((s) => s.count > 0)) {
      const total = summary.ordersByStatus.reduce((sum, s) => sum + s.count, 0);
      await expect(page.getByTestId("status-chart")).toHaveAttribute("data-total", String(total));
    }
    if (summary.orderCount > 0) {
      await expect(page.getByTestId("revenue-chart")).toBeVisible();
      await expect(page.getByTestId("best-seller-row").first()).toBeVisible();
    }
  });

  test("the best sellers can be ranked by units or by revenue", async ({ page, request }) => {
    const token = await adminToken(request);
    const range = presetRange("30d");
    const qs = `from=${range.from}&to=${range.to}`;
    const byUnits = await api<{ items: { productName: string }[] }>(
      request,
      token,
      `/orders/admin/reports/best-sellers?${qs}&sortBy=units&limit=10`
    );
    const byRevenue = await api<{ items: { productName: string }[] }>(
      request,
      token,
      `/orders/admin/reports/best-sellers?${qs}&sortBy=revenue&limit=10`
    );
    test.skip(byUnits.items.length === 0, "No sales in the last 30 days to rank.");

    await openDashboard(page);

    const units = page.getByRole("button", { name: "By units", exact: true });
    const revenue = page.getByRole("button", { name: "By revenue", exact: true });
    await expect(units).toHaveAttribute("aria-pressed", "true");
    await expect(page.getByTestId("best-seller-row").first()).toContainText(byUnits.items[0].productName);

    await revenue.click();
    await expect(revenue).toHaveAttribute("aria-pressed", "true");
    await expect(page.getByTestId("best-seller-row").first()).toContainText(byRevenue.items[0].productName);
  });

  test("switching the period updates every figure", async ({ page, request }) => {
    const token = await adminToken(request);
    const today = presetRange("today");
    const summary = await api<Summary>(
      request,
      token,
      `/orders/admin/reports/summary?from=${today.from}&to=${today.to}&compare=previous`
    );

    await openDashboard(page);
    await page.getByRole("button", { name: "Today", exact: true }).click();

    await expect(page.getByRole("button", { name: "Today", exact: true })).toHaveAttribute("aria-pressed", "true");
    await expect(page.getByTestId("period-label")).toContainText("Showing");
    await expect(page.getByTestId("kpi-revenue")).toHaveAttribute("data-value", String(summary.grossRevenue));
    await expect(page.getByTestId("kpi-orders")).toHaveAttribute("data-value", String(summary.orderCount));
  });

  test("a custom period is validated and then applied", async ({ page }) => {
    await openDashboard(page);

    await applyCustom(page, { from: "2026-03-10", to: "2026-03-01" });
    await expect(page.getByTestId("period-error")).toContainText("before");

    await applyCustom(page, { from: "2024-01-01", to: "2026-03-01" });
    await expect(page.getByTestId("period-error")).toContainText("366");

    await applyCustom(page, EMPTY_PERIOD);
    await expect(page.getByTestId("period-error")).toHaveCount(0);
    await expect(page.getByTestId("period-label")).toContainText("Jan 1, 2020");
    await expect(page.getByRole("button", { name: "Custom", exact: true })).toHaveAttribute("aria-pressed", "true");
  });

  test("a period without sales shows empty states and zero figures", async ({ page }) => {
    await openDashboard(page);
    await applyCustom(page, EMPTY_PERIOD);

    await expect(page.getByTestId("kpi-revenue")).toHaveAttribute("data-value", "0");
    await expect(page.getByTestId("kpi-orders")).toHaveAttribute("data-value", "0");
    await expect(page.getByText("No sales in this period")).toBeVisible();
    await expect(page.getByText("No orders in this period")).toBeVisible();
    await expect(page.getByText("No products sold in this period")).toBeVisible();
    await expect(page.getByTestId("revenue-chart")).toHaveCount(0);
  });

  test("the attention list counts match the services and link to the admin pages", async ({ page, request }) => {
    const token = await adminToken(request);
    const stock = async (status: string) =>
      (await api<{ totalCount: number }>(request, token, `/inventory?status=${status}&page=1&pageSize=1`)).totalCount;
    const [low, out] = [await stock("low"), await stock("out")];
    const awaiting = await api<{ count: number }>(request, token, "/orders/admin/attention?limit=1");

    await openDashboard(page);

    await expect(page.getByTestId("attention-low-stock-count")).toHaveText(String(low));
    await expect(page.getByTestId("attention-out-of-stock-count")).toHaveText(String(out));
    await expect(page.getByTestId("attention-orders-awaiting-count")).toHaveText(String(awaiting.count));
    await expect(page.getByTestId("attention-failed-payments-count")).toBeVisible();
    await expect(page.getByTestId("attention-pending-payments-count")).toBeVisible();
    await expect(page.getByTestId("attention-new-customers-count")).toBeVisible();

    await page.getByTestId("attention-low-stock").getByRole("link").click();
    await expect(page).toHaveURL(/\/admin\/inventory\?status=low$/);
    await expect(page.getByRole("button", { name: "Low stock", exact: true })).toHaveAttribute("aria-pressed", "true");
  });

  test("the failed payments link opens the payments list filtered to failed payments", async ({ page }) => {
    await openDashboard(page);

    await page.getByTestId("attention-failed-payments").getByRole("link").click();
    await expect(page).toHaveURL(/\/admin\/payments\?status=Failed$/);
    await expect(page.getByRole("combobox").first()).toContainText("Failed");
    const rows = page.locator("tbody tr");
    await expect(rows.first().or(page.getByText("No payments", { exact: false }))).toBeVisible();
    for (const row of await rows.all()) await expect(row).toContainText("Failed");
  });

  test("the orders awaiting action link opens the paid orders", async ({ page }) => {
    await openDashboard(page);

    await page.getByTestId("attention-orders-awaiting").getByRole("link").click();
    await expect(page).toHaveURL(/\/admin\/orders\?status=Paid$/);
    await expect(page.getByRole("combobox").first()).toContainText("Paid");
  });

  test("an unknown status in the link is ignored", async ({ page }) => {
    await signIn(page);
    await page.goto("/admin/inventory?status=bogus");
    await expect(page.getByRole("button", { name: "All", exact: true })).toHaveAttribute("aria-pressed", "true");
  });

  test("the cards stack on a phone and sit side by side on a desktop", async ({ page }, testInfo) => {
    await openDashboard(page);
    const boxes = await Promise.all(
      ["kpi-revenue", "kpi-orders", "kpi-average-order-value", "kpi-refunds"].map(async (id) =>
        page.getByTestId(id).boundingBox()
      )
    );
    const xs = new Set(boxes.map((b) => Math.round(b!.x)));
    if (testInfo.project.name === "phone-320") {
      expect(xs.size, "one column").toBe(1);
    } else if (testInfo.project.name === "desktop-1280") {
      expect(xs.size, "four columns").toBe(4);
    }
  });
});
