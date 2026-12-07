<script setup lang="ts">
import { computed, onMounted, provide } from "vue";
import { useRoute } from "vue-router";
import { televisions, loadTelevisions } from "../stores/televisions";
import { selectTv } from "../stores/session";
import { useTask } from "../composables/useTask";
import TaskError from "./TaskError.vue";

const route = useRoute();
const tv = computed(() =>
  televisions.value.find((item) => item.id === route.params.id),
);
const task = useTask();
provide("television", tv);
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
