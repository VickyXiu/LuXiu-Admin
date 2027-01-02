<script setup lang="ts">
import { Button as TButton, Tag as TTag } from 'tdesign-vue-next'
import { DownloadIcon as Download, RefreshIcon as Refresh } from 'tdesign-icons-vue-next'
import { computed, ref, watch } from 'vue'
import PageHeader from '../../../components/PageHeader.vue'
import ClearableInput from '../../../components/ClearableInput.vue'
import CodeSegments from '../../../components/CodeSegments.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import FacetNavigation from '../../../components/FacetNavigation.vue'
import { onPageVisit, useSnapshot } from '../../collaboration/composables/useActivity'
import { request, saveBlob } from '../../../utils/apiClient'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { t } from '../../configuration/composables/messageStore'

import type { InterfaceGroup, InterfaceItem } from '../../../types/v1.generated'

const methodThemes: Record<string, 'success' | 'danger' | 'warning' | 'primary'> = {
  GET: 'success', POST: 'primary', PUT: 'warning', PATCH: 'primary', DELETE: 'danger',
}
type Group = InterfaceGroup & { group:string; items:InterfaceItem[] }
const { data, error, loading, load } = useSnapshot<Group[]>('/ops/interface-docs')
onPageVisit(() => load())
const { busy, perform } = useRecordAction()
function download() {
  void perform(async () => saveBlob(await request<Blob>('/ops/interface-docs/export',{ blob:true }), 'interfaces.json'))
}
const group = ref('')
const keyword = ref('')
const groups = computed(() => data.value?.map(({ group, items }) => ({
  id: group, name: group + ' · ' + items.length,
  keywords: items.flatMap(item => item.summary ? [item.summary] : []),
})) ?? [])
const rows = computed(() => {
  const items = (data.value ?? []).filter(item => !group.value || group.value === item.group)
    .flatMap(item => item.items.map(endpoint => ({ ...endpoint, key:endpoint.method + ' ' + endpoint.path })))
  const term = keyword.value.trim().toLowerCase()
  return term ? items.filter(item => [item.path,item.method,item.summary,...(item.permissions ?? [])]
    .some(text => text?.toLowerCase().includes(term))) : items
})
const { visible, pagination } = useLocalPagination(() => rows.value, [group, keyword])
const table = ref<{ setScrollTop: (top:number) => void }>()
watch([group, keyword], () => table.value?.setScrollTop(0))
</script>
<template>
  <PageHeader :title="t('apiDocumentation.interfaces.title')">
    <template #actions>
      <t-button theme="default" variant="outline" :loading="busy" @click="download"><template #icon><Download /></template>{{ t('wave.apiExport') }}</t-button>
      <t-button theme="default" variant="outline" :loading="loading" @click="load()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button></template>
  </PageHeader>
  <ListQueryError :error="error" retryable @retry="load()" />
  <div v-if="!error" class="facet-layout interface-docs">
    <FacetNavigation :nodes="groups" :title="t('monitor.apiGroup')" :all="t('monitor.allApis')" :placeholder="t('space.search')" :model-value="group" @choose="group = $event" />
    <div class="facet-content">
      <section class="panel">
        <div class="toolbar">
          <t-tag variant="light-outline" theme="primary" max-width="100%">{{ group || t('monitor.allApis') }} · {{ rows.length }}</t-tag>
          <ClearableInput v-model="keyword" :placeholder="t('apiDocumentation.search')" :aria-label="t('apiDocumentation.search')" />
        </div>
        <AdaptiveTable ref="table" :data="visible" row-key="key" :empty-text="t(loading ? 'common.loading' : 'common.noRecords')">
          <RecordColumn :title="t('monitor.method')" width="120">
            <template #default="{row}"><t-tag variant="light-outline" :theme="methodThemes[row.method] ?? 'primary'" :data-tone="row.method === 'PATCH' ? 'violet' : 'info'">{{ row.method }}</t-tag></template>
          </RecordColumn>
          <RecordColumn col-key="path" :title="t('monitor.path')" min-width="268" ellipsis>
            <template #default="{ row }"><CodeSegments :value="row.path" path-segments /></template>
          </RecordColumn>
          <RecordColumn col-key="summary" :title="t('apiDocumentation.detail')" min-width="320" :ellipsis="false">
            <template #default="{ row }"><span class="whitespace-normal wrap-anywhere">{{ row.summary || '—' }}</span></template>
          </RecordColumn>
          <RecordColumn col-key="permissions" :title="t('menus.permission')" min-width="184" :ellipsis="false">
            <template #default="{ row }"><CodeSegments :value="row.permissions?.join(', ')" /></template>
          </RecordColumn>
        </AdaptiveTable>
        <ListPagination jumper v-bind="pagination" />
      </section>
    </div>
  </div>
</template>
<style scoped>
.toolbar .t-input__wrap { flex:1 1 12rem; max-inline-size:24rem; min-inline-size:0 }
.toolbar .t-tag { max-width:100%; min-width:0 }
@media (max-width: 640px) {
  .toolbar .t-input__wrap { flex-basis:100%; max-inline-size:100% }
}
</style>
