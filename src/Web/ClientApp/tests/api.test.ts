import { beforeEach, afterEach, describe, expect, it, vi } from "vitest";
import { api, ApiError } from "../src/api";
import {
  token,
  startSession,
  selectedTv,
  selectTv,
  browserSession,
} from "../src/stores/session";

beforeEach(() => {
  vi.stubGlobal("sessionStorage", {
    getItem: vi.fn(),
    setItem: vi.fn(),
    removeItem: vi.fn(),
  });
  token.value = "";
  selectedTv.value = "";
});
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe("API transport", () => {
  it("uses the HttpOnly browser cookie without sending a fake token header", async () => {
    startSession(browserSession);
    const fetch = vi.fn().mockResolvedValue(Response.json([]));
    vi.stubGlobal("fetch", fetch);
    await api("/tvs");
    expect(fetch.mock.calls[0]![1].headers["X-Remote-Token"]).toBe("");
  });
  it("sends credentials in a header, not in the URL, and serializes commands", async () => {
    startSession("secret-test-token");
    const fetch = vi.fn().mockResolvedValue(Response.json({ status: "sent" }));
    vi.stubGlobal("fetch", fetch);
    await api("/tvs/id/commands", { method: "POST", body: { action: "up" } });
    const [url, request] = fetch.mock.calls[0]!;
    expect(url).toBe("/api/tvs/id/commands");
    expect(request.headers["X-Remote-Token"]).toBe("secret-test-token");
    expect(request.body).toBe('{"action":"up"}');
    expect(request.method).toBe("POST");
  });
  it("verifies a proposed login key without replacing the existing session", async () => {
    startSession("existing");
    const fetch = vi.fn().mockResolvedValue(Response.json([]));
    vi.stubGlobal("fetch", fetch);
    await api("/tvs", { token: "proposed" });
    expect(fetch.mock.calls[0]![1].headers["X-Remote-Token"]).toBe("proposed");
    expect(token.value).toBe("existing");
  });
  it("clears session and selection on a rejected key", async () => {
    startSession("expired");
    selectTv("old-tv");
    vi.stubGlobal(
      "fetch",
      vi
        .fn()
        .mockResolvedValue(
          Response.json({ error: "Ключ недійсний" }, { status: 401 }),
        ),
    );
    await expect(api("/tvs")).rejects.toMatchObject({
      status: 401,
      message: "Ключ недійсний",
    });
    expect(token.value).toBe("");
    expect(selectedTv.value).toBe("");
  });
  it("handles empty success and non-JSON framework errors", async () => {
    const fetch = vi
      .fn()
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(new Response("Bad gateway", { status: 502 }));
    vi.stubGlobal("fetch", fetch);
    expect(await api("/tvs/id", { method: "DELETE" })).toBeUndefined();
    await expect(api("/tvs")).rejects.toMatchObject({ status: 502 });
  });
  it("preserves a valid session when the server is unreachable", async () => {
    startSession("still-valid");
    vi.stubGlobal(
      "fetch",
      vi.fn().mockRejectedValue(new TypeError("Network failure")),
    );
    await expect(api("/tvs")).rejects.toBeInstanceOf(ApiError);
    expect(token.value).toBe("still-valid");
  });
  it("aborts a timed-out fetch rather than leaving the UI busy forever", async () => {
    vi.useFakeTimers();
    vi.stubGlobal(
      "fetch",
      vi.fn(
        (_url, init: RequestInit) =>
          new Promise((_resolve, reject) => {
            init.signal!.addEventListener("abort", () =>
              reject(new DOMException("Aborted", "AbortError")),
            );
          }),
      ),
    );
    const result = expect(
      api("/discovery", { timeoutMs: 100 }),
    ).rejects.toMatchObject({ status: 504 });
    await vi.advanceTimersByTimeAsync(101);
    await result;
  });
  it("propagates page-leave cancellation to the request", async () => {
    const controller = new AbortController();
    vi.stubGlobal(
      "fetch",
      vi.fn(
        (_url, init: RequestInit) =>
          new Promise((_resolve, reject) => {
            init.signal!.addEventListener("abort", () =>
              reject(new DOMException("Aborted", "AbortError")),
            );
          }),
      ),
    );
    const result = expect(
      api("/discovery", { signal: controller.signal }),
    ).rejects.toMatchObject({ name: "AbortError" });
    controller.abort();
    await result;
  });
});
