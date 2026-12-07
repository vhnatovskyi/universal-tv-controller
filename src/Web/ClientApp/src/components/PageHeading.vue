<script setup lang="ts">
defineProps<{
  title: string;
  subtitle?: string;
  eyebrow?: string;
  back?: string;
}>();
</script>
<template>
  <header class="page-heading">
    <q-btn
      v-if="back"
      :to="back"
      flat
      round
      dense
      icon="arrow_back"
      aria-label="Назад"
      class="back-button"
    />
    <div>
      <p v-if="eyebrow" class="eyebrow">{{ eyebrow }}</p>
      <h1>{{ title }}</h1>
      <p v-if="subtitle" class="page-subtitle">{{ subtitle }}</p>
    </div>
    <div v-if="$slots.actions" class="heading-actions">
      <slot name="actions" />
    </div>
  </header>
</template>
