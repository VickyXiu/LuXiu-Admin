<script setup lang="ts">
import { Tag as TTag } from 'tdesign-vue-next'
import { computed } from 'vue'
import type { OnlineUser } from '../../../types/v1.generated'
import type { clientLabels } from '../model/logPresentation'
import { t } from '../../configuration/composables/messageStore'

type ClientField = keyof typeof clientLabels
const props = defineProps<{ client: Pick<OnlineUser, ClientField>; field: ClientField }>()
const value = computed(() => {
  if (props.field !== 'ipRegion') return props.client[props.field]
  const region = props.client.ipRegion?.trim()
  if (region && !/^(内网|intranet)$/i.test(region)) return region
  return region || props.client.isIntranet ? t('monitor.intranet') : undefined
})
</script>

<template>
  <t-tag v-if="typeof value === 'boolean'" :theme="value ? 'default' : 'success'" size="small" variant="light" shape="round">
    {{ t(value ? 'common.yes' : 'common.no') }}
  </t-tag>
  <span v-else class="client-value" dir="auto">{{ value?.trim() || '—' }}</span>
</template>

<style scoped>
.client-value { overflow-wrap: anywhere; }
</style>
