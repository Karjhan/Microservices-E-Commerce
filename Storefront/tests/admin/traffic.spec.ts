import { expect, test, type APIRequestContext, type Page } from "@playwright/test";
import { presetRange, type DateRange } from "../../src/lib/period";

const GATEWAY_URL = process.env.NEXT_PUBLIC_API_GATEWAY_URL ?? "http://localhost:8080";
const ADMIN_EMAIL = process.env.E2E_ADMIN_EMAIL ?? "admin@store.local";
const ADMIN_PASSWORD = process.env.E2E_ADMIN_PASSWORD;

const EMPTY_PERIOD: DateRange = { from: "2020-01-01", to: "2020-01-07" };
const BROWSER_AGENT =
  "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

interface TrafficSummary {
  visits: number;
  uniqueVisitors: number;
  pageViews: number;
  previous: { visits: number; uniqueVisitors: number; pageViews: number } | null;
}

async function adminToken(request: APIRequestContext): Promise<string> {
  const response = await request.post(`${GATEWAY_URL}/auth/login`, {
    data: { email: ADMIN_EMAIL, password: ADMIN_PASSWORD },
  });
  expect(response.ok()).toBe(true);
  return (await response.json()).accessToken as string;
}

async function summaryOf(request: APIRequestContext, token: string, range: DateRange): Promise<TrafficSummary> {
  const response = await request.get(
    `${GATEWAY_URL}/analytics/admin/traffic/summary?from=${range.from}&to=${range.to}&compare=previous`,
    { headers: { Authorization: `Bearer ${token}` } }
  );
  expect(response.ok()).toBe(true);
  return (await response.json()) as TrafficSummary;
}

async function openTraffic(page: Page) {
  await page.goto("/login");
  await page.fill("#email", ADMIN_EMAIL);
  await page.fill("#password", ADMIN_PASSWORD!);
  await page.getByRole("button", { name: "Sign in", exact: true }).click();
  await page.waitForURL((url) => !url.pathname.startsWith("/login"));
  await page.goto("/admin/traffic");
  await expect(page.getByRole("heading", { name: "Traffic", exact: true })).toBeVisible();
}

async function applyCustom(page: Page, range: DateRange) {
  await page.getByRole("button", { name: "Custom", exact: true }).click();
  await page.fill("#period-from", range.from);
  await page.fill("#period-to", range.to);
  await page.getByRole("button", { name: "Apply", exact: true }).click();
}

test.describe("admin traffic dashboard", () => {
  test.skip(!ADMIN_PASSWORD, "Set E2E_ADMIN_PASSWORD to the development admin password.");

  test("shows the figures the analytics service reports for the default period", async ({ page, request }) => {
    const token = await adminToken(request);
    const summary = await summaryOf(request, token, presetRange("30d"));

    await openTraffic(page);

    await expect(page.getByTestId("kpi-visits")).toHaveAttribute("data-value", String(summary.visits));
    await expect(page.getByTestId("kpi-unique-visitors")).toHaveAttribute("data-value", String(summary.uniqueVisitors));
    await expect(page.getByTestId("kpi-page-views")).toHaveAttribute("data-value", String(summary.pageViews));
    await expect(page.getByTestId("kpi-visits").getByTestId("kpi-change")).toBeVisible();
    if (summary.visits > 0) {
      await expect(page.getByTestId("traffic-chart")).toHaveAttribute("data-visits", String(summary.visits));
      await expect(page.getByTestId("traffic-chart")).toHaveAttribute("data-page-views", String(summary.pageViews));
    }
  });

  test("explains that unique visitors are counted per day and that collection is best-effort", async ({ page }) => {
    await openTraffic(page);

    await expect(page.getByTestId("traffic-notes")).toContainText("per day");
    await expect(page.getByTestId("traffic-notes")).toContainText("best-effort");
  });

  test("a period without traffic shows empty states and zero figures", async ({ page }) => {
    await openTraffic(page);
    await applyCustom(page, EMPTY_PERIOD);

    await expect(page.getByTestId("kpi-visits")).toHaveAttribute("data-value", "0");
    await expect(page.getByTestId("kpi-page-views")).toHaveAttribute("data-value", "0");
    await expect(page.getByText("No visits in this period")).toBeVisible();
    await expect(page.getByText("No product views in this period")).toBeVisible();
    await expect(page.getByText("No searches in this period")).toBeVisible();
    await expect(page.getByTestId("traffic-chart")).toHaveCount(0);
  });

  test("switching the period updates the figures", async ({ page, request }) => {
    const token = await adminToken(request);
    const summary = await summaryOf(request, token, presetRange("7d"));

    await openTraffic(page);
    await page.getByRole("button", { name: "Last 7 days", exact: true }).click();

    await expect(page.getByRole("button", { name: "Last 7 days", exact: true })).toHaveAttribute("aria-pressed", "true");
    await expect(page.getByTestId("kpi-page-views")).toHaveAttribute("data-value", String(summary.pageViews));
  });

  test("the top products list matches the analytics service", async ({ page, request }) => {
    const token = await adminToken(request);
    const range = presetRange("30d");
    const response = await request.get(
      `${GATEWAY_URL}/analytics/admin/traffic/top-products?from=${range.from}&to=${range.to}&limit=10`,
      { headers: { Authorization: `Bearer ${token}` } }
    );
    const top = (await response.json()) as { items: { productId: string; views: number }[] };
    test.skip(top.items.length === 0, "No product views in the last 30 days.");

    await openTraffic(page);

    await expect(page.getByTestId("top-product-row")).toHaveCount(top.items.length);
    await expect(page.getByTestId("top-product-views").first()).toHaveText(top.items[0].views.toLocaleString("en-US"));
  });

  test("the staff navigation links to the traffic page", async ({ page }) => {
    await openTraffic(page);
    await page.goto("/admin/dashboard");

    const collapsed = (page.viewportSize()?.width ?? 1280) < 768;
    if (collapsed) {
      await page.getByTestId("staff-nav-trigger").click();
      await page.getByTestId("staff-nav-menu").getByRole("menuitem", { name: "Traffic", exact: true }).click();
    } else {
      await page.getByTestId("staff-nav").getByRole("link", { name: "Traffic", exact: true }).click();
    }

    await expect(page).toHaveURL(/\/admin\/traffic$/);
  });
});

test.describe("traffic collection reaches the dashboard", () => {
  test.skip(!ADMIN_PASSWORD, "Set E2E_ADMIN_PASSWORD to the development admin password.");
  test.use({ userAgent: BROWSER_AGENT });

  test("a visitor's page views are counted and a bot's are not", async ({ page, request, browser }) => {
    test.setTimeout(60_000);
    const token = await adminToken(request);
    const range = presetRange("today");
    const before = await summaryOf(request, token, range);

    await page.goto("/products");
    await expect(page.locator("main")).toBeVisible();

    await expect
      .poll(
        async () => {
          await page.evaluate(() => window.dispatchEvent(new Event("pagehide")));
          return (await summaryOf(request, token, range)).pageViews;
        },
        { timeout: 30_000 }
      )
      .toBeGreaterThan(before.pageViews);

    const afterVisitor = await summaryOf(request, token, range);
    const botContext = await browser.newContext({ userAgent: "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)" });
    const botPage = await botContext.newPage();
    await botPage.goto("/products");
    await expect(botPage.locator("main")).toBeVisible();
    await botPage.evaluate(() => window.dispatchEvent(new Event("pagehide")));
    await botPage.waitForTimeout(3000);
    await botContext.close();

    const afterBot = await summaryOf(request, token, range);
    expect(afterBot.pageViews).toBe(afterVisitor.pageViews);
  });
});