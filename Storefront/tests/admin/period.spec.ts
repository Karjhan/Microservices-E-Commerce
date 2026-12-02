import { expect, test } from "@playwright/test";
import { formatPercent, percentChange } from "../../src/lib/dashboard";
import {
  addDays,
  daysInRange,
  isValidDay,
  presetRange,
  previousRange,
  todayInStoreZone,
  validateRange,
} from "../../src/lib/period";

test.describe("dashboard period helpers", () => {
  test("today follows the store time zone, not UTC", () => {
    const instant = new Date("2026-07-01T22:30:00Z");
    expect(todayInStoreZone(instant, "Europe/Bucharest")).toBe("2026-07-02");
    expect(todayInStoreZone(instant, "UTC")).toBe("2026-07-01");
  });

  test("presets cover whole days ending today", () => {
    const now = new Date("2026-03-10T09:00:00Z");
    expect(presetRange("today", now, "Europe/Bucharest")).toEqual({ from: "2026-03-10", to: "2026-03-10" });
    expect(presetRange("7d", now, "Europe/Bucharest")).toEqual({ from: "2026-03-04", to: "2026-03-10" });
    expect(presetRange("30d", now, "Europe/Bucharest")).toEqual({ from: "2026-02-09", to: "2026-03-10" });
  });

  test("day arithmetic crosses month, year and leap-day boundaries", () => {
    expect(addDays("2026-03-01", -1)).toBe("2026-02-28");
    expect(addDays("2028-03-01", -1)).toBe("2028-02-29");
    expect(addDays("2026-12-31", 1)).toBe("2027-01-01");
    expect(daysInRange({ from: "2026-03-04", to: "2026-03-10" })).toBe(7);
    expect(daysInRange({ from: "2026-03-10", to: "2026-03-10" })).toBe(1);
  });

  test("the previous period is the same length, ending the day before", () => {
    expect(previousRange({ from: "2026-03-04", to: "2026-03-10" })).toEqual({ from: "2026-02-25", to: "2026-03-03" });
    expect(previousRange({ from: "2026-03-10", to: "2026-03-10" })).toEqual({ from: "2026-03-09", to: "2026-03-09" });
  });

  test("custom ranges are validated", () => {
    expect(validateRange({ from: "2026-03-01", to: "2026-03-31" })).toBeNull();
    expect(validateRange({ from: "2026-03-01", to: "2026-03-01" })).toBeNull();
    expect(validateRange({ from: "", to: "2026-03-01" })).toMatch(/both/i);
    expect(validateRange({ from: "2026-03-01", to: "" })).toMatch(/both/i);
    expect(validateRange({ from: "2026-02-30", to: "2026-03-01" })).toMatch(/valid/i);
    expect(validateRange({ from: "2026-03-05", to: "2026-03-01" })).toMatch(/before/i);
    expect(validateRange({ from: "2026-01-01", to: addDays("2026-01-01", 365) })).toBeNull();
    expect(validateRange({ from: "2026-01-01", to: addDays("2026-01-01", 366) })).toMatch(/366/);
  });

  test("only real calendar days are accepted", () => {
    expect(isValidDay("2026-02-28")).toBe(true);
    expect(isValidDay("2028-02-29")).toBe(true);
    expect(isValidDay("2026-02-29")).toBe(false);
    expect(isValidDay("2026-13-01")).toBe(false);
    expect(isValidDay("26-01-01")).toBe(false);
    expect(isValidDay("")).toBe(false);
  });
});

test.describe("dashboard comparison helpers", () => {
  test("percent change is relative to the previous value", () => {
    expect(percentChange(150, 100)).toBe(50);
    expect(percentChange(50, 100)).toBe(-50);
    expect(percentChange(100, 100)).toBe(0);
  });

  test("nothing to compare to gives no percentage instead of infinity", () => {
    expect(percentChange(10, 0)).toBeNull();
    expect(percentChange(0, 0)).toBeNull();
  });

  test("percentages are shown with a sign and one decimal", () => {
    expect(formatPercent(12.345)).toBe("+12.3%");
    expect(formatPercent(-7.5)).toBe("-7.5%");
    expect(formatPercent(0)).toBe("0.0%");
  });
});
