<script setup lang="ts">
import { t } from '../localization/messages'
defineProps<{ name?: string | null; type?: string | null }>()
</script>
<template>
  <span>{{ name || '—' }}<small v-if="type"> · {{ t('audit.actor.' + type, {}, type) }}</small></span>
</template>
<style scoped>
small { color:var(--muted); font-size:0.92em }
</style>
