import { token, endSession, browserSession } from "./stores/session";

export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status: number,
  ) {
    super(message);
    this.name = "ApiError";
  }
}
interface Options {
  method?: string;
  body?: unknown;
  signal?: AbortSignal;
  token?: string;
  timeoutMs?: number;
}

export async function api<T>(path: string, options: Options = {}): Promise<T> {
  const controller = new AbortController();
  let timedOut = false;
  const abort = () => controller.abort();
  if (options.signal?.aborted) abort();
  else options.signal?.addEventListener("abort", abort, { once: true });
  const timer = setTimeout(() => {
    timedOut = true;
    controller.abort();
  }, options.timeoutMs ?? 40000);
  try {
    const response = await fetch(`/api${path}`, {
      method: options.method ?? "GET",
      signal: controller.signal,
      headers: {
        "X-Remote-Token":
          (options.token ?? token.value) === browserSession
            ? ""
            : (options.token ?? token.value),
        ...(options.body !== undefined
          ? { "Content-Type": "application/json" }
          : {}),
      },
      body:
        options.body !== undefined ? JSON.stringify(options.body) : undefined,
    });
    const text = await response.text();
    let data: unknown = undefined;
    try {
      data = text ? JSON.parse(text) : undefined;
    } catch {
      /* Framework errors may not be JSON. */
    }
    if (!response.ok) {
      if (response.status === 401) endSession();
      const message =
        data &&
        typeof data === "object" &&
        "error" in data &&
        typeof data.error === "string"
          ? data.error
          : `Не вдалося виконати дію (${response.status}).`;
      throw new ApiError(message, response.status);
    }
    return data as T;
  } catch (error) {
    if (timedOut)
      throw new ApiError(
        "Сервер не відповів вчасно. Перевір мережу та спробуй ще раз.",
        504,
      );
    if (error instanceof TypeError)
      throw new ApiError(
        "Немає зв’язку із сервером. Перевір Wi-Fi та підключення.",
        0,
      );
    throw error;
  } finally {
    clearTimeout(timer);
    options.signal?.removeEventListener("abort", abort);
  }
}
