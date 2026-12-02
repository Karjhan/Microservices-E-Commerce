import { expect, test } from "@playwright/test";
import { ask, distanceFromBottom, longReply, mockChat, openChat, scrollState } from "./chat-helpers";

/** US7 scenario 2 / FR-038: follow the newest message at the bottom; stay put when the reader scrolled up. */
test.describe("assistant auto-scroll", () => {
  test("follows the newest message while the reader is at the bottom", async ({ page }) => {
    await mockChat(page, [longReply(2500), longReply(2500)], 300);
    await openChat(page);
    const list = page.getByTestId("chat-messages");

    await ask(page, "First question");
    await expect(page.getByTestId("chat-message-assistant")).toHaveCount(1);
    await expect.poll(async () => distanceFromBottom(await scrollState(list))).toBeLessThanOrEqual(2);

    await ask(page, "Second question");
    await expect(page.getByTestId("chat-message-assistant")).toHaveCount(2);
    await expect.poll(async () => distanceFromBottom(await scrollState(list))).toBeLessThanOrEqual(2);
    expect((await scrollState(list)).scrollHeight).toBeGreaterThan((await scrollState(list)).clientHeight);
  });

  test("does not jump when the reader has scrolled up", async ({ page }) => {
    await mockChat(page, [longReply(2500), longReply(2500)], 1200);
    await openChat(page);
    const list = page.getByTestId("chat-messages");

    await ask(page, "First question");
    await expect(page.getByTestId("chat-message-assistant")).toHaveCount(1);

    // The second answer is still on its way: the reader goes back up to the start of the first one.
    await ask(page, "Second question");
    await list.evaluate((el) => {
      el.scrollTop = 0;
    });
    await expect.poll(async () => (await scrollState(list)).scrollTop).toBe(0);

    await expect(page.getByTestId("chat-message-assistant")).toHaveCount(2);
    // Give a late scroll a chance to happen before checking.
    await page.waitForTimeout(300);

    const state = await scrollState(list);
    expect(state.scrollTop).toBe(0);
    expect(distanceFromBottom(state)).toBeGreaterThan(100);
  });

  test("returns to the newest message when the reader scrolls back down", async ({ page }) => {
    await mockChat(page, [longReply(2500), longReply(2500)], 600);
    await openChat(page);
    const list = page.getByTestId("chat-messages");

    await ask(page, "First question");
    await expect(page.getByTestId("chat-message-assistant")).toHaveCount(1);

    await ask(page, "Second question");
    await list.evaluate((el) => {
      el.scrollTop = 0;
    });
    await list.evaluate((el) => {
      el.scrollTop = el.scrollHeight;
    });

    await expect(page.getByTestId("chat-message-assistant")).toHaveCount(2);
    await expect.poll(async () => distanceFromBottom(await scrollState(list))).toBeLessThanOrEqual(2);
  });
});
