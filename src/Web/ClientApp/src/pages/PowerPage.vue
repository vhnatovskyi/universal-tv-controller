<script setup lang="ts">
import { ref } from "vue";
import { useTelevision } from "../composables/useTelevision";
import { useTask } from "../composables/useTask";
import PageHeading from "../components/PageHeading.vue";
import TaskError from "../components/TaskError.vue";
const { tv, send } = useTelevision();
const { pending, error, run } = useTask();
const message = ref("");
function command(action: string) {
  void run(async (signal) => {
    message.value = "";
    await send({ action }, signal);
    message.value =
      action === "wake"
        ? "Телевізор підтвердив пробудження."
        : "Стан живлення підтверджено телевізором.";
  });
}
</script>
<template>
  <q-page class="page-screen narrow-screen"
    ><PageHeading
      title="Час увімкнутись?"
      :subtitle="tv?.name"
      eyebrow="ЖИВЛЕННЯ"
      :back="`/tvs/${tv?.id}/remote`"
    /><TaskError :message="error" /><q-banner
      v-if="message"
      rounded
      class="success-banner"
      role="status"
      ><template #avatar><q-icon name="check_circle_outline" /></template
      >{{ message }}</q-banner
    ><q-card flat class="surface form-card"
      ><div class="power-actions">
        <q-btn
          unelevated
          no-caps
          color="primary"
          text-color="dark"
          icon="power_settings_new"
          label="Увімкнути"
          :loading="pending"
          @click="command('powerOn')"
        /><q-btn
          outline
          no-caps
          icon="bedtime"
          label="Вимкнути"
          :disable="pending"
          @click="command('powerOff')"
        />
      </div>
      <q-separator class="subtle-separator q-my-lg" />
      <h2 class="small-heading">ТВ у глибокому сні?</h2>
      <p class="muted">
        Пробудження через Wake-on-LAN використовує MAC-адресу і залежить від
        моделі ТВ та налаштування Remote start.
      </p>
      <q-btn
        outline
        no-caps
        icon="wifi_tethering"
        label="Пробудити через мережу"
        class="full-width"
        :disable="pending || !tv?.macAddress"
        @click="command('wake')"
      />
      <p v-if="!tv?.macAddress" class="footnote">
        Спочатку
        <router-link :to="`/tvs/${tv?.id}/settings`"
          >додай MAC-адресу в профілі</router-link
        >.
      </p></q-card
    ></q-page
  >
</template>
