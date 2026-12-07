<script setup lang="ts">
import { useQuasar } from "quasar";
import { useTelevision } from "../composables/useTelevision";
import { useTask } from "../composables/useTask";
import PageHeading from "../components/PageHeading.vue";
import TaskError from "../components/TaskError.vue";
const { tv, send } = useTelevision();
const { pending, error, run } = useTask();
const $q = useQuasar();
const apps = [
  {
    name: "YouTube",
    caption: "Відео на будь-який настрій",
    package: "com.google.android.youtube.tv",
    icon: "play_arrow",
    theme: "youtube",
  },
  {
    name: "Netflix",
    caption: "Час для нової історії",
    package: "com.netflix.ninja",
    icon: "movie",
    theme: "netflix",
  },
  {
    name: "Київстар ТБ",
    caption: "Канали, кіно та улюблені шоу",
    package: "com.kyivstar.tv.androidtv",
    icon: "live_tv",
    theme: "kyivstar",
  },
];
function launch(app: (typeof apps)[number]) {
  void run(async (signal) => {
    await send({ action: "launch", package: app.package }, signal);
    $q.notify({
      message: `${app.name} відкрито на телевізорі`,
      color: "primary",
    });
  });
}
</script>
<template>
  <q-page class="page-screen narrow-screen"
    ><PageHeading
      title="Що подивимося?"
      :subtitle="`Відкрий застосунок на ${tv?.name}.`"
      eyebrow="ЗАСТОСУНКИ"
      :back="`/tvs/${tv?.id}/remote`"
    /><TaskError :message="error" />
    <div class="apps-list">
      <button
        v-for="app in apps"
        :key="app.package"
        :class="['surface', 'app-card', app.theme]"
        :disabled="pending"
        @click="launch(app)"
      >
        <span class="app-logo"><q-icon :name="app.icon" size="29px" /></span
        ><span class="app-copy"
          ><strong>{{ app.name }}</strong
          ><span>{{ app.caption }}</span></span
        ><q-spinner v-if="pending" size="21px" /><q-icon
          v-else
          name="north_east"
          size="21px"
        />
      </button>
    </div>
    <p class="footnote">
      <q-icon name="info_outline" /> Застосунок має бути встановлений на
      телевізорі. Успіх показуємо після підтвердження запуску від ТВ.
    </p></q-page
  >
</template>
