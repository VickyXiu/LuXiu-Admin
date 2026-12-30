<script setup lang="ts">
import { Tag as TTag } from 'tdesign-vue-next'
import { computed } from 'vue'
import { t } from '../localization/messages'
import { readable, taskOutcome } from './logPresentation'

const props = defineProps<{status?:string|null}>()
const result = computed(() => taskOutcome(props.status))
</script>
<template>
  <t-tag v-if="result" :theme="result.tone">{{ t(result.label) }}</t-tag>
  <template v-else>{{ status && /^[A-Z][A-Z\d_]+$/.test(status) ? '—' : readable(status) }}</template>
</template>
