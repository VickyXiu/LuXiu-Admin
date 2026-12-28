<script setup lang="ts">
import { computed } from 'vue'
import { ElTag } from 'element-plus'
import { t } from '../localization/messages'
import { readable } from './logPresentation'

const props = defineProps<{status?:string|null}>()
const result = computed(() => {
  switch (props.status) {
    case 'OK':
    case 'SUCCESS': return {tone:'success', label:'status.SUCCESS'} as const
    case 'ERROR':
    case 'FAILED':
    case 'FAILURE': return {tone:'danger', label:'status.FAILURE'} as const
    case 'RUNNING': return {tone:'info', label:'operations.running'} as const
    case 'SKIPPED_LOCKED': return {tone:'warning', label:'monitor.skipped'} as const
    default: return undefined
  }
})
</script>
<template>
  <el-tag v-if="result" :type="result.tone">{{ t(result.label) }}</el-tag>
  <template v-else>{{ readable(status) }}</template>
</template>
