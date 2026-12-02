import { expect, test, type Page } from "@playwright/test";

const ADMIN_EMAIL = process.env.E2E_ADMIN_EMAIL ?? "admin@store.local";
const ADMIN_PASSWORD = process.env.E2E_ADMIN_PASSWORD;

interface IngestedEvent {
  type: string;
  occurredAt: string;
  sessionKey: string;
  path?: string;
  query?: string;
  resultCount?: number;
}

interface Capture {
  events: IngestedEvent[];
  requests: { headers: Record<string, string> }[];
}

const CORS_HEADERS = { "access-control-allow-origin": "*", "access-control-allow-headers": "*" };

function captureIngest(page: Page): Capture {
  const capture: Capture = { events: [], requests: [] };

  page.on("request", async (request) => {
    if (request.method() !== "POST" || !request.url().endsWith("/analytics/events")) return;
    capture.events.push(...(JSON.parse(request.postData() ?? "{}").events ?? []));
    const headers = await request.allHeaders().catch(() => request.headers());
    capture.requests.push({ headers });
  });

  return capture;
}
async function flush(page: Page) {
  await page.evaluate(() => window.dispatchEvent(new Event("pagehide")));
}

async function flushUntil(page: Page, condition: () => boolean) {
  await expect
    .poll(async () => {
      await flush(page);
      return condition();
    }, { timeout: 30_000 })
    .toBe(true);
}

async function signInAsAdmin(page: Page) {
  await page.goto("/login");
  await page.fill("#email", ADMIN_EMAIL);
  await page.fill("#password", ADMIN_PASSWORD!);
  await page.getByRole("button", { name: "Sign in", exact: true }).click();
  await page.waitForURL((url) => !url.pathname.startsWith("/login"));
}

test.describe("storefront tracking", () => {
  test("a visitor's page views are sent with the query string and fragment removed", async ({ page }) => {
    const capture = captureIngest(page);

    await page.goto("/products?material=pla&page=2#results");
    await expect(page.getByRole("heading", { level: 1 }).first()).toBeVisible();

    await flushUntil(page, () => capture.events.length > 0);
    const view = capture.events.find((event) => event.type === "page_view");
    expect(view?.path).toBe("/products");
    expect(JSON.stringify(capture.events)).not.toContain("material");
    expect(JSON.stringify(capture.events)).not.toContain("results");
  });

  test("repeat views in one tab share a single session key", async ({ page }) => {
    const capture = captureIngest(page);

    await page.goto("/");
    await page.goto("/products");
    await page.goto("/search");

    await flushUntil(page, () => capture.events.some((e) => e.path === "/search"));
    expect(capture.events.filter((e) => e.type === "page_view").length).toBeGreaterThanOrEqual(1);
    const keys = new Set(capture.events.map((event) => event.sessionKey));
    expect(keys.size).toBe(1);
    const [key] = [...keys];
    expect(key.length).toBeGreaterThanOrEqual(16);
    expect(key.length).toBeLessThanOrEqual(64);
  });

  test("a different tab gets a different session key", async ({ context }) => {
    const first = await context.newPage();
    const second = await context.newPage();
    const firstCapture = captureIngest(first);
    const secondCapture = captureIngest(second);

    await first.goto("/products");
    await second.goto("/products");

    await flushUntil(first, () => firstCapture.events.length > 0);
    await flushUntil(second, () => secondCapture.events.length > 0);
    expect(firstCapture.events[0].sessionKey).not.toBe(secondCapture.events[0].sessionKey);
  });

  test("events carry no credentials, cookies or identity", async ({ page }) => {
    const capture = captureIngest(page);

    await page.goto("/products");

    await flushUntil(page, () => capture.requests.length > 0);
    for (const request of capture.requests) {
      expect(request.headers["authorization"]).toBeUndefined();
      expect(request.headers["cookie"]).toBeUndefined();
    }
    for (const event of capture.events) {
      expect(Object.keys(event).every((key) => ["type", "occurredAt", "sessionKey", "path", "query", "resultCount"].includes(key))).toBe(true);
    }
  });

  test("a search is sent as a normalized query with its result count", async ({ page }) => {
    const capture = captureIngest(page);
    await page.route("**/graphrag/api/search", async (route) => {
      if (route.request().method() === "OPTIONS") {
        await route.fulfill({ status: 204, headers: CORS_HEADERS });
        return;
      }
      await route.fulfill({
        status: 200,
        headers: CORS_HEADERS,
        contentType: "application/json",
        body: JSON.stringify({ results: [], total_candidates: 0, intent: "search", answer: null }),
      });
    });

    await page.goto("/search");
    await page.getByPlaceholder("Search for 3D prints...").fill("  PLA   Tough ");
    await page.getByRole("button", { name: "Search", exact: true }).click();
    await expect(page.getByText("No results found")).toBeVisible();

    await flushUntil(page, () => capture.events.some((event) => event.type === "search"));
    const search = capture.events.find((event) => event.type === "search");
    expect(search?.query).toBe("pla tough");
    expect(search?.resultCount).toBe(0);
    expect(capture.events.some((event) => event.type === "page_view" && event.path === "/search")).toBe(true);
  });
  for (const outcome of ["server error", "network failure"] as const) {
    test(`a failed ingest (${outcome}) does not affect page rendering`, async ({ page }) => {
      const errors: string[] = [];
      page.on("pageerror", (error) => errors.push(error.message));

      await page.route("**/analytics/events", (route) =>
        outcome === "server error"
          ? route.fulfill({ status: 500, headers: CORS_HEADERS })
          : route.abort("failed")
      );

      await page.goto("/products");
      await flush(page);
      await page.goto("/");
      await flush(page);

      await expect(page.locator("main")).toBeVisible();
      await expect(page.getByRole("link", { name: /products/i }).first()).toBeVisible();
      await page.getByRole("link", { name: /products/i }).first().click();
      await expect(page).toHaveURL(/\/products/);
      expect(errors).toEqual([]);
    });
  }

  test.describe("signed-in administrator", () => {
    test.skip(!ADMIN_PASSWORD, "Set E2E_ADMIN_PASSWORD to the development admin password.");

    test("sends no events while browsing the store", async ({ page }) => {
      const capture = captureIngest(page);

      await signInAsAdmin(page);
      await page.goto("/");
      await page.goto("/products");
      await page.goto("/search");
      await flush(page);
      await page.waitForTimeout(1500);

      expect(capture.requests).toHaveLength(0);
      expect(capture.events).toHaveLength(0);
    });
  });
});