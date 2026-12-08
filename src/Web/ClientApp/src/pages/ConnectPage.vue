<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted } from "vue";
import QRCode from "qrcode";
import { api } from "../api";
import { useTask } from "../composables/useTask";
import PageHeading from "../components/PageHeading.vue";
import TaskError from "../components/TaskError.vue";

const { pending, error, run } = useTask();
const invitation = ref<{ code: string; expires: string; url: string }>();
const qr = ref("");
const now = ref(Date.now());
const origin = computed(() =>
  invitation.value ? new URL(invitation.value.url).origin : "",
);
const remaining = computed(
  () =>
    Math.max(
      0,
      Math.ceil(
        (Date.parse(invitation.value?.expires ?? "") - now.value) / 1000,
      ),
    ) || 0,
);
let timer: ReturnType<typeof setInterval>;
function create() {
  invitation.value = undefined;
  qr.value = "";
  void run(async (signal) => {
    const value = await api<{ code: string; expires: string; url: string }>(
      "/access/invitations",
      { method: "POST", signal },
    );
    const image = await QRCode.toDataURL(value.url, {
      width: 280,
      margin: 2,
      errorCorrectionLevel: "M",
    });
    if (signal.aborted) return;
    invitation.value = value;
    qr.value = image;
    now.value = Date.now();
  });
}
onMounted(() => {
  create();
  timer = setInterval(() => {
    now.value = Date.now();
  }, 1000);
});
onUnmounted(() => clearInterval(timer));
</script>
<template>
  <q-page class="page-screen narrow-screen">
    <PageHeading
      title="Підключи телефон"
      subtitle="Телефон має бути в тій самій Wi-Fi мережі."
      back="/tvs"
    />
    <TaskError :message="error" />
    <q-card flat class="surface connect-card">
      <q-spinner
        v-if="pending"
        size="40px"
        color="primary"
        aria-label="Створюємо QR"
      />
      <template v-else-if="invitation">
        <template v-if="remaining">
          <img
            :src="qr"
            class="connect-qr"
            alt="QR-код входу до пульта"
            width="280"
            height="280"
          />
          <p>Відскануй звичайною камерою — одразу відкриється вибір пульта.</p>
          <p class="muted">
            Або відкрий <strong>{{ origin }}</strong> на телефоні та введи код:
          </p>
          <div class="access-code" aria-label="Код входу">
            {{ invitation.code.slice(0, 4) }} {{ invitation.code.slice(4) }}
          </div>
          <p class="muted">
            Одноразовий · до {{ Math.floor(remaining / 60) }}:{{
              String(remaining % 60).padStart(2, "0")
            }}
          </p>
        </template>
        <p v-else role="status">Час дії минув. Створи новий QR або код.</p>
      </template>
      <q-btn
        flat
        no-caps
        icon="refresh"
        label="Створити новий код"
        :disable="pending"
        @click="create"
      />
    </q-card>
  </q-page>
</template>
