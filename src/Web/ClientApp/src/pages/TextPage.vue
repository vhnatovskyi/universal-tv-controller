<script setup lang="ts">
import { ref } from "vue";
import { useQuasar } from "quasar";
import { useTelevision } from "../composables/useTelevision";
import { useTask } from "../composables/useTask";
import PageHeading from "../components/PageHeading.vue";
import TaskError from "../components/TaskError.vue";
const { tv, send } = useTelevision();
const text = ref("");
const { pending, error, run } = useTask();
const $q = useQuasar();
function submit() {
  void run(async (signal) => {
    await send({ action: "text", text: text.value }, signal);
    text.value = "";
    $q.notify({ message: "Текст надіслано на телевізор", color: "primary" });
  });
}
</script>
<template>
  <q-page class="page-screen narrow-screen"
    ><PageHeading
      title="Пиши з телефона"
      subtitle="Жодних літер по одній кнопками пульта."
      eyebrow="ВВЕДЕННЯ ТЕКСТУ"
      :back="`/tvs/${tv?.id}/remote`"
    />
    <div class="instruction-strip">
      <span class="instruction-number">1</span>
      <p>Спочатку відкрий пошук або текстове поле на телевізорі.</p>
    </div>
    <TaskError :message="error" /><q-card flat class="surface form-card"
      ><q-form @submit="submit" class="form-stack"
        ><q-input
          v-model="text"
          outlined
          type="textarea"
          label="Текст для телевізора"
          placeholder="Наприклад, назва фільму…"
          :rows="5"
          maxlength="1000"
          counter
          :disable="pending"
          :rules="[
            (v) => !!String(v).trim() || 'Спочатку напиши текст',
          ]" /><q-btn
          type="submit"
          unelevated
          color="primary"
          text-color="dark"
          label="Надіслати на ТВ"
          icon-right="send"
          no-caps
          class="full-width primary-action"
          :loading="pending" /></q-form
    ></q-card>
    <p class="footnote">
      <q-icon name="mic_none" /> Можна скористатися диктуванням на клавіатурі
      телефона. Текст надсилається лише після натискання кнопки.
    </p></q-page
  >
</template>
