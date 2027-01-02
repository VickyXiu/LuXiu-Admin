<script setup lang="ts">
import { Tag as TTag } from 'tdesign-vue-next'
import { computed } from 'vue'
import { t } from '../../configuration/composables/messageStore'
import { readable, taskOutcome } from '../model/logPresentation'

const props = defineProps<{status?:string|null}>()
const result = computed(() => taskOutcome(props.status))
</script>
<template>
  <t-tag variant="light-outline" v-if="result" :class="{ 'wrap-tag': status === 'SKIPPED_LOCKED' }" :theme="result.tone" data-tone="info">{{ t(result.label) }}</t-tag>
  <template v-else>{{ status && /^[A-Z][A-Z\d_]+$/.test(status) ? '—' : readable(status) }}</template>
</template>
