import { describe, it, expect } from "vitest";
import { isPrivateIpv4, isMacAddress, tvNameRule } from "../src/validation";

describe("LAN profile input", () => {
  it.each(["10.0.0.1", "172.16.0.1", "172.31.255.254", "192.168.4.21"])(
    "accepts private IPv4 %s",
    (value) => expect(isPrivateIpv4(value)).toBe(true),
  );
  it.each([
    "127.0.0.1",
    "8.8.8.8",
    "172.32.0.1",
    "172.15.1.1",
    "169.254.1.1",
    "localhost",
    "::1",
    "192.168.1.256",
    "10.010.0.1",
    "192.168.1",
  ])("rejects non-private or ambiguous address %s", (value) =>
    expect(isPrivateIpv4(value)).toBe(false),
  );
  it.each(["", "02:11:22:33:44:55", "02-11-22-33-44-55"])(
    "allows optional unicast MAC %s",
    (value) => expect(isMacAddress(value)).toBe(true),
  );
  it.each([
    "invalid",
    "00:00:00:00:00:00",
    "FF:FF:FF:FF:FF:FF",
    "01:11:22:33:44:55",
  ])("rejects invalid MAC %s", (value) =>
    expect(isMacAddress(value)).toBe(false),
  );
  it("does not accept whitespace-only names", () => {
    expect(tvNameRule("  ")).not.toBe(true);
    expect(tvNameRule(" Вітальня ")).toBe(true);
    expect(tvNameRule("x".repeat(81))).not.toBe(true);
  });
});
