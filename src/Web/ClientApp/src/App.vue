<script setup lang="ts">
import { computed, watch } from "vue";
import { useRoute, useRouter } from "vue-router";
import { token, endSession, selectedTv } from "./stores/session";
import { api } from "./api";
import { useTelevision } from "./composables/useTelevision";
import { useTask } from "./composables/useTask";
import TaskError from "./components/TaskError.vue";
import {
  clearTelevisions,
  clearPairing,
  televisions,
  deviceFeedback,
  currentVolume,
} from "./stores/televisions";

const route = useRoute();
const router = useRouter();
const isLogin = computed(() => route.path === "/login");
const tvId = computed(() =>
  typeof route.params.id === "string" ? route.params.id : "",
);
const activeTv = computed(() =>
  televisions.value.find((tv) => tv.id === tvId.value),
);
const feedback = computed(() => deviceFeedback.value[tvId.value]);
const { send } = useTelevision(activeTv);
const { pending: powerPending, error: powerError, run: runPower } = useTask();
function togglePower() {
  void runPower((signal) =>
    send({ action: "power" }, signal, "Живлення телевізора"),
  );
}
const tabs = [
  { path: "remote", icon: "gamepad", label: "Пульт" },
  { path: "apps", icon: "apps", label: "Застосунки" },
  { path: "text", icon: "keyboard", label: "Текст" },
  { path: "settings", icon: "tune", label: "Профіль" },
];
async function logout() {
  try {
    await api("/access/logout", { method: "POST" });
  } finally {
    endSession();
  }
}
watch(token, (value) => {
  if (!value) {
    clearTelevisions();
    clearPairing();
    void router.replace("/login");
  }
});
</script>

<template>
  <q-layout view="lHh Lpr lFf" class="app-layout">
    <q-header class="app-header">
      <q-toolbar class="app-toolbar">
        <template v-if="tvId && token">
          <q-btn
            to="/tvs"
            flat
            round
            icon="arrow_back"
            aria-label="До моїх телевізорів"
            class="device-back"
          />
          <div class="toolbar-device">
            <h1>{{ activeTv?.name ?? "Телевізор" }}</h1>
            <p
              role="status"
              :class="[
                'toolbar-status',
                { pending: feedback?.pending, failed: feedback?.failed },
              ]"
            >
              <span />{{
                feedback?.text ??
                (activeTv ? "Спаровано · Google TV" : "Завантажуємо…")
              }}
            </p>
          </div>
          <q-btn
            v-if="!route.path.endsWith('/remote')"
            round
            flat
            icon="power_settings_new"
            aria-label="Живлення телевізора"
            class="power-shortcut"
            :loading="powerPending"
            :disable="!activeTv || !!feedback?.pending"
            @click="togglePower"
          />
          <q-btn
            :to="`/tvs/${tvId}/volume`"
            flat
            no-caps
            icon="volume_up"
            :label="String(currentVolume[tvId] ?? '—')"
            class="toolbar-volume"
            :aria-label="
              currentVolume[tvId] == null
                ? 'Поточна гучність невідома'
                : `Поточна гучність: ${currentVolume[tvId]}`
            "
          >
            <q-tooltip>{{
              currentVolume[tvId] == null
                ? "Не вдалося зчитати рівень із ТВ"
                : "Поточна гучність телевізора"
            }}</q-tooltip>
          </q-btn>
        </template>
        <template v-else>
          <router-link
            :to="token ? '/tvs' : '/login'"
            class="brand"
            aria-label="Домашній пульт — головна"
          >
            <span class="brand-mark"
              ><q-icon name="settings_remote" size="24px" /></span
            ><span>домашній<span class="brand-light">пульт</span></span>
          </router-link>
          <q-space />
          <span class="lan-badge"><span /> локальна мережа</span>
          <q-btn
            v-if="token"
            to="/connect"
            flat
            round
            icon="qr_code_2"
            aria-label="Підключити телефон"
          />
          <q-btn
            v-if="token"
            flat
            round
            icon="logout"
            aria-label="Вийти"
            class="logout-button"
            @click="logout"
          />
        </template>
      </q-toolbar>
    </q-header>
    <q-drawer
      v-if="!isLogin && token"
      :model-value="$q.screen.width >= 1024"
      show-if-above
      :breakpoint="1024"
      :width="244"
      class="app-drawer"
    >
      <div class="drawer-content">
        <p class="eyebrow">ТВІЙ ПРОСТІР</p>
        <q-list>
          <q-item
            clickable
            v-ripple
            to="/tvs"
            :active="route.path === '/tvs'"
            active-class="nav-active"
            ><q-item-section avatar><q-icon name="tv" /></q-item-section
            ><q-item-section>Мої телевізори</q-item-section></q-item
          >
          <q-item
            clickable
            v-ripple
            to="/add"
            :active="route.path.startsWith('/add') || route.path === '/pair'"
            active-class="nav-active"
            ><q-item-section avatar
              ><q-icon name="add_circle_outline" /></q-item-section
            ><q-item-section>Додати телевізор</q-item-section></q-item
          >
        </q-list>
        <template v-if="tvId || selectedTv">
          <p class="eyebrow drawer-label">КЕРУВАННЯ</p>
          <q-list
            ><q-item
              v-for="tab in tabs"
              :key="tab.path"
              clickable
              v-ripple
              :to="`/tvs/${tvId || selectedTv}/${tab.path}`"
              active-class="nav-active"
              ><q-item-section avatar
                ><q-icon :name="tab.icon" /></q-item-section
              ><q-item-section>{{ tab.label }}</q-item-section></q-item
            ></q-list
          >
        </template>
        <div class="drawer-note">
          <q-icon name="wifi" size="21px" />
          <div>
            Усе залишається вдома.
            <p>Телефон і телевізор — в одній мережі. Без хмарного акаунта.</p>
          </div>
        </div>
      </div>
    </q-drawer>
    <q-page-container>
      <TaskError :message="powerError" />
      <div
        :class="[
          'main-content',
          {
            'login-content': isLogin,
            'remote-content': route.path.endsWith('/remote'),
          },
        ]"
      >
        <router-view v-slot="{ Component }"
          ><component
            :is="Component"
            :key="`${route.matched[0]?.path}:${tvId}`"
        /></router-view>
      </div>
    </q-page-container>
    <q-footer v-if="tvId && token" class="device-footer lt-md">
      <nav aria-label="Керування телевізором" class="device-tabs">
        <router-link
          v-for="tab in tabs"
          :key="tab.path"
          :to="`/tvs/${tvId}/${tab.path}`"
          :class="{ active: route.path.endsWith(`/${tab.path}`) }"
          ><q-icon :name="tab.icon" size="23px" /><span>{{
            tab.label
          }}</span></router-link
        >
      </nav>
    </q-footer>
  </q-layout>
</template>
