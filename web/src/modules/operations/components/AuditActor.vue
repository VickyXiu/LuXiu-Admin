<script setup lang="ts">
import { computed } from 'vue'
import { t } from '../../configuration/composables/messageStore'
import { relationName } from '../../../utils/displayFormatters'
const props = defineProps<{ name?: string | null; type?: string | null }>()
const actor = computed(() => relationName(undefined, props.name))
const kind = computed(() => props.type && t('audit.actor.' + props.type, {}, ''))
</script>
<template>
  <span>{{ actor || kind || '—' }}<small v-if="actor && kind && kind !== actor"> · {{ kind }}</small></span>
</template>
<style scoped>
small { color:var(--muted); font-size:0.92em }
</style>
