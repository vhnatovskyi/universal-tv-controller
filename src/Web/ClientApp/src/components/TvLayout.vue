<script setup lang="ts">
import { computed, onMounted, onUnmounted, provide, watch } from "vue";
import { useRoute } from "vue-router";
import { televisions, loadTelevisions } from "../stores/televisions";
import { selectTv } from "../stores/session";
import { useTask } from "../composables/useTask";
import TaskError from "./TaskError.vue";
import { api } from "../api";
import {
  currentVolume,
  volumeRevision,
  deviceFeedback,
} from "../stores/televisions";
import type { CommandResult } from "../types";

const route = useRoute();
const tv = computed(() =>
  televisions.value.find((item) => item.id === route.params.id),
);
const task = useTask();
provide("television", tv);
let volumeRequest: AbortController | undefined;
async function refreshVolume() {
  const id = tv.value?.id;
  if (
    !id ||
    document.hidden ||
    deviceFeedback.value[id]?.pending ||
    volumeRequest
  )
    return;
  const controller = new AbortController();
  volumeRequest = controller;
  try {
    const result = await api<CommandResult>(`/tvs/${id}/commands`, {
      method: "POST",
      body: { action: "volume" },
      signal: controller.signal,
      timeoutMs: 8000,
    });
    if (!controller.signal.aborted)
      currentVolume.value[id] = result.volume ?? null;
  } catch {
    if (!controller.signal.aborted) currentVolume.value[id] = null;
  } finally {
    if (volumeRequest === controller) volumeRequest = undefined;
  }
}
watch(
  () => [tv.value?.id, volumeRevision.value[tv.value?.id ?? ""]],
  () => {
    volumeRequest?.abort();
    volumeRequest = undefined;
    void refreshVolume();
  },
  { immediate: true },
);
const volumeTimer = setInterval(() => {
  void refreshVolume();
}, 15000);
const onVisible = () => {
  if (!document.hidden) void refreshVolume();
};
document.addEventListener("visibilitychange", onVisible);
onUnmounted(() => {
  clearInterval(volumeTimer);
  volumeRequest?.abort();
  document.removeEventListener("visibilitychange", onVisible);
});
onMounted(() =>
  task.run(async (signal) => {
    await loadTelevisions(signal);
    if (tv.value) selectTv(tv.value.id);
  }),
);
</script>
<template>
  <div class="tv-route">
    <div v-if="task.pending.value && !tv" class="loading-state" role="status">
      <q-spinner-dots color="primary" size="42px" />
      <p>Завантажуємо телевізор…</p>
    </div>
    <TaskError :message="task.error.value" />
    <router-view v-if="tv" v-slot="{ Component }"
      ><component :is="Component" :key="route.path"
    /></router-view>
    <div v-else-if="!task.pending.value" class="empty-state">
      <q-icon name="tv_off" size="48px" />
      <h1>Телевізор недоступний</h1>
      <p>Профіль видалено або його ще не додали.</p>
      <q-btn
        to="/tvs"
        color="primary"
        text-color="dark"
        unelevated
        no-caps
        label="До моїх телевізорів"
      />
    </div>
  </div>
</template>
