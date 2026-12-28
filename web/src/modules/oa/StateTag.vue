<script setup lang="ts">
import { ElTag } from 'element-plus'
import { t } from '../localization/messages'
defineProps<{ state?: string | null; group?:'delivery'|'batch'|'claim' }>()
function color(state:string) {
  if (['APPROVED','PASSED','DELIVERED','CLAIMED'].includes(state)) return 'success'
  if (['REJECTED','TERMINATED','FAILED'].includes(state)) return 'danger'
  if (['RETURNED','BLOCKED','AFTER','SKIPPED','RETRY','OPEN'].includes(state)) return 'warning'
  if (['RUNNING','PENDING','CURRENT'].includes(state)) return 'primary'
  return 'info'
}
</script>
<template>
  <el-tag v-if="state" :type="color(state)" class="oa-state">{{ t('oa.' + (group || 'state') + '.' + state, {}, '—') }}</el-tag>
  <span v-else>—</span>
</template>
<style scoped>.oa-state { height:auto; min-height:22px; white-space:normal; line-height:1.45; padding-block:2px; overflow-wrap:anywhere }</style>
