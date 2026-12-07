<script setup lang="ts">
import { ref } from "vue";
import { useTelevision } from "../composables/useTelevision";
import { useTask } from "../composables/useTask";
import PageHeading from "../components/PageHeading.vue";
import TaskError from "../components/TaskError.vue";
const { tv, send } = useTelevision();
const { pending, error, run } = useTask();
const observed = ref<number | null>(null);
const target = ref<number | string>(10);
function read() {
  void run(async (signal) => {
    const result = await send({ action: "volume" }, signal);
    observed.value = result.volume ?? null;
  });
}
function apply(value: number) {
  void run(async (signal) => {
    await send({ action: "setVolume", volume: value }, signal);
    target.value = value;
    observed.value = value;
  });
}
</script>
<template>
  <q-page class="page-screen narrow-screen"
    ><PageHeading
      title="Саме та гучність"
      subtitle="Тихий вечір чи повне занурення — обирай."
      eyebrow="ЗВУК"
      :back="`/tvs/${tv?.id}/remote`"
    /><TaskError :message="error" /><q-card flat class="surface volume-card"
      ><q-icon name="graphic_eq" size="35px" class="muted" />
      <div class="volume-number">
        {{ observed ?? "—" }}<span v-if="observed !== null"> / 100</span>
      </div>
      <p class="muted">
        {{
          observed === null
            ? "Поточний рівень ще не запитували"
            : "Останній підтверджений рівень"
        }}
      </p>
      <q-btn
        flat
        no-caps
        icon="refresh"
        label="Зчитати з телевізора"
        :loading="pending"
        @click="read" /><q-separator class="subtle-separator q-my-lg" /><q-form
        @submit="apply(Number(target))"
        class="form-stack"
        ><q-input
          v-model="target"
          outlined
          type="number"
          label="Встановити рівень"
          min="0"
          max="100"
          step="1"
          inputmode="numeric"
          :disable="pending"
          :rules="[
            (v) =>
              (v !== '' &&
                Number.isInteger(Number(v)) &&
                Number(v) >= 0 &&
                Number(v) <= 100) ||
              'Вкажи ціле число від 0 до 100',
          ]" />
        <div class="presets">
          <q-btn
            v-for="value in [3, 5, 10, 30]"
            :key="value"
            outline
            :label="String(value)"
            :aria-label="`Встановити гучність ${value}`"
            :disable="pending"
            @click="apply(value)"
          />
        </div>
        <q-btn
          type="submit"
          unelevated
          color="primary"
          text-color="dark"
          no-caps
          label="Застосувати"
          :loading="pending"
          class="primary-action full-width" /></q-form
    ></q-card>
    <p class="footnote">
      Велика зміна може тривати кілька секунд. Рівень оновиться після
      підтвердження від ТВ; реальний максимум залежить від моделі.
    </p></q-page
  >
</template>
