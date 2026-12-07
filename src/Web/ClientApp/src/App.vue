<script setup lang="ts">
import { computed, watch } from "vue";
import { useRoute, useRouter } from "vue-router";
import { token, endSession, selectedTv } from "./stores/session";
import { clearTelevisions, clearPairing } from "./stores/televisions";

const route = useRoute();
const router = useRouter();
const isLogin = computed(() => route.path === "/login");
const tvId = computed(() =>
  typeof route.params.id === "string" ? route.params.id : "",
);
const tabs = [
  { path: "remote", icon: "gamepad", label: "Пульт" },
  { path: "apps", icon: "apps", label: "Застосунки" },
  { path: "text", icon: "keyboard", label: "Текст" },
  { path: "settings", icon: "tune", label: "Профіль" },
];
function logout() {
  endSession();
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
          flat
          round
          icon="logout"
          aria-label="Вийти"
          class="logout-button"
          @click="logout"
        />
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
      <div :class="['main-content', { 'login-content': isLogin }]">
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
