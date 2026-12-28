<script setup lang="ts">
import { computed, onActivated, onDeactivated, ref, watch } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { ElAlert, ElButton, ElEmpty, ElIcon, ElLoadingDirective as vLoading } from 'element-plus'
import { Files, Folder, Refresh, RefreshRight, Search } from '@element-plus/icons-vue'
import PageHeader from '../../components/PageHeader.vue'
import ClearableInput from '../../components/ClearableInput.vue'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import { useMainListRoom } from '../../hooks/useViewportRoom'
import type { OaVersion } from '../../types/v1.generated'
import { collectPaginatedItems, displayError, request, type PageResponse } from '../../utils/apiClient'
import { queryClient, queryScope } from '../../utils/queryClient'
import { useSessionStore } from '../identity/stores/sessionStore'
import { dictionaryLabel, localeState, t } from '../localization/messages'
import OfflineIcon from '../menu/OfflineIcon.vue'
import StartDialog from './StartDialog.vue'

const session = useSessionStore()
const keyword = ref('')
const searchTerm = ref('')
const category = ref<string>()
const selected = ref<string>()
const list = ref<HTMLElement>()
useMainListRoom(() => list.value)
const active = ref(true)
onActivated(() => { active.value = true })
onDeactivated(() => { active.value = false })

// 可发起接口只返回分页清单。按关键词取齐授权范围，再统计各分类，避免页码影响数量。
const { data, error, isFetching: loading, refetch } = useQuery({
  queryKey: computed(() => ['oa-available', queryScope.value, localeState.code, searchTerm.value] as const),
  enabled: active, gcTime: 0,
  queryFn: ({ signal, queryKey }) => collectPaginatedItems<OaVersion>((page, pageSize) =>
    request<PageResponse<OaVersion>>('/oa/definitions/available', { signal, query: { page, pageSize, keyword: queryKey[3] } }),
    undefined, session.pagination.maxSize),
}, queryClient)

const categoryCode = (item: OaVersion) => item.category?.trim() ?? ''
const categories = computed(() => {
  const entries = new Map<string, { label: string; items: OaVersion[] }>()
  for (const option of session.dicts.oa_process_category ?? []) {
    if (Number(option.status) === 2) continue
    entries.set(String(option.value), { label: dictionaryLabel('oa_process_category', option), items: [] })
  }
  for (const item of data.value ?? []) {
    const code = categoryCode(item)
    if (!entries.has(code)) entries.set(code, { label: code || t('oa.uncategorized'), items: [] })
    entries.get(code)!.items.push(item)
  }
  return entries
})
const { visible, pagination } = useLocalPagination(() => category.value === undefined
  ? Array.from(categories.value.values()).flatMap(group => group.items)
  : categories.value.get(category.value)?.items, [category, searchTerm])
const groups = computed(() => {
  const grouped = new Map<string, OaVersion[]>()
  for (const item of visible.value) {
    const code = categoryCode(item)
    if (!grouped.has(code)) grouped.set(code, [])
    grouped.get(code)!.push(item)
  }
  return grouped
})
const icons = ['ri:file-edit-line', 'ri:file-list-3-line', 'ri:file-text-line', 'ri:article-line']
function search(reset = false) {
  if (reset) { keyword.value = ''; category.value = undefined }
  const value = keyword.value.trim()
  if (value === searchTerm.value) void refetch()
  searchTerm.value = value
  pagination.value.onChange(1)
}
watch(visible, () => { if (list.value) list.value.scrollTop = 0 })
</script>
<template>
  <PageHeader :title="t('menu.oa.start')" :intro="session.inOriginTenant ? t('oa.startHint') : undefined">
    <template #actions>
      <el-button :icon="Refresh" :loading="loading" @click="refetch()">{{ t('common.refresh') }}</el-button>
    </template>
  </PageHeader>
  <ListQueryError :error="error ? displayError(error) : ''" retryable @retry="refetch()" />
  <section class="panel oa-launch">
    <div class="start-toolbar">
      <div class="category-pills" role="group" :aria-label="t('oa.category')">
        <el-button round :icon="Files" :aria-pressed="category === undefined" @click="category = undefined">
          {{ t('oa.allCategories') }} <span class="count">{{ data?.length ?? 0 }}</span>
        </el-button>
        <el-button v-for="[code, group] in categories" :key="code" round :icon="Folder"
          :aria-pressed="category === code" @click="category = code">
          {{ group.label }} <span class="count">{{ group.items.length }}</span>
        </el-button>
      </div>
      <form class="start-filters" role="search" @submit.prevent="search()">
        <ClearableInput v-model="keyword" :placeholder="t('common.searchNameCode')" :aria-label="t('common.searchNameCode')"
          @clear="search()" />
        <el-button type="primary" :icon="Search" native-type="submit">{{ t('common.search') }}</el-button>
        <el-button :icon="RefreshRight" @click="search(true)">{{ t('common.reset') }}</el-button>
      </form>
    </div>
    <div ref="list" v-loading="loading" class="workflow-list">
      <el-alert v-if="!session.inOriginTenant" type="warning" show-icon :closable="false" :title="t('oa.localAccountRequired')" />
      <section v-for="[code, items] in groups" :key="code" class="workflow-group">
        <h2>{{ categories.get(code)?.label }} <span class="count">{{ categories.get(code)?.items.length }}</span></h2>
        <div class="workflow-grid">
          <el-button v-for="(item,index) in items" :key="item.id" class="workflow" :disabled="!session.inOriginTenant || !item.definitionId"
            @click="selected = item.definitionId">
            <span class="workflow-top">
              <el-icon class="workflow-icon"><OfflineIcon :name="icons[index % icons.length]" /></el-icon>
              <span v-if="item.versionNo != null" class="version" :title="t('oa.processVersion')">v{{ item.versionNo }}</span>
            </span>
            <span class="workflow-label">
              <strong>{{ item.name }}</strong>
              <code :title="item.code || undefined">{{ item.code || '—' }}</code>
            </span>
            <span class="workflow-foot">
              <span>{{ t('oa.launch.' + item.bindingMode, {}, '—') }}</span>
              <span class="launch-link">{{ t('oa.startNow') }}<el-icon><OfflineIcon name="ri:arrow-right-line" /></el-icon></span>
            </span>
          </el-button>
        </div>
      </section>
      <el-empty v-if="!loading && !error && !groups.size" :description="t('oa.noAvailable')" />
    </div>
  </section>
  <ListPagination v-bind="pagination" />
  <StartDialog v-if="selected" :definition-id="selected" @close="selected=undefined" @saved="selected=undefined" />
</template>
<style scoped>
.oa-launch { display:flex; min-height:0; min-width:0; flex:1; flex-direction:column }
.start-toolbar, .category-pills, .start-filters { display:flex; align-items:center; gap:8px; min-width:0; flex-wrap:wrap }
.start-toolbar { padding:var(--panel-inset); border-bottom:1px solid var(--hair); gap:var(--gap); justify-content:space-between }
.category-pills { flex:1 1 360px; gap:6px; max-height:160px; overflow:auto; padding:3px; margin:-3px }
.category-pills .el-button {
  margin:0;
  padding:4px 11px;
  min-height:calc(29px + var(--density-step));
  border-radius:999px;
  font-size:12px;
  color:var(--muted);
}
.category-pills .el-button[aria-pressed=true], .category-pills .el-button:hover {
  color:var(--accent);
  background:var(--tint);
  border-color:color-mix(in srgb,var(--action) 30%,var(--border));
}
.category-pills .count { margin-inline-start:5px; font-size:11px; font-weight:500 }
.start-filters { flex:0 1 auto; margin-inline-start:auto; max-width:100% }
.start-filters .el-input { flex:1 1 186px; width:200px; min-width:0 }
.workflow-list { min-height:0; overflow:auto; padding:var(--panel-inset); color:var(--muted) }
.workflow-group + .workflow-group, .el-alert + .workflow-group { margin-top:calc(8px + var(--panel-inset)) }
.workflow-group h2 {
  display:flex; gap:8px; align-items:center; font-size:14px; font-weight:600; color:var(--ink);
  margin:0 0 var(--gap); overflow-wrap:anywhere;
}
.workflow-group h2::before { content:""; width:3px; height:14px; border-radius:2px; flex:none; background:var(--action) }
.workflow-group .count, .version { font-size:12px; line-height:1.5; padding:1px 7px; border-radius:6px; background:var(--sub); color:var(--muted) }
.workflow-grid { display:grid; grid-template-columns:repeat(auto-fill,minmax(min(240px,100%),1fr)); gap:var(--gap) }
.workflow-grid .workflow {
  --tone:var(--accent);
  width:100%;
  min-width:0;
  margin:0;
  height:auto;
  padding:var(--panel-inset);
  text-align:start;
  border:1px solid var(--border);
  border-radius:12px;
  background:var(--panel);
  white-space:normal;
  box-shadow:0 2px 5px rgb(20 30 50 / 3%);
  transition:transform var(--motion-fast), border-color var(--motion-fast), box-shadow var(--motion-fast);
}
.workflow-grid .workflow:not(:disabled):is(:hover,:focus-visible) {
  transform:translateY(-2px);
  border-color:var(--action);
  box-shadow:0 8px 20px -8px color-mix(in srgb,var(--action) 22%,transparent);
}
.workflow-grid .workflow:disabled { opacity:.68 }
.workflow :deep(> span) { display:flex; flex-direction:column; align-items:stretch; width:100%; min-width:0; height:100%; gap:var(--gap) }
.workflow-top, .workflow-foot, .launch-link { display:flex; justify-content:space-between; align-items:center; gap:4px }
.workflow-top { align-items:flex-start }
.workflow:nth-child(4n+2) { --tone:#2765c8 }
[data-mode=dark] .workflow:nth-child(4n+2) { --tone:#82baff }
.workflow:nth-child(4n+3) { --tone:var(--warning) }
.workflow:nth-child(4n) { --tone:var(--good) }
.workflow-icon {
  flex:none;
  font-size:21px;
  width:42px;
  height:42px;
  border-radius:11px;
  color:var(--tone);
  background:linear-gradient(135deg,color-mix(in srgb,currentColor 5%,var(--panel)),color-mix(in srgb,currentColor 13%,var(--panel)));
  border:1px solid color-mix(in srgb,currentColor 20%,var(--panel));
}
.version { border:1px solid var(--hair); font-weight:500 }
.workflow-label { min-width:0; flex:1; color:var(--ink); overflow-wrap:anywhere }
.workflow-label strong { font-size:15px; font-weight:600; line-height:1.45 }
.workflow-label code {
  display:block;
  margin-top:3px;
  color:var(--quiet);
  font:12px/1.5 ui-monospace,Consolas,monospace;
  white-space:nowrap;
  overflow:hidden;
  text-overflow:ellipsis;
}
.workflow-foot { border-top:1px dashed var(--border); padding-top:10px; font-weight:400; font-size:12px; color:var(--muted); flex-wrap:wrap }
.launch-link { margin-inline-start:auto; font-weight:600; color:var(--accent) }
@media(max-width:860px) {
  .start-filters { width:100%; display:grid; grid-template-columns:minmax(0,1fr) auto auto; gap:6px }
  .start-filters .el-input { width:100% }
  .start-filters .el-button { padding-inline:9px }
  .category-pills { max-height:116px }
}
@media(max-width:360px) {
  .start-filters { grid-template-columns:repeat(2,minmax(0,1fr)) }
  .start-filters .el-input { grid-column:1/-1 }
}
</style>
