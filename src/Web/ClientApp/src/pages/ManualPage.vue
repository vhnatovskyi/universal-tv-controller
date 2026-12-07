<script setup lang="ts">
import { ref } from "vue";
import { useRouter } from "vue-router";
import { choosePairingDevice } from "../stores/televisions";
import { isPrivateIpv4, tvNameRule } from "../validation";
import PageHeading from "../components/PageHeading.vue";
const name = ref("");
const address = ref("");
const router = useRouter();
async function next() {
  await choosePairingDevice({
    name: name.value.trim(),
    address: address.value.trim(),
  });
  await router.push("/pair");
}
</script>
<template>
  <q-page class="page-screen narrow-screen"
    ><PageHeading
      title="Додати за IP"
      subtitle="Знайди адресу в мережевих налаштуваннях телевізора."
      eyebrow="НОВИЙ ПРИСТРІЙ"
      back="/add"
    /><q-card flat class="surface form-card"
      ><span class="step-badge"><q-icon name="lan" /></span
      ><q-form @submit="next" class="form-stack"
        ><q-input
          v-model="name"
          outlined
          label="Назва телевізора"
          placeholder="Наприклад, Вітальня"
          maxlength="80"
          :rules="[tvNameRule]" /><q-input
          v-model="address"
          outlined
          label="Локальна IP-адреса"
          placeholder="192.168.1.50"
          inputmode="decimal"
          :rules="[
            (v) => isPrivateIpv4(String(v)) || 'Вкажи приватну IPv4-адресу',
          ]" /><q-btn
          type="submit"
          color="primary"
          text-color="dark"
          unelevated
          no-caps
          label="Продовжити"
          icon-right="arrow_forward"
          class="primary-action full-width" /></q-form
    ></q-card>
    <p class="footnote">
      <q-icon name="lock_outline" /> Далі підтвердимо підключення кодом з екрана
      ТВ. Вмикати Sony IP Control не потрібно.
    </p></q-page
  >
</template>
