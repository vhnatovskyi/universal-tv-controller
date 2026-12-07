<script setup lang="ts">
import { onMounted } from "vue";
import { televisions, loadTelevisions } from "../stores/televisions";
import { selectTv } from "../stores/session";
import { useTask } from "../composables/useTask";
import PageHeading from "../components/PageHeading.vue";
import TaskError from "../components/TaskError.vue";
const { pending, error, run } = useTask();
function refresh() {
  void run((signal) => loadTelevisions(signal));
}
onMounted(refresh);
</script>
<template>
  <q-page class="page-screen">
    <PageHeading
      title="Мої телевізори"
      subtitle="Обери, де сьогодні дивимося."
      eyebrow="ДОМАШНІЙ ПРОСТІР"
      ><template #actions
        ><q-btn
          flat
          round
          icon="refresh"
          aria-label="Оновити список"
          :loading="pending"
          @click="refresh" /></template
    ></PageHeading>
    <TaskError :message="error" />
    <div
      v-if="pending && !televisions.length"
      class="loading-state"
      role="status"
    >
      <q-spinner-dots size="42px" color="primary" />
      <p>Завантажуємо твій простір…</p>
    </div>
    <div v-else-if="!televisions.length && !error" class="empty-state surface">
      <div class="empty-art">
        <q-icon name="tv" size="64px" /><span class="tiny-plus">+</span>
      </div>
      <h2>Тут буде твій телевізор</h2>
      <p>
        Знайдемо його в домашній мережі.<br />Один код з екрана — і пульт
        готовий.
      </p>
      <q-btn
        to="/add"
        unelevated
        color="primary"
        text-color="dark"
        icon="add"
        no-caps
        label="Додати перший телевізор"
        class="primary-action"
      />
    </div>
    <div v-else class="tv-grid">
      <router-link
        v-for="tv in televisions"
        :key="tv.id"
        :to="`/tvs/${tv.id}/remote`"
        class="surface tv-card"
        @click="selectTv(tv.id)"
        ><div class="tv-card-top">
          <span class="device-icon"><q-icon name="tv" size="33px" /></span
          ><span class="paired-chip"
            ><q-icon name="verified_user" size="14px" /> Спаровано</span
          >
        </div>
        <h2>{{ tv.name }}</h2>
        <p class="address">{{ tv.address }}</p>
        <div class="tv-card-bottom">
          <span>Відкрити пульт</span
          ><q-icon name="arrow_forward" size="22px" /></div></router-link
      ><router-link to="/add" class="add-card"
        ><q-icon name="add_circle_outline" size="32px" /><span
          >Ще один телевізор</span
        ></router-link
      >
    </div>
    <p class="footnote">
      <q-icon name="info_outline" /> Пульт працює через Google TV. Телефон,
      сервер і ТВ мають бути в одній мережі.
    </p>
  </q-page>
</template>
