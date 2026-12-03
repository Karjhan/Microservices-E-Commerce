import type { Locator, Page } from "@playwright/test";

const CORS = {
  "access-control-allow-origin": "*",
  "access-control-allow-headers": "*",
  "access-control-allow-methods": "POST, OPTIONS",
};

export async function mockChat(page: Page, replies: string[], delayMs = 0) {
  let asked = 0;
  await page.route("**/graphrag/api/chat", async (route) => {
    if (route.request().method() === "OPTIONS") {
      await route.fulfill({ status: 204, headers: CORS });
      return;
    }
    const answer = replies[Math.min(asked, replies.length - 1)];
    asked += 1;
    if (delayMs > 0) await new Promise((resolve) => setTimeout(resolve, delayMs));
    await route.fulfill({
      status: 200,
      headers: { ...CORS, "content-type": "application/json" },
      body: JSON.stringify({ answer, sources: [], intent: "test" }),
    });
  });
}

export async function mockPostJson(page: Page, urlGlob: string, body: unknown) {
  await page.route(urlGlob, async (route) => {
    if (route.request().method() === "OPTIONS") {
      await route.fulfill({ status: 204, headers: CORS });
      return;
    }
    await route.fulfill({
      status: 200,
      headers: { ...CORS, "content-type": "application/json" },
      body: JSON.stringify(body),
    });
  });
}

export function longReply(length = 5000): string {
  const sentence = "The sturdy PLA organizer prints in about four hours and needs no supports. ";
  return sentence.repeat(Math.ceil(length / sentence.length)).slice(0, length);
}

export async function openChat(page: Page) {
  await page.goto("/");
  await page.getByRole("button", { name: "Open chat" }).click();
  await page.getByTestId("chat-panel").waitFor();
}

export async function ask(page: Page, text: string) {
  await page.getByRole("textbox", { name: "Message", exact: true }).fill(text);
  await page.getByRole("button", { name: "Send message" }).click();
}

export interface ScrollState {
  scrollTop: number;
  scrollHeight: number;
  clientHeight: number;
  scrollWidth: number;
  clientWidth: number;
}

export async function scrollState(list: Locator): Promise<ScrollState> {
  return list.evaluate((el) => ({
    scrollTop: el.scrollTop,
    scrollHeight: el.scrollHeight,
    clientHeight: el.clientHeight,
    scrollWidth: el.scrollWidth,
    clientWidth: el.clientWidth,
  }));
}

export function distanceFromBottom(state: ScrollState): number {
  return state.scrollHeight - state.scrollTop - state.clientHeight;
}
