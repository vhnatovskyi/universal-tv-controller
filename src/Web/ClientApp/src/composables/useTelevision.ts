import { inject, type ComputedRef } from "vue";
import type { Tv, Command, CommandResult } from "../types";
import { api } from "../api";
import {
  deviceFeedback,
  currentVolume,
  volumeRevision,
} from "../stores/televisions";

export function useTelevision(television?: ComputedRef<Tv | undefined>) {
  const context =
    television ?? inject<ComputedRef<Tv | undefined>>("television");
  if (!context) throw new Error("Television context required");
  const tv = context;
  async function send(command: Command, signal?: AbortSignal, label?: string) {
    if (!tv.value) throw new Error("Профіль телевізора не знайдено.");
    const id = tv.value.id;
    deviceFeedback.value[id] = {
      text: "Надсилаємо команду…",
      pending: true,
      failed: false,
    };
    try {
      const result = await api<CommandResult>(`/tvs/${id}/commands`, {
        method: "POST",
        body: command,
        signal,
      });
      const text =
        result.volume !== undefined
          ? `Гучність: ${result.volume}`
          : label
            ? `Надіслано: ${label}`
            : "Команду виконано";
      deviceFeedback.value[id] = { text, pending: false, failed: false };
      if (result.volume !== undefined) currentVolume.value[id] = result.volume;
      if (
        ["volumeUp", "volumeDown", "mute", "setVolume"].includes(command.action)
      ) {
        currentVolume.value[id] = null;
        volumeRevision.value[id] = (volumeRevision.value[id] ?? 0) + 1;
      }
      return result;
    } catch (error) {
      deviceFeedback.value[id] = {
        text: signal?.aborted ? "Дію перервано" : "Дію не виконано",
        pending: false,
        failed: !signal?.aborted,
      };
      throw error;
    }
  }
  return { tv, send };
}
