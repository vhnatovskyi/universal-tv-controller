<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted } from "vue";
import { onBeforeRouteLeave, useRouter } from "vue-router";
import { api } from "../api";
import type { Pairing, Tv } from "../types";
import {
  pairingDevice,
  pairingSession,
  cancelPendingPairing,
  loadTelevisions,
} from "../stores/televisions";
import { selectTv } from "../stores/session";
import { useTask } from "../composables/useTask";
import { tvNameRule } from "../validation";
import PageHeading from "../components/PageHeading.vue";
import TaskError from "../components/TaskError.vue";
const device = pairingDevice.value!;
const name = ref(device.name);
const code = ref("");
const session = pairingSession;
const now = ref(Date.now());
const seconds = computed(() =>
  session.value
    ? Math.max(
        0,
        Math.ceil((Date.parse(session.value.expires) - now.value) / 1000),
      )
    : 0,
);
const { pending, error, run } = useTask();
const router = useRouter();
let timer: ReturnType<typeof setInterval>;
onMounted(() => {
  timer = setInterval(() => {
    now.value = Date.now();
  }, 1000);
});
onUnmounted(() => clearInterval(timer));
async function cancelSession() {
  code.value = "";
  await cancelPendingPairing();
}
onBeforeRouteLeave(cancelSession);
function begin() {
  void run(async (signal) => {
    await cancelSession();
    session.value = await api<Pairing>("/pairings", {
      method: "POST",
      body: { name: name.value, address: device.address },
      signal,
    });
    now.value = Date.now();
  });
}
function complete() {
  void run(async (signal) => {
    try {
      const tv = await api<Tv>(`/pairings/${session.value!.id}/code`, {
        method: "POST",
        body: { code: code.value.trim() },
        signal,
      });
      session.value = null;
      pairingDevice.value = null;
      selectTv(tv.id);
      await loadTelevisions(signal);
      await router.replace(`/tvs/${tv.id}/remote`);
    } catch (e) {
      await cancelSession();
      throw e;
    }
  });
}
</script>
<template>
  <q-page class="page-screen narrow-screen"
    ><PageHeading
      title="З’єднаємося з ТВ"
      subtitle="Одне підтвердження — і пульт завжди поруч."
      eyebrow="СПАРЮВАННЯ GOOGLE TV"
      back="/add"
    />
    <div class="selected-device">
      <span class="device-icon"><q-icon name="tv" size="25px" /></span>
      <div>
        <strong>{{ device.name }}</strong>
        <p class="address">{{ device.address }}</p>
      </div>
      <q-icon name="verified_user" color="primary" size="22px" />
    </div>
    <TaskError :message="error" />
    <q-card flat class="surface form-card pairing-card">
      <template v-if="!session"
        ><span class="step-badge"><q-icon name="link" /></span>
        <h2>Дозволь новий пульт</h2>
        <p class="muted">
          Після натискання на телевізорі з’явиться шестисимвольний код.
        </p>
        <q-form class="form-stack" @submit="begin"
          ><q-input
            v-model="name"
            outlined
            label="Назва для цього телевізора"
            maxlength="80"
            :disable="pending"
            :rules="[tvNameRule]" /><q-btn
            type="submit"
            color="primary"
            text-color="dark"
            unelevated
            no-caps
            label="Показати код на ТВ"
            icon-right="arrow_forward"
            :loading="pending"
            class="primary-action full-width" /></q-form
      ></template>
      <template v-else-if="seconds > 0"
        ><span class="step-badge"><q-icon name="password" /></span>
        <h2>Подивись на екран ТВ</h2>
        <p class="muted">Введи всі шість символів коду.</p>
        <q-form class="form-stack" @submit="complete"
          ><q-input
            v-model="code"
            outlined
            label="Код з телевізора"
            class="pair-code"
            maxlength="6"
            autocomplete="off"
            autocapitalize="characters"
            spellcheck="false"
            :disable="pending"
            :rules="[
              (v) =>
                /^[a-f\d]{6}$/i.test(String(v).trim()) ||
                'Потрібні 6 символів: 0–9 або A–F',
            ]" />
          <div class="pair-timer">
            <q-icon name="schedule" /> Залишилося {{ seconds }} с
          </div>
          <q-btn
            type="submit"
            color="primary"
            text-color="dark"
            unelevated
            no-caps
            label="Спарувати телевізор"
            :loading="pending"
            class="primary-action full-width" /></q-form
        ><q-btn
          flat
          no-caps
          label="Скасувати"
          class="muted full-width q-mt-sm"
          :disable="pending"
          @click="cancelSession"
      /></template>
      <template v-else
        ><span class="step-badge"><q-icon name="schedule" /></span>
        <h2>Код уже прострочений</h2>
        <p class="muted">Нічого страшного. Покажемо новий код на телевізорі.</p>
        <q-btn
          color="primary"
          text-color="dark"
          unelevated
          no-caps
          label="Спробувати знову"
          :loading="pending"
          class="primary-action full-width"
          @click="begin"
      /></template>
    </q-card>
    <p class="footnote">
      <q-icon name="shield" /> Сертифікат спарювання зберігається лише на твоєму
      сервері.
    </p>
  </q-page>
</template>
