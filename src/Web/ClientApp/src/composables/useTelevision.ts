import { inject, type ComputedRef } from "vue";
import type { Tv, Command, CommandResult } from "../types";
import { api } from "../api";

export function useTelevision() {
  const context = inject<ComputedRef<Tv | undefined>>("television");
  if (!context) throw new Error("Television context required");
  const tv = context;
  async function send(command: Command, signal?: AbortSignal) {
    if (!tv.value) throw new Error("Профіль телевізора не знайдено.");
    return api<CommandResult>(`/tvs/${tv.value.id}/commands`, {
      method: "POST",
      body: command,
      signal,
    });
  }
  return { tv, send };
}
