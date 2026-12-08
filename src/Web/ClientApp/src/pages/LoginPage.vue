<script setup lang="ts">
import { ref, watch } from "vue";
import { useRouter, useRoute } from "vue-router";
import { api } from "../api";
import { startSession, browserSession } from "../stores/session";
import { televisions, profilesLoaded } from "../stores/televisions";
import { useTask } from "../composables/useTask";
import type { Tv } from "../types";
import TaskError from "../components/TaskError.vue";

const input = ref("");
const code = ref("");
const router = useRouter();
const route = useRoute();
const { pending, error, run } = useTask();
function redeem(value = code.value) {
  void run(async (signal) => {
    await api("/access/redeem", {
      method: "POST",
      body: { code: value },
      signal,
    });
    startSession(browserSession);
    code.value = "";
    await router.replace("/tvs");
  });
}
watch(
  () => route.hash,
  async (hash) => {
    const invite = new URLSearchParams(hash.slice(1)).get("invite");
    if (!invite) return;
    // Remove the credential before redemption, including on errors/reload.
    await router.replace({ path: "/login", hash: "" });
    redeem(invite);
  },
  { immediate: true },
);
function login() {
  void run(async (signal) => {
    const secret = input.value.trim();
    const profiles = await api<Tv[]>("/tvs", { token: secret, signal });
    startSession(secret);
    televisions.value = profiles;
    profilesLoaded.value = true;
    input.value = "";
    await router.replace("/tvs");
  });
}
</script>
<template>
  <q-page class="login-page">
    <div class="login-story">
      <p class="eyebrow">МЕНШЕ ЗАЙВОГО. БІЛЬШЕ ЗРУЧНОСТІ.</p>
      <h1>Твій телевізор.<br /><span>Твій простір.</span></h1>
      <p>
        Зручний пульт, який уже в тебе в руках.<br />Просто відкрий браузер — і
        влаштовуйся зручніше.
      </p>
      <div class="signal-art" aria-hidden="true">
        <div class="signal-orbit orbit-one" />
        <div class="signal-orbit orbit-two" />
        <div class="signal-tv">
          <svg
            width="52"
            height="38"
            viewBox="0 0 52 38"
            fill="none"
            aria-hidden="true"
          >
            <rect
              x="4"
              y="3"
              width="44"
              height="27"
              rx="5"
              stroke="currentColor"
              stroke-width="2"
            />
            <path
              d="M19 35h14M26 30v5"
              stroke="currentColor"
              stroke-width="2"
              stroke-linecap="round"
            /></svg
          ><span>HOME, CONNECTED.</span>
        </div>
        <span class="signal-dot" />
      </div>
      <div class="story-features">
        <span><q-icon name="wifi" /> У домашній мережі</span
        ><span><q-icon name="download_done" /> Без встановлення</span>
      </div>
    </div>
    <q-card flat class="surface login-card"
      ><span class="step-badge"><q-icon name="vpn_key" /></span>
      <h2>Ласкаво додому</h2>
      <p class="muted">
        Відскануй QR звичайною камерою або введи код із підключеного пристрою.
      </p>
      <TaskError :message="error" />
      <q-form @submit="redeem()" class="form-stack">
        <q-input
          v-model="code"
          outlined
          label="Код входу"
          inputmode="numeric"
          autocomplete="one-time-code"
          maxlength="11"
          :disable="pending"
          autofocus
          :rules="[
            (v) =>
              /^\d{8}$/.test(String(v).replace(/[\s-]/g, '')) ||
              'Введи 8 цифр коду',
          ]"
          hide-bottom-space
        />
        <q-btn
          type="submit"
          unelevated
          color="primary"
          text-color="dark"
          no-caps
          label="Відкрити пульти"
          icon-right="arrow_forward"
          :loading="pending"
          class="full-width primary-action"
        />
      </q-form>
      <div class="small-note">
        <q-icon name="qr_code_scanner" /><span
          >QR одразу відкриє вибір пульта. Цей браузер запам’ятаємо на 30 днів.
          Перший код є в журналі запуску сервера.</span
        >
      </div>
      <q-expansion-item label="Вхід адміністратора" class="admin-login">
        <q-form @submit="login" class="form-stack"
          ><q-input
            v-model="input"
            outlined
            label="Ключ доступу"
            type="password"
            autocomplete="current-password"
            :disable="pending"
            :rules="[(v) => !!String(v).trim() || 'Введи ключ доступу']"
            hide-bottom-space /><q-btn
            type="submit"
            unelevated
            color="primary"
            text-color="dark"
            no-caps
            size="lg"
            label="Увійти"
            icon-right="arrow_forward"
            :loading="pending"
            class="full-width primary-action"
        /></q-form> </q-expansion-item
    ></q-card>
  </q-page>
</template>
