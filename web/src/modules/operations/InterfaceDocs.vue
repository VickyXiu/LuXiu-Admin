<script setup lang="ts">
import { Download, Refresh } from '@element-plus/icons-vue'
import { computed, ref } from 'vue'
import { ElButton, ElTag, ElTableColumn } from 'element-plus'
import PageHeader from '../../components/PageHeader.vue'
import ClearableInput from '../../components/ClearableInput.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ListPagination from '../../components/ListPagination.vue'
import FacetNavigation from '../../components/FacetNavigation.vue'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import { request, saveBlob } from '../../utils/apiClient'
import { useRecordAction } from '../../hooks/useRecordAction'
import { t } from '../localization/messages'

import type { InterfaceGroup, InterfaceItem } from '../../types/v1.generated'

type Group = InterfaceGroup & { group:string; items:InterfaceItem[] }
const { data, error, loading, load } = useSnapshot<Group[]>('/ops/interface-docs')
onPageVisit(() => load())
const { busy, perform } = useRecordAction()
function download() {
  void perform(async () => saveBlob(await request<Blob>('/ops/interface-docs/export',{ blob:true }), 'interfaces.json'))
}
const group = ref('')
const keyword = ref('')
const groups = computed(() => data.value?.map(item => ({ id:item.group, name:item.group + ' · ' + item.items.length })) ?? [])
const rows = computed(() => {
  const items = (data.value ?? []).filter(item => !group.value || group.value === item.group)
    .flatMap(item => item.items)
  const term = keyword.value.trim().toLowerCase()
  return term ? items.filter(item => [item.path,item.method,item.summary,...(item.permissions ?? [])]
    .some(text => text?.toLowerCase().includes(term))) : items
})
const { visible, pagination } = useLocalPagination(() => rows.value, [group, keyword])
</script>
<template>
  <PageHeader :title="t('apiDocumentation.interfaces.title')">
    <template #actions>
      <el-button :icon="Download" :loading="busy" @click="download">{{ t('wave.apiExport') }}</el-button>
      <el-button :icon="Refresh" :loading="loading" @click="load()">{{ t('common.refresh') }}</el-button></template>
  </PageHeader>
  <ListQueryError :error="error" retryable @retry="load()" />
  <div v-if="!error" class="facet-layout">
    <FacetNavigation :nodes="groups" :title="t('monitor.apiGroup')" :all="t('monitor.allApis')" :placeholder="t('space.search')" :model-value="group" @choose="group = $event" />
    <div class="facet-content">
      <section class="panel">
        <div class="toolbar">
          <el-tag>{{ group || t('monitor.allApis') }} · {{ rows.length }}</el-tag>
          <ClearableInput v-model="keyword" :placeholder="t('apiDocumentation.search')" :aria-label="t('apiDocumentation.search')" />
        </div>
        <AdaptiveTable :data="visible" :empty-text="t(loading ? 'common.loading' : 'common.noRecords')">
          <el-table-column :label="t('monitor.method')" width="100">
            <template #default="{row}"><el-tag :type="row.method === 'GET' ? 'success' : row.method === 'DELETE' ? 'danger' : 'primary'">{{ row.method }}</el-tag></template>
          </el-table-column>
          <el-table-column prop="path" :label="t('monitor.path')" min-width="290" show-overflow-tooltip />
          <el-table-column prop="summary" :label="t('apiDocumentation.detail')" min-width="352" show-overflow-tooltip />
          <el-table-column :label="t('menus.permission')" min-width="185" show-overflow-tooltip>
            <template #default="{ row }">{{ row.permissions?.join(', ') || '—' }}</template>
          </el-table-column>
        </AdaptiveTable>
        <ListPagination jumper v-bind="pagination" />
      </section>
    </div>
  </div>
</template>
<style scoped>
.toolbar .el-input { flex:1 1 160px; max-width:320px }
.toolbar .el-tag { max-width:100%; min-width:0 }
.toolbar :deep(.el-tag__content) { overflow:hidden; text-overflow:ellipsis }
.facet-content :deep(.record-list .el-table__body-wrapper .el-scrollbar__wrap) {
  min-height: var(--card-room, 0);
}
</style>
