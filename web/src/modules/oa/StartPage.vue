<script setup lang="ts">
import { readableOaName } from './options'
import { Alert as TAlert, Button as TButton, Empty as TEmpty, LoadingDirective as vLoading } from 'tdesign-vue-next'
import { computed, onActivated, onDeactivated, ref, watch } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { FileCopyIcon as Files, FolderIcon as Folder, RefreshIcon as Refresh, RollbackIcon as RefreshRight, SearchIcon as Search } from 'tdesign-icons-vue-next'
import PageHeader from '../../components/PageHeader.vue'
import ClearableInput from '../../components/ClearableInput.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { useViewportRoom } from '../../hooks/useViewportRoom'
import type { OaVersion } from '../../types/v1.generated'
import { collectPaginatedItems, displayError, request, type PageResponse } from '../../utils/apiClient'
import { queryClient, queryScope } from '../../utils/queryClient'
import { useSessionStore } from '../identity/stores/sessionStore'
import { localeState, t } from '../localization/messages'
import OfflineIcon from '../menu/OfflineIcon.vue'
import StartDialog from './StartDialog.vue'

const session = useSessionStore()
const keyword = ref('')
const searchLabel = computed(() => t('facet.search', { title:t('oa.workflow') }))
const searchTerm = ref('')
const category = ref<string>()
const selected = ref<string>()
const list = ref<HTMLElement>()
// 分组卡片属于入口画布，窄屏也只滚动卡片区，分类和搜索始终留在上方。
useViewportRoom(() => list.value, (el, { room }) => {
  el.style.height = Math.max(0, Math.floor(room)) + 'px'
})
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
    entries.set(String(option.value), { label: option.label?.trim() || '—', items: [] })
  }
  for (const item of data.value ?? []) {
    const code = categoryCode(item)
    if (!entries.has(code)) entries.set(code, { label: t('oa.uncategorized'), items: [] })
    entries.get(code)!.items.push(item)
  }
  return entries
})
const groups = computed(() => Array.from(categories.value)
  .filter(([code, group]) => group.items.length && (category.value === undefined || category.value === code)))
const icons = ['ri:file-edit-line', 'ri:file-list-3-line', 'ri:file-text-line', 'ri:article-line']
function search(reset = false) {
  if (reset) { keyword.value = ''; category.value = undefined }
  const value = keyword.value.trim()
  if (value === searchTerm.value) void refetch()
  searchTerm.value = value
  if (list.value) list.value.scrollTop = 0
}
watch(groups, () => { if (list.value) list.value.scrollTop = 0 })
</script>
<template>
  <PageHeader :title="t('menu.oa.start')" :intro="session.inOriginTenant ? t('oa.startHint') : undefined">
    <template #actions>
      <t-button theme="default" variant="outline" :loading="loading" @click="refetch()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    </template>
  </PageHeader>
  <ListQueryError :error="error ? displayError(error) : ''" retryable @retry="refetch()" />
  <section class="panel oa-launch min-w-0">
    <div class="start-toolbar flex min-w-0 flex-wrap items-center justify-between">
      <div class="category-pills flex min-w-0 flex-wrap items-center gap-1 overflow-auto" role="group" :aria-label="t('oa.category')">
        <t-button theme="default" variant="outline" shape="round" :aria-pressed="category === undefined" @click="category = undefined"><template #icon><Files /></template>
          {{ t('oa.allCategories') }} <span class="count">{{ data?.length ?? 0 }}</span>
        </t-button>
        <t-button theme="default" variant="outline" v-for="[code, group] in categories" :key="code" shape="round"
          :aria-pressed="category === code" @click="category = code"><template #icon><Folder /></template>
          {{ group.label }} <span class="count">{{ group.items.length }}</span>
        </t-button>
      </div>
      <form class="start-filters ms-auto flex min-w-0 max-w-full flex-wrap items-center gap-2" role="search" @submit.prevent="search()">
        <ClearableInput v-model="keyword" :placeholder="searchLabel" :aria-label="searchLabel"
          @clear="search()" />
        <t-button theme="primary" type="submit"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
        <t-button theme="default" variant="outline" @click="search(true)"><template #icon><RefreshRight /></template>{{ t('common.reset') }}</t-button>
      </form>
    </div>
    <div ref="list" v-loading="loading" class="workflow-list min-w-0 overflow-auto">
      <t-alert v-if="!session.inOriginTenant" theme="warning" :message="t('oa.localAccountRequired')" />
      <section v-for="[code, group] in groups" :key="code" class="workflow-group">
        <h2>{{ group.label }} <span class="count">{{ group.items.length }}</span></h2>
        <div class="workflow-grid">
          <t-button theme="default" variant="outline" v-for="(item,index) in group.items" :key="item.id" class="workflow" :disabled="!session.inOriginTenant || !item.definitionId"
            @click="selected = item.definitionId">
            <span class="workflow-icon inline-flex size-10 shrink-0 items-center justify-center rounded-lg"><OfflineIcon :name="icons[index % icons.length]" /></span>
            <span class="workflow-label">
              <strong>{{ readableOaName(item.definitionId,item.name) || '—' }}</strong>
            </span>
            <span class="workflow-foot flex flex-wrap items-center gap-1">
              <span class="launch-link ms-auto inline-flex items-center gap-1">{{ t('oa.startNow') }}<OfflineIcon name="ri:arrow-right-line" /></span>
            </span>
          </t-button>
        </div>
      </section>
      <t-empty v-if="!loading && !error && !groups.length" :description="t('oa.noAvailable')" />
    </div>
  </section>
  <StartDialog v-if="selected" :definition-id="selected" @close="selected=undefined" @saved="selected=undefined" />
</template>
<style scoped>
.start-toolbar { padding:var(--panel-inset); border-bottom:1px solid var(--hair); gap:var(--gap) }
.category-pills { flex:1 1 360px; max-height:160px; padding:4px; margin:-4px }
.category-pills .t-button {
  margin:0;
  padding:4px 12px;
  max-width:100%; height:auto; min-height:var(--td-comp-size-m); white-space:normal; overflow-wrap:anywhere;
  border-radius:999px;
  font-size:12px;
  color:var(--muted);
}
.category-pills .t-button[aria-pressed=false]:hover {
  color:var(--ink); background:var(--hover); border-color:var(--border);
}
.category-pills .t-button[aria-pressed=true] {
  color:var(--lx-accent-ink); background:var(--action); border-color:var(--action);
}
.category-pills .count { font-size:11px; font-weight:500 }
.start-filters .t-input__wrap { flex:1 1 186px; width:200px; min-width:0 }
.workflow-list { min-height:0; overscroll-behavior:contain; padding:var(--panel-inset); color:var(--muted) }
.workflow-group + .workflow-group, .t-alert + .workflow-group { margin-top:calc(8px + var(--panel-inset)) }
.workflow-group h2 {
  display:flex; gap:8px; align-items:center; font-size:14px; font-weight:600; color:var(--ink);
  margin:0 0 var(--gap); overflow-wrap:anywhere;
}
.workflow-group h2::before { content:""; width:4px; height:16px; border-radius:4px; flex:none; background:var(--action) }
.workflow-group .count { font-size:12px; line-height:1.5; padding:4px 8px; border-radius:6px; background:var(--sub); color:var(--muted) }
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
  transform:translateY(-4px);
  border-color:var(--action);
  box-shadow:0 8px 20px -8px color-mix(in srgb,var(--action) 22%,transparent);
}
.workflow-grid .workflow:disabled { opacity:.68 }
.workflow-grid .workflow :deep(.t-button__text) { display:flex; flex-direction:column; align-items:stretch; width:100%; min-width:0; height:100%; gap:var(--gap) }
.workflow:nth-child(4n+2) { --tone:#2765c8 }
[data-mode=dark] .workflow:nth-child(4n+2) { --tone:#82baff }
.workflow:nth-child(4n+3) { --tone:var(--warning) }
.workflow:nth-child(4n) { --tone:var(--good) }
.workflow-icon {
  font-size:20px;
  color:var(--tone);
  background:linear-gradient(135deg,color-mix(in srgb,currentColor 5%,var(--panel)),color-mix(in srgb,currentColor 13%,var(--panel)));
  border:1px solid color-mix(in srgb,currentColor 20%,var(--panel));
}
.workflow-label { min-width:0; flex:1; color:var(--ink); overflow-wrap:anywhere }
.workflow-label strong { font-size:15px; font-weight:600; line-height:1.45 }
.workflow-foot { border-top:1px dashed var(--border); padding-top:12px; font-weight:400; font-size:12px; color:var(--muted) }
.launch-link { font-weight:600; color:var(--accent) }
@media(max-width:860px) {
  .start-filters { width:100%; display:grid; grid-template-columns:minmax(0,1fr) auto auto; gap:8px }
  .start-filters .t-input__wrap { width:100% }
  .start-filters .t-button { padding-inline:8px }
  .category-pills { max-height:116px }
}
@media(max-width:360px) {
  .start-filters { grid-template-columns:repeat(2,minmax(0,1fr)) }
  .start-filters .t-input__wrap { grid-column:1/-1 }
}
</style>
