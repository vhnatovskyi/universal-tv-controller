<script setup lang="ts">
import { ref } from "vue";
import { useRouter } from "vue-router";
import { useQuasar } from "quasar";
import { api } from "../api";
import { useTelevision } from "../composables/useTelevision";
import { useTask } from "../composables/useTask";
import { loadTelevisions } from "../stores/televisions";
import { selectedTv, selectTv } from "../stores/session";
import { isPrivateIpv4, isMacAddress, tvNameRule } from "../validation";
import PageHeading from "../components/PageHeading.vue";
import TaskError from "../components/TaskError.vue";
const { tv } = useTelevision();
const name = ref(tv.value!.name);
const address = ref(tv.value!.address);
const mac = ref(tv.value!.macAddress ?? "");
const { pending, error, run } = useTask();
const router = useRouter();
const $q = useQuasar();
function save() {
  void run(async (signal) => {
    await api(`/tvs/${tv.value!.id}`, {
      method: "PUT",
      body: { name: name.value, address: address.value, macAddress: mac.value },
      signal,
    });
    await loadTelevisions(signal);
    mac.value = tv.value!.macAddress ?? "";
    $q.notify({ message: "Профіль збережено", color: "primary" });
  });
}
function remove() {
  const id = tv.value!.id;
  $q.dialog({
    title: "Видалити телевізор?",
    message: `Профіль «${tv.value!.name}» буде видалено. Щоб додати його знову, знадобиться код з екрана ТВ.`,
    cancel: { label: "Залишити", flat: true, noCaps: true },
    ok: { label: "Видалити", color: "negative", flat: true, noCaps: true },
  }).onOk(() => {
    void run(async (signal) => {
      await api(`/tvs/${id}`, { method: "DELETE", signal });
      if (selectedTv.value === id) selectTv("");
      await loadTelevisions(signal);
      await router.replace("/tvs");
    });
  });
}
</script>
<template>
  <q-page class="page-screen narrow-screen"
    ><PageHeading
      title="Твій телевізор"
      subtitle="Назва, адреса й кілька важливих деталей."
      eyebrow="НАЛАШТУВАННЯ ПРОФІЛЮ"
      :back="`/tvs/${tv?.id}/remote`" /><TaskError :message="error" /><q-card
      flat
      class="surface form-card"
      ><q-form @submit="save" class="form-stack"
        ><q-input
          v-model="name"
          outlined
          label="Назва телевізора"
          maxlength="80"
          :disable="pending"
          :rules="[tvNameRule]" /><q-input
          v-model="address"
          outlined
          label="Локальна IP-адреса"
          inputmode="decimal"
          :disable="pending"
          :rules="[
            (v) => isPrivateIpv4(String(v)) || 'Вкажи приватну IPv4-адресу',
          ]" /><q-input
          v-model="mac"
          outlined
          label="MAC-адреса"
          placeholder="02:11:22:33:44:55"
          hint="Необов’язково. Потрібна лише для пробудження через мережу."
          :disable="pending"
          :rules="[
            (v) =>
              isMacAddress(String(v)) || 'Вкажи unicast MAC-адресу телевізора',
          ]" /><q-btn
          type="submit"
          unelevated
          color="primary"
          text-color="dark"
          no-caps
          label="Зберегти зміни"
          icon-right="check"
          :loading="pending"
          class="primary-action full-width" /></q-form
    ></q-card>
    <p class="footnote">
      <q-icon name="verified_user" /> Зміна IP зберігає спарювання з тим самим
      ТВ. Інший телевізор потрібно спарувати заново.
    </p>
    <q-btn
      flat
      no-caps
      icon="delete_outline"
      label="Видалити профіль"
      class="danger-button"
      :disable="pending"
      @click="remove"
  /></q-page>
</template>
