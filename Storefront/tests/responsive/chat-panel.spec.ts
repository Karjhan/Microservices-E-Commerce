import { expect, test } from "@playwright/test";
import { ask, longReply, mockChat, openChat, scrollState } from "./chat-helpers";

/**
 * US7 / SC-007: a very long assistant reply must not resize the panel; only the message list scrolls, and the
 * header and input stay in place. Runs at every viewport project (320, 768 and 1280 px).
 */
test.describe("assistant panel", () => {
  test("keeps its size and scrolls inside when a 5,000 character reply arrives", async ({ page }) => {
    await mockChat(page, [longReply(5000)]);
    await openChat(page);

    const panel = page.getByTestId("chat-panel");
    const list = page.getByTestId("chat-messages");
    const before = await panel.boundingBox();
    expect(before).not.toBeNull();

    await ask(page, "Tell me everything about organizers");
    const reply = page.getByTestId("chat-message-assistant");
    await expect(reply).toBeVisible();
    await expect(reply).toContainText("sturdy PLA organizer");

    const after = await panel.boundingBox();
    expect(after!.height).toBeCloseTo(before!.height, 0);
    expect(after!.width).toBeCloseTo(before!.width, 0);

    const state = await scrollState(list);
    expect(state.scrollHeight).toBeGreaterThan(state.clientHeight);
    expect(state.scrollWidth).toBeLessThanOrEqual(state.clientWidth);

    // The header and the input are still on screen and inside the panel.
    const viewport = page.viewportSize()!;
    const input = page.getByRole("textbox", { name: "Message", exact: true });
    await expect(page.getByRole("heading", { name: "Shopping Assistant" })).toBeInViewport();
    await expect(input).toBeInViewport();
    await expect(page.getByRole("button", { name: "Send message" })).toBeInViewport();
    const inputBox = (await input.boundingBox())!;
    expect(inputBox.y + inputBox.height).toBeLessThanOrEqual(viewport.height);
    expect(after!.x).toBeGreaterThanOrEqual(0);
    expect(after!.x + after!.width).toBeLessThanOrEqual(viewport.width);
  });

  test("wraps a very long unbroken word or link inside the bubble", async ({ page }) => {
    const link = `https://example.com/${"very-long-path-segment-".repeat(30)}end`;
    await mockChat(page, [`Look at ${link} and ${"A".repeat(400)}`]);
    await openChat(page);

    const panel = page.getByTestId("chat-panel");
    const before = (await panel.boundingBox())!;
    await ask(page, "Where can I read more?");
    const bubble = page.getByTestId("chat-message-assistant");
    await expect(bubble).toBeVisible();

    const after = (await panel.boundingBox())!;
    expect(after.width).toBeCloseTo(before.width, 0);

    const bubbleBox = (await bubble.boundingBox())!;
    expect(bubbleBox.x + bubbleBox.width).toBeLessThanOrEqual(after.x + after.width + 1);

    const state = await scrollState(page.getByTestId("chat-messages"));
    expect(state.scrollWidth).toBeLessThanOrEqual(state.clientWidth);
  });

  test("scrolls a code block inside the bubble instead of widening it", async ({ page }) => {
    const code = `const longLine = "${"x".repeat(300)}";`;
    await mockChat(page, [`Try this:\n\`\`\`js\n${code}\n\`\`\`\nThat is all.`]);
    await openChat(page);

    await ask(page, "Show me some code");
    const block = page.getByTestId("chat-message-assistant").locator("pre");
    await expect(block).toBeVisible();

    const overflow = await block.evaluate((el) => ({ scrollWidth: el.scrollWidth, clientWidth: el.clientWidth }));
    expect(overflow.scrollWidth).toBeGreaterThan(overflow.clientWidth);

    const panelBox = (await page.getByTestId("chat-panel").boundingBox())!;
    const blockBox = (await block.boundingBox())!;
    expect(blockBox.x + blockBox.width).toBeLessThanOrEqual(panelBox.x + panelBox.width);

    const state = await scrollState(page.getByTestId("chat-messages"));
    expect(state.scrollWidth).toBeLessThanOrEqual(state.clientWidth);
  });

  test("keeps the input above the phone keyboard", async ({ page }) => {
    // Browsers report the keyboard through the visual viewport; this stands in for one (US7 scenario 5).
    await page.addInitScript(() => {
      const listeners: Record<string, Array<() => void>> = { resize: [], scroll: [] };
      const fake = {
        height: window.innerHeight,
        offsetTop: 0,
        addEventListener: (type: string, fn: () => void) => (listeners[type] ??= []).push(fn),
        removeEventListener: (type: string, fn: () => void) => {
          listeners[type] = (listeners[type] ?? []).filter((f) => f !== fn);
        },
      };
      Object.defineProperty(window, "visualViewport", { value: fake, configurable: true });
      (window as unknown as { __openKeyboard: (px: number) => void }).__openKeyboard = (px: number) => {
        fake.height = window.innerHeight - px;
        listeners.resize.forEach((fn) => fn());
      };
    });
    await openChat(page);

    const keyboard = 260;
    await page.evaluate((px) => (window as unknown as { __openKeyboard: (n: number) => void }).__openKeyboard(px), keyboard);

    const visibleBottom = page.viewportSize()!.height - keyboard;
    const input = (await page.getByRole("textbox", { name: "Message", exact: true }).boundingBox())!;
    const send = (await page.getByRole("button", { name: "Send message" }).boundingBox())!;
    const panel = (await page.getByTestId("chat-panel").boundingBox())!;

    expect(input.y + input.height).toBeLessThanOrEqual(visibleBottom);
    expect(send.y + send.height).toBeLessThanOrEqual(visibleBottom);
    expect(panel.y).toBeGreaterThanOrEqual(0);
  });
});
