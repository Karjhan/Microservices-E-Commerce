import { expect, test, type Page } from "@playwright/test";
import { mockPostJson } from "./chat-helpers";

const GATEWAY_URL = process.env.NEXT_PUBLIC_API_GATEWAY_URL ?? "http://localhost:8080";
const ADMIN_EMAIL = process.env.E2E_ADMIN_EMAIL ?? "admin@store.local";
const ADMIN_PASSWORD = process.env.E2E_ADMIN_PASSWORD;

const SHOP_ROUTES = ["/", "/products", "/search", "/cart", "/login", "/register"];
const ACCOUNT_ROUTES = ["/orders", "/profile", "/documents", "/notifications", "/cart", "/checkout"];

const CART = {
  items: [
    {
      productId: "00000000-0000-0000-0000-000000000001",
      productName: "Articulated dragon with an extremely long product name that keeps going and going",
      slug: "dragon",
      price: 1234.5,
      currency: "EUR",
      quantity: 3,
      imageUrl: null,
      material: "PLA",
    },
    {
      productId: "00000000-0000-0000-0000-000000000002",
      productName: "Unbroken".repeat(20),
      slug: "unbroken",
      price: 9.99,
      currency: "EUR",
      quantity: 1,
      imageUrl: null,
      material: null,
    },
  ],
  updatedAt: new Date().toISOString(),
};
const ADMIN_ROUTES = [
  "/admin/dashboard",
  "/admin/products",
  "/admin/products/new",
  "/admin/brands",
  "/admin/filament-types",
  "/admin/categories",
  "/admin/inventory",
  "/admin/orders",
  "/admin/payments",
  "/admin/audit",
];

async function signIn(page: Page, email: string, password: string) {
  await page.goto("/login");
  await page.fill("#email", email);
  await page.fill("#password", password);
  await page.getByRole("button", { name: "Sign in", exact: true }).click();
  await page.waitForURL((url) => !url.pathname.startsWith("/login"));
}

interface Overflow {
  scrollWidth: number;
  clientWidth: number;
  culprits: string[];
}

async function measure(page: Page): Promise<Overflow> {
  return page.evaluate(() => {
    const root = document.documentElement;
    const limit = root.clientWidth;
    const wide = Array.from(document.body.querySelectorAll<HTMLElement>("*"))
      .map((el) => ({ el, right: el.getBoundingClientRect().right }))
      .filter(({ el, right }) => right > limit + 1 && getComputedStyle(el).position !== "fixed")
      .sort((a, b) => b.right - a.right)
      .slice(0, 4)
      .map(({ el, right }) => {
        const testId = el.getAttribute("data-testid");
        const classes = (el.getAttribute("class") ?? "").split(/\s+/).slice(0, 4).join(".");
        return `${el.tagName.toLowerCase()}${testId ? `[${testId}]` : ""}${classes ? `.${classes}` : ""} right=${Math.round(right)}`;
      });
    return { scrollWidth: Math.max(root.scrollWidth, document.body.scrollWidth), clientWidth: limit, culprits: wide };
  });
}

async function open(page: Page, path: string) {
  await page.goto(path, { waitUntil: "load" });
  await page.waitForLoadState("networkidle", { timeout: 10_000 }).catch(() => undefined);
  await page.waitForTimeout(300);
}

async function checkRoutes(page: Page, routes: string[]) {
  const failures: string[] = [];
  for (const path of routes) {
    await open(page, path);
    const stayedOnRoute = new URL(page.url()).pathname === path.split("?")[0];
    if (!stayedOnRoute) {
      failures.push(`${path}: redirected to ${new URL(page.url()).pathname}`);
      continue;
    }
    const result = await measure(page);
    if (result.scrollWidth > result.clientWidth) {
      failures.push(`${path}: scrollWidth ${result.scrollWidth} > clientWidth ${result.clientWidth}; ${result.culprits.join(" | ")}`);
    }
  }
  expect(failures, failures.join("\n")).toEqual([]);
}

async function firstDetailRoute(page: Page, listPath: string, prefix: string): Promise<string | null> {
  await open(page, listPath);
  const link = page.locator(`a[href^="${prefix}"]:not([href$="/new"])`).first();
  if ((await link.count()) === 0) return null;
  const href = await link.getAttribute("href");
  return href && href !== prefix ? href : null;
}

test.describe("no page-level horizontal scroll", () => {
  test("storefront pages", async ({ page }) => {
    test.setTimeout(120_000);
    const routes = [...SHOP_ROUTES];
    const product = await firstDetailRoute(page, "/products", "/products/");
    if (product) routes.push(product);
    await checkRoutes(page, routes);
  });

  test("search results with very long names", async ({ page }) => {
    test.setTimeout(60_000);
    const result = (name: string, n: number) => ({
      product_id: `00000000-0000-0000-0000-00000000000${n}`,
      name,
      slug: `result-${n}`,
      score: 0.9,
      vector_score: 0.9,
      graph_score: 0.9,
      rerank_score: 0.9,
      metadata: {},
    });
    await mockPostJson(page, "**/graphrag/api/search", {
      results: [
        result("Articulated dragon with an extremely long product name that keeps going and going and going", 1),
        result("Unbroken".repeat(25), 2),
      ],
      total_candidates: 2,
      intent: "test",
      answer: null,
    });

    await open(page, "/search");
    await page.getByPlaceholder("Search for 3D prints...").fill("dragon");
    await page.getByRole("button", { name: "Search", exact: true }).click();
    await expect(page.getByText("Unbroken".repeat(25))).toBeVisible();

    const result1 = await measure(page);
    expect(result1.scrollWidth, result1.culprits.join(" | ")).toBeLessThanOrEqual(result1.clientWidth);
  });

  test("account pages", async ({ page, request }) => {
    test.setTimeout(120_000);
    const email = `e2e-responsive-${Date.now()}-${Math.floor(Math.random() * 1e6)}@example.com`;
    const password = "Customer-Pass-1234";
    const registered = await request.post(`${GATEWAY_URL}/auth/register`, { data: { email, password } });
    test.skip(!registered.ok(), `Could not register a customer through ${GATEWAY_URL}; is the gateway running?`);

    await page.addInitScript((cart) => localStorage.setItem("storefront-cart", JSON.stringify(cart)), CART);
    await signIn(page, email, password);
    await checkRoutes(page, ACCOUNT_ROUTES);
  });

  test.describe("administrator", () => {
    test.skip(!ADMIN_PASSWORD, "Set E2E_ADMIN_PASSWORD to the development admin password.");

    test("admin pages", async ({ page }) => {
      test.setTimeout(240_000);
      await signIn(page, ADMIN_EMAIL, ADMIN_PASSWORD!);

      const routes = [...ADMIN_ROUTES];
      const product = await firstDetailRoute(page, "/admin/products", "/admin/products/");
      if (product) routes.push(product);
      const order = await firstDetailRoute(page, "/admin/orders", "/admin/orders/");
      if (order) routes.push(order);
      await checkRoutes(page, routes);
    });
  });
});
