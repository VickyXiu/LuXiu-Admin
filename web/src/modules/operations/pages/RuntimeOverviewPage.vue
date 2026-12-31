<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { computed, ref } from 'vue'
import FleetView from '../components/FleetView.vue'
import { ViewModuleIcon as Grid, RefreshIcon as Refresh } from 'tdesign-icons-vue-next'
import { onPageVisit, useSnapshot } from '../../collaboration/composables/useActivity'
import PageHeader from '../../../components/PageHeader.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import MonitorStats from '../components/MonitorStats.vue'
import { t } from '../../configuration/composables/messageStore'
import { fileSize, dateTime } from '../../../utils/displayFormatters'
import type { OpsOverview } from '../../../types/v1.generated'

const { data, loading, error, load } = useSnapshot<Required<OpsOverview>>('/ops/overview')
const fleet = ref<InstanceType<typeof FleetView>>()
onPageVisit(() => load())
const health = (value:boolean) => t(value ? 'monitor.healthy' : 'monitor.unhealthy')
const metrics = computed(() => {
  const item = data.value
  if (!item) return []
  return [
    { label:t('audit.instance'), value:item.machineName ?? '—', note:item.dotnetVersion ?? '' },
    { label:t('monitor.uptime'), value:t('operations.seconds',{ count:Math.floor(item.uptimeSeconds) }), note:dateTime(item.startTime) },
    { label:t('monitor.database'), value:health(item.databaseHealthy) },
    { label:t('monitor.cache'), value:health(item.cacheHealthy), note:item.cacheMode + (item.redisLatencyMs == null ? '' : ' · ' + item.redisLatencyMs.toFixed(2) + ' ms') },
    { label:t('monitor.workingSet'), value:fileSize(item.workingSetBytes) },
    { label:t('monitor.managed'), value:fileSize(item.managedMemoryBytes) },
    ...[item.gen0Collections,item.gen1Collections,item.gen2Collections].map((count,n) => ({ label:t('monitor.gc',{ n }), value:String(count) })),
  ]
})
</script>
<template>
  <PageHeader :title="t('monitor.title')">
    <template #actions>
      <t-button theme="default" variant="outline" @click="$router.push({ name: 'ops-schema' })"><template #icon><Grid /></template>{{ t('operations.structure.title') }}</t-button>
      <t-button theme="default" variant="outline" :loading="loading" @click="load(); fleet?.refresh()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button></template>
  </PageHeader>
  <ListQueryError :error="error" retryable @retry="load()" />
  <MonitorStats v-if="data && !error" :items="metrics.slice(0,4)" />
  <MonitorStats v-if="data && !error" :items="metrics.slice(4)" />
  <FleetView ref="fleet" />
</template>
<style scoped>.monitor-stats + .monitor-stats { margin-top:12px }</style>
