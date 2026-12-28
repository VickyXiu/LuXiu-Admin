<script setup lang="ts">
import { ElTag } from 'element-plus'
import { computed } from 'vue'
import type { OnlineUser } from '../../types/v1.generated'
import type { clientLabels } from './logPresentation'
import { t } from '../localization/messages'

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
  <el-tag v-if="typeof value === 'boolean'" :type="value ? 'info' : 'success'" size="small" effect="light" round>
    {{ t(value ? 'common.yes' : 'common.no') }}
  </el-tag>
  <span v-else class="client-value" dir="auto">{{ value?.trim() || '—' }}</span>
</template>

<style scoped>
.client-value { overflow-wrap: anywhere; }
</style>
