<script setup lang="ts">
import { Tag as TTag } from 'tdesign-vue-next'
import { t } from '../../configuration/composables/messageStore'
defineProps<{ state?: string | null; group?:'delivery'|'batch'|'claim' }>()
function color(state:string) {
  if (['APPROVED','PASSED','DELIVERED','CLAIMED'].includes(state)) return 'success'
  if (['REJECTED','TERMINATED','FAILED'].includes(state)) return 'danger'
  if (['RETURNED','BLOCKED','AFTER','SKIPPED','RETRY','OPEN'].includes(state)) return 'warning'
  if (['CANCELLED','WITHDRAWN','REMOVED','WAITING_STEP'].includes(state)) return 'default'
  return 'primary'
}
</script>
<template>
  <t-tag variant="light-outline" v-if="state" :theme="color(state)" class="oa-state" :class="{ 'wrap-tag': ['AFTER','BLOCKED','WAITING','RESERVED'].includes(state) }" data-tone="info">{{ t('oa.' + (group || 'state') + '.' + state, {}, '—') }}</t-tag>
  <span v-else>—</span>
</template>
