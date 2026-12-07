<script setup lang="ts">
import { ref, onMounted } from "vue";
import { useRouter } from "vue-router";
import { api } from "../api";
import type { DiscoveredTv } from "../types";
import { choosePairingDevice } from "../stores/televisions";
import { useTask } from "../composables/useTask";
import PageHeading from "../components/PageHeading.vue";
import TaskError from "../components/TaskError.vue";
const devices = ref<DiscoveredTv[]>([]);
const searched = ref(false);
const { pending, error, run } = useTask();
const router = useRouter();
function search() {
  void run(async (signal) => {
    devices.value = await api<DiscoveredTv[]>("/discovery", {
      method: "POST",
      signal,
    });
    searched.value = true;
  });
}
async function choose(tv: DiscoveredTv) {
  await choosePairingDevice(tv);
  await router.push("/pair");
}
onMounted(search);
</script>
<template>
  <q-page class="page-screen narrow-screen">
    <PageHeading
      title="Знайдемо твій ТВ"
      subtitle="Увімкни телевізор і підключи його до домашньої мережі."
      eyebrow="НОВИЙ ПРИСТРІЙ"
      back="/tvs"
    />
    <TaskError :message="error" />
    <div class="surface discovery-panel">
      <div :class="['radar-art', { scanning: pending }]" aria-hidden="true">
        <div />
        <div />
        <q-icon name="wifi_tethering" size="40px" />
      </div>
      <template v-if="pending"
        ><h2>Шукаємо поруч…</h2>
        <p class="muted">Це займе кілька секунд.</p>
        <q-linear-progress
          indeterminate
          rounded
          color="primary"
          class="scan-progress"
      /></template>
      <template v-else-if="devices.length"
        ><h2>Знайдено {{ devices.length }}</h2>
        <p class="muted">Обери телевізор для спарювання.</p></template
      >
      <template v-else
        ><h2>{{ searched ? "Поки нікого не видно" : "Пошук телевізорів" }}</h2>
        <p class="muted">
          Перевір, що ТВ увімкнений і не в гостьовій мережі.
        </p></template
      >
      <q-btn
        v-if="!pending"
        outline
        no-caps
        icon="refresh"
        label="Шукати ще раз"
        @click="search"
      />
    </div>
    <div v-if="devices.length" class="device-results">
      <button
        v-for="tv in devices"
        :key="tv.address"
        class="result-card surface"
        @click="choose(tv)"
      >
        <span class="device-icon"><q-icon name="tv" size="26px" /></span
        ><span class="result-copy"
          ><strong>{{ tv.name }}</strong
          ><span class="address">{{ tv.address }}</span></span
        ><q-icon name="chevron_right" size="26px" />
      </button>
    </div>
    <router-link to="/add/manual" class="manual-link"
      ><div>
        <strong>Знаєш IP-адресу?</strong><span>Додай телевізор вручну</span>
      </div>
      <q-icon name="arrow_forward" size="22px"
    /></router-link>
    <p class="footnote">
      Docker Desktop може не пропускати автоматичний LAN-пошук. Ручна IP-адреса
      використовує той самий Google TV протокол.
    </p>
  </q-page>
</template>
