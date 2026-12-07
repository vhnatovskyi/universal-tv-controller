<script setup lang="ts">
defineProps<{ message: string }>();
</script>
<template>
  <q-banner v-if="message" rounded class="error-banner" role="alert"
    ><template #avatar><q-icon name="error_outline" /></template
    >{{ message }}</q-banner
  >
</template>
