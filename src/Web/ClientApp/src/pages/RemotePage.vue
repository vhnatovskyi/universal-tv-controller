<script setup lang="ts">
import { useTelevision } from "../composables/useTelevision";
import { useTask } from "../composables/useTask";
import TaskError from "../components/TaskError.vue";
import { apps } from "../apps";
const { tv, send } = useTelevision();
const { pending, error, run } = useTask();
function pageStyle(layoutOffset: number) {
  return { "--remote-layout-offset": `${layoutOffset}px` };
}
function press(action: string, label: string) {
  void run(async (signal) => {
    await send({ action }, signal, label);
  });
}
function launch(app: (typeof apps)[number]) {
  void run(async (signal) => {
    await send({ action: "launch", package: app.package }, signal, app.name);
  });
}
</script>
<template>
  <q-page class="page-screen remote-screen" :style-fn="pageStyle">
    <TaskError :message="error" />
    <section class="remote-shortcuts" aria-label="Швидкий запуск застосунків">
      <q-btn
        v-for="app in apps"
        :key="app.package"
        flat
        no-caps
        :class="['app-shortcut', app.theme]"
        :label="app.name"
        :icon="app.icon"
        :disable="pending"
        @click="launch(app)"
      />
      <q-btn
        :to="`/tvs/${tv?.id}/apps`"
        flat
        no-caps
        icon="apps"
        label="Усі застосунки"
        class="app-shortcut"
      />
    </section>
    <q-card flat class="surface remote-card">
      <q-btn
        round
        flat
        icon="power_settings_new"
        aria-label="Живлення телевізора"
        class="power-shortcut card-power"
        :loading="pending"
        @click="press('power', 'Живлення телевізора')"
      />
      <div class="dpad q--avoid-card-border" aria-label="Навігація телевізора">
        <q-btn
          flat
          round
          icon="keyboard_arrow_up"
          aria-label="Вгору"
          class="dpad-up"
          :disable="pending"
          @click="press('up', 'Вгору')"
        />
        <q-btn
          flat
          round
          icon="keyboard_arrow_left"
          aria-label="Ліворуч"
          class="dpad-left"
          :disable="pending"
          @click="press('left', 'Ліворуч')"
        />
        <q-btn
          unelevated
          round
          label="OK"
          aria-label="Підтвердити"
          class="dpad-center"
          :disable="pending"
          @click="press('ok', 'OK')"
        />
        <q-btn
          flat
          round
          icon="keyboard_arrow_right"
          aria-label="Праворуч"
          class="dpad-right"
          :disable="pending"
          @click="press('right', 'Праворуч')"
        />
        <q-btn
          flat
          round
          icon="keyboard_arrow_down"
          aria-label="Вниз"
          class="dpad-down"
          :disable="pending"
          @click="press('down', 'Вниз')"
        />
      </div>
      <div class="navigation-keys">
        <q-btn flat no-caps :disable="pending" @click="press('back', 'Назад')"
          ><q-icon name="keyboard_return" /><span>Назад</span></q-btn
        ><q-btn flat no-caps :disable="pending" @click="press('home', 'Додому')"
          ><q-icon name="home" /><span>Додому</span></q-btn
        ><q-btn
          flat
          no-caps
          :disable="pending"
          @click="press('input', 'Джерело')"
          ><q-icon name="input" /><span>Джерело</span></q-btn
        >
      </div>
      <q-separator class="subtle-separator" />
      <div class="volume-strip">
        <q-btn
          round
          flat
          icon="remove"
          aria-label="Зменшити гучність"
          :disable="pending"
          @click="press('volumeDown', 'Гучність −')"
        /><q-btn
          flat
          no-caps
          icon="volume_off"
          label="Без звуку"
          class="mute-button"
          :disable="pending"
          @click="press('mute', 'Без звуку')"
        /><q-btn
          round
          flat
          icon="add"
          aria-label="Збільшити гучність"
          :disable="pending"
          @click="press('volumeUp', 'Гучність +')"
        />
      </div>
    </q-card>
    <div class="remote-more">
      <q-btn
        :to="`/tvs/${tv?.id}/volume`"
        flat
        no-caps
        icon="graphic_eq"
        label="Точна гучність"
      /><q-btn
        flat
        no-caps
        icon="settings"
        label="Опції ТВ"
        :disable="pending"
        @click="press('settings', 'Опції ТВ')"
      />
    </div>
    <p class="remote-caption">Усе потрібне — під великим пальцем.</p>
  </q-page>
</template>
