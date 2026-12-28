<script setup lang="ts">
import { computed, ref } from 'vue'
import { ElButton, ElInput, ElOption, ElTableColumn, ElLoadingDirective as vLoading } from 'element-plus'
import { ArrowRight, Close, Refresh, RefreshRight, Search, View } from '@element-plus/icons-vue'
import AdaptiveTable from '../../components/AdaptiveTable'
import TableEmpty from '../../components/TableEmpty.vue'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import PageHeader from '../../components/PageHeader.vue'
import { PageDialog } from '../../components/PageOverlays'
import ListQueryError from '../../components/ListQueryError.vue'
import ListPagination from '../../components/ListPagination.vue'
import RegionSync from './RegionSync.vue'
import { useSessionStore } from '../identity/stores/sessionStore'
import SysDict from '../../components/SysDict.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import { displayError, request } from '../../utils/apiClient'
import type { Region } from '../../types/v1.generated'
import { onPageVisit } from '../collaboration/activity'
import { t } from '../localization/messages'

type Node = Region & { id:string; name:string; level:number; parentId:string }
type Filter = { keyword?:string; level?:number; status?:number }
const session = useSessionStore()
const sync = ref<InstanceType<typeof RegionSync>>()
const provinces = ref<Region[]>([])
const filters = ref<Filter>({})
const applied = ref<Filter>({})
const flat = computed(() => Object.keys(applied.value).length > 0)
const branches = ref(new Map<string,Node[]>())
const page = ref(1)
const size = ref(session.pagination.defaultSize)
const total = computed(() => branches.value.get('0')?.length ?? 0)
// 仅根列表成功返回空数组时引导首次同步，筛选、加载和失败状态不算空库。
const emptyRoot = computed(() => !flat.value && branches.value.get('0')?.length === 0)
const expanded = ref(new Set<string>())
const fetching = ref(new Set<string>())
const error = ref('')
const { busy,perform } = useRecordAction()
const visible = computed(() => {
  // 跨层级查询返回全部匹配节点，按页渲染，避免一次挂载数万条乡镇街道。
  if (flat.value) return branches.value.get('0')?.slice((page.value-1)*size.value, page.value*size.value) ?? []
  const result:Node[] = []
  function append(id:string) {
    for (const row of branches.value.get(id) ?? []) {
      result.push(row)
      if (expanded.value.has(row.id)) append(row.id)
    }
  }
  append('0')
  return result
})
let revision = 0
async function load(id='0') {
  if (fetching.value.has(id)) return
  const ticket = revision
  fetching.value.add(id)
  error.value = ''
  try {
    const rows = await request<Node[]>('/regions',{query:flat.value ? applied.value : {parentId:id}})
    if (revision !== ticket) return
    branches.value.set(id,rows)
    if (!flat.value && id === '0') provinces.value = rows
    if (id !== '0') {
      const parent = visible.value.find(row => row.id === id)
      if (parent) parent.hasChildren = !!rows.length
      if (!rows.length) expanded.value.delete(id)
    }
  } catch (e) {
    if (revision === ticket) { expanded.value.delete(id); error.value = displayError(e as Error) }
  } finally { if (revision === ticket) fetching.value.delete(id) }
}
function refresh() {
  revision++
  page.value = 1
  fetching.value.clear()
  branches.value.clear()
  expanded.value.clear()
  void load()
}
onPageVisit(refresh)
function search() {
  const { keyword,level,status } = filters.value
  applied.value = { ...(keyword?.trim() && {keyword:keyword.trim()}), ...(level && {level}), ...(status && {status}) }
  refresh()
}
function toggle(row:Node) {
  if (expanded.value.delete(row.id)) return
  expanded.value.add(row.id)
  if (!branches.value.has(row.id)) void load(row.id)
}
const detail = ref<Region>()
function inspect(id:string) {
  void perform(async () => { detail.value = await request<Region>('/regions/' + encodeURIComponent(id)) })
}
function synced() {
  filters.value = {}
  search()
}
</script>
<template>
  <PageHeader :title="t('regions.title')">
    <template #actions>
      <RegionSync v-if="session.allowed('settings.manage')" ref="sync" :provinces="provinces" @synced="synced" />
      <el-button :icon="Refresh" :aria-label="t('common.refresh')" :disabled="busy" @click="refresh">{{ t('common.refresh') }}</el-button>
    </template>
  </PageHeader>
  <section class="panel">
    <form class="toolbar" @submit.prevent="search">
      <el-input v-model="filters.keyword" clearable maxlength="100" :placeholder="t('regions.search')" :aria-label="t('regions.search')" />
      <AdaptiveSelect v-model="filters.level" clearable :placeholder="t('regions.level')" :aria-label="t('regions.level')">
        <el-option v-for="level in 4" :key="level" :label="t('regions.'+level)" :value="level" />
      </AdaptiveSelect>
      <SysDict v-model="filters.status" numeric clearable mode="select" code="common_status" :aria-label="t('common.status')" :placeholder="t('records.allStatus')" />
      <div class="inline-actions filter-actions">
        <el-button :icon="Search" type="primary" native-type="submit">{{ t('common.search') }}</el-button>
        <el-button :icon="RefreshRight" @click="filters={}; search()">{{ t('common.reset') }}</el-button>
      </div>
    </form>
    <ListQueryError :error="error" retryable @retry="refresh" />
    <AdaptiveTable :data="visible" row-key="id" v-loading="fetching.has('0')" data-card-below="780">
      <template v-if="emptyRoot && sync" #empty>
        <div class="region-empty">
          <TableEmpty />
          <el-button type="primary" :icon="Refresh" @click="sync?.show()">{{ sync.label }}</el-button>
        </div>
      </template>
      <el-table-column :label="t('common.name')" min-width="204">
        <template #default="{row}">
          <div class="region" :style="{paddingInlineStart:flat?'0':(row.level-1)*18+'px'}">
            <button v-if="!flat && row.hasChildren" type="button" :aria-expanded="expanded.has(row.id)" :aria-label="t('facet.toggle',{name:row.name})"
              :disabled="fetching.has(row.id)" @click="toggle(row as Node)"><ArrowRight /></button>
            <span v-else-if="!flat" class="spacer" />
            <el-button link :icon="View" class="region-name" :disabled="busy" :title="row.name + ' · ' + t('common.detail')" @click="inspect(row.id)">{{ row.name }}</el-button>
          </div>
        </template>
      </el-table-column>
      <el-table-column prop="code" class-name="mono" :label="t('common.code')" min-width="126" />
      <el-table-column prop="shortName" :label="t('regions.short')" min-width="116" />
      <el-table-column :label="t('regions.level')" width="176"><template #default="{row}">{{ t('regions.'+row.level) }}</template></el-table-column>
      <el-table-column prop="sortNo" :label="t('common.sortOrder')" width="92" />
      <el-table-column :label="t('common.status')" width="108"><template #default="{row}"><SysDict code="common_status" :model-value="row.status" /></template></el-table-column>
    </AdaptiveTable>
    <ListPagination v-if="flat" :page="page" :size="size" :total="total" @change="page=$event" @size="size=$event; page=1" />
  </section>
  <PageDialog v-if="detail" :model-value="true" append-to-body align-center :title="t('regions.title') + ' · ' + t('common.detail')"
    width="min(520px,94vw)" @close="detail=undefined">
    <dl class="region-details">
      <dt>{{ t('regions.path') }}</dt><dd>{{ detail.ancestors?.map(item => item.name).join(' / ') || detail.name }}</dd>
      <dt>{{ t('common.name') }}</dt><dd>{{ detail.name }}</dd>
      <dt>{{ t('regions.short') }}</dt><dd>{{ detail.shortName || '—' }}</dd>
      <dt>{{ t('common.code') }}</dt><dd class="mono">{{ detail.code }}</dd>
      <dt>{{ t('regions.level') }}</dt><dd>{{ t('regions.' + detail.level) }}</dd>
      <dt>{{ t('common.status') }}</dt><dd><SysDict code="common_status" :model-value="detail.status" /></dd>
      <dt>{{ t('platform.remark') }}</dt><dd>{{ detail.remark || '—' }}</dd>
    </dl>
    <template #footer><el-button :icon="Close" @click="detail=undefined">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
<style scoped>
.region-empty .table-empty { min-block-size:0; padding:0 0 14px }
.region { display:flex; align-items:center; gap:5px }
.region-name.el-button { flex:0 1 auto; min-width:0; font-weight:600 }
.region-details { display:grid; grid-template-columns: minmax(0, 34%) minmax(0,1fr); gap:14px; overflow-wrap:anywhere }
.region-details dt { color:var(--muted) }
.region-details dd { margin:0 }
.region button[aria-expanded],.spacer { flex:none; width:24px; height:24px; display:grid; place-items:center; border-radius:6px }
.region button[aria-expanded]:hover { background:var(--hover) }
.region svg { width:14px }
.region [aria-expanded] svg { transition:transform var(--motion-fold) var(--ease-standard) }
.region [aria-expanded=true] svg { transform:rotate(90deg) }
</style>
