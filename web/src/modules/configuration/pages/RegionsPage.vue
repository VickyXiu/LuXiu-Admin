<script setup lang="ts">
import { RollbackIcon } from 'tdesign-icons-vue-next'
import { settingSource, useOverrides } from '../composables/useOverrides'
import { Button as TButton, Input as TInput, Option as TOption } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed, ref } from 'vue'
import { ChevronRightIcon as ArrowRight, CloseIcon as Close, RefreshIcon as Refresh, RefreshIcon as RefreshRight, SearchIcon as Search, BrowseIcon as View } from 'tdesign-icons-vue-next'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import TableEmpty from '../../../components/TableEmpty.vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import PageHeader from '../../../components/PageHeader.vue'
import { PageDialog } from '../../../components/PageOverlays'
import ListQueryError from '../../../components/ListQueryError.vue'
import ListPagination from '../../../components/ListPagination.vue'
import RegionSync from '../components/RegionSync.vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import SysDict from '../../../components/SysDict.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { displayError, request } from '../../../utils/apiClient'
import type { Region } from '../../../types/v1.generated'
import { onPageVisit } from '../../collaboration/composables/useActivity'
import { dictionaryChoices, t } from '../composables/messageStore'

type Node = Region & { id:string; name:string; level:number; parentId:string }
type Filter = { keyword?:string; level?:number; status?:number }
const session = useSessionStore()
const levels = computed(() => dictionaryChoices(session.dicts.region_level))
const levelName = (level?: number) => levels.value.find(item => Number(item.value) === level)?.label ?? '—'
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
const { busy, perform } = useRecordAction()
const { canReset, restore } = useOverrides(busy)
const source = computed(() => provinces.value[0] ?? branches.value.get('0')?.[0])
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
  return load()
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
  applied.value = {}
  provinces.value = []
  return refresh()
}
</script>
<template>
  <PageHeader :title="t('regions.title')">
    <template #actions>
      <template v-if="!session.isSystem">
        <span v-if="source" class="muted">{{ settingSource(source) }}</span>
        <t-button theme="default" variant="outline" :disabled="fetching.size > 0 || !canReset('regions',source)" @click="restore('regions',source,synced)">
          <template #icon><RollbackIcon /></template>{{ t('workspace.reset') }}
        </t-button>
      </template>
      <RegionSync v-if="session.allowed('settings.manage')" ref="sync" :provinces="provinces" @synced="synced" />
      <t-button theme="default" variant="outline" :aria-label="t('common.refresh')" :disabled="busy" @click="refresh"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    </template>
  </PageHeader>
  <section class="panel">
    <form class="toolbar" @submit.prevent="search">
      <t-input v-native-field v-model="filters.keyword" clearable :maxlength="100" :placeholder="t('regions.search')" :aria-label="t('regions.search')" />
      <AdaptiveSelect v-model="filters.level" clearable :placeholder="t('regions.level')" :aria-label="t('regions.level')">
        <t-option v-for="level in levels" :key="level.value" :label="level.label" :value="Number(level.value)" />
      </AdaptiveSelect>
      <SysDict v-model="filters.status" numeric clearable mode="select" code="common_status" :aria-label="t('common.status')" :placeholder="t('records.allStatus')" />
      <div class="inline-actions filter-actions">
        <t-button theme="primary" type="submit"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
        <t-button theme="default" variant="outline" @click="filters={}; search()"><template #icon><RefreshRight /></template>{{ t('common.reset') }}</t-button>
      </div>
    </form>
    <ListQueryError :error="error" retryable @retry="refresh" />
    <AdaptiveTable :data="visible" row-key="id" :loading="fetching.has('0')" data-card-below="780">
      <template v-if="emptyRoot && sync" #empty>
        <div class="region-empty">
          <TableEmpty />
          <t-button theme="primary" @click="sync?.show()"><template #icon><Refresh /></template>{{ sync.label }}</t-button>
        </div>
      </template>
      <RecordColumn :title="t('common.name')" min-width="204">
        <template #default="{row}">
          <div class="region" :style="{paddingInlineStart:flat?'0':(row.level-1)*16+'px'}">
            <button v-if="!flat && row.hasChildren" type="button" :aria-expanded="expanded.has(row.id)" :aria-label="t('facet.toggle',{name:row.name})"
              :disabled="fetching.has(row.id)" @click="toggle(row as Node)"><ArrowRight /></button>
            <span v-else-if="!flat" class="spacer" />
            <t-button theme="default" variant="text" class="region-name" :disabled="busy" :title="row.name + ' · ' + t('common.detail')" @click="inspect(row.id)"><template #icon><View /></template>{{ row.name }}</t-button>
          </div>
        </template>
      </RecordColumn>
      <RecordColumn col-key="code" class-name="mono" :title="t('common.code')" min-width="126" />
      <RecordColumn col-key="shortName" :title="t('regions.short')" min-width="116" />
      <RecordColumn :title="t('regions.level')" width="176"><template #default="{row}">{{ levelName(row.level) }}</template></RecordColumn>
      <RecordColumn col-key="sortNo" :title="t('common.sortOrder')" width="92" />
      <RecordColumn :title="t('common.status')" width="108"><template #default="{row}"><SysDict code="common_status" :model-value="row.status" /></template></RecordColumn>
    </AdaptiveTable>
    <ListPagination v-if="flat" :page="page" :size="size" :total="total" @change="page=$event" @size="size=$event; page=1" />
  </section>
  <PageDialog v-if="detail" :model-value="true" align-center :title="t('regions.title') + ' · ' + t('common.detail')"
    width="min(520px,94vw)" @close="detail=undefined">
    <dl class="region-details">
      <dt>{{ t('regions.path') }}</dt><dd>{{ detail.ancestors?.map(item => item.name).join(' / ') || detail.name }}</dd>
      <dt>{{ t('common.name') }}</dt><dd>{{ detail.name }}</dd>
      <dt>{{ t('regions.short') }}</dt><dd>{{ detail.shortName || '—' }}</dd>
      <dt>{{ t('common.code') }}</dt><dd class="mono">{{ detail.code }}</dd>
      <dt>{{ t('regions.level') }}</dt><dd>{{ levelName(detail.level) }}</dd>
      <dt>{{ t('common.status') }}</dt><dd><SysDict code="common_status" :model-value="detail.status" /></dd>
      <dt>{{ t('platform.remark') }}</dt><dd>{{ detail.remark || '—' }}</dd>
    </dl>
    <template #footer><t-button theme="default" variant="outline" @click="detail=undefined"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
<style scoped>
.region-empty .table-empty { min-block-size:0; padding:0 0 16px }
.region { display:flex; align-items:center; gap:4px }
.region-name.t-button { flex:0 1 auto; min-width:0; height:auto; min-height:var(--td-comp-size-m); padding-inline:4px; font-weight:600; white-space:normal; overflow-wrap:anywhere }
.region-details { display:grid; margin:0; grid-template-columns: minmax(0, 34%) minmax(0,1fr); gap:16px; overflow-wrap:anywhere }
.region-details dt { color:var(--muted) }
.region-details dd { margin:0 }
.region button[aria-expanded],.spacer { flex:none; width:24px; height:24px; display:grid; place-items:center; border-radius:6px }
.region button[aria-expanded]:hover { background:var(--hover) }
.region svg { width:16px; height:16px }
.region [aria-expanded] svg { transition:transform var(--motion-fold) var(--ease-standard) }
.region [aria-expanded=true] svg { transform:rotate(90deg) }
</style>
