<script setup lang="ts">
import { Tag as TTag } from 'tdesign-vue-next'
import { t } from '../../configuration/composables/messageStore'
defineProps<{ state?: string | null; group?:'delivery'|'batch'|'claim' }>()
function color(state:string) {
  if (['APPROVED','PASSED','DELIVERED','CLAIMED'].includes(state)) return 'success'
  if (['REJECTED','TERMINATED','FAILED'].includes(state)) return 'danger'
  if (['RETURNED','BLOCKED','AFTER','SKIPPED','RETRY','OPEN'].includes(state)) return 'warning'
  if (['RUNNING','PENDING','CURRENT'].includes(state)) return 'primary'
  return 'default'
}
</script>
<template>
  <t-tag v-if="state" :theme="color(state)" class="oa-state">{{ t('oa.' + (group || 'state') + '.' + state, {}, '—') }}</t-tag>
  <span v-else>—</span>
</template>
<style scoped>.oa-state { height:auto; min-height:22px; white-space:normal; line-height:1.45; padding-block:4px; overflow-wrap:anywhere }</style>
