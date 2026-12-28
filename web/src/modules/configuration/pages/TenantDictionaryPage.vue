<script setup lang="ts">
import TableEmpty from '../../../components/TableEmpty.vue'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import ClearableInput from '../../../components/ClearableInput.vue'
import { computed, inject, reactive, onActivated, onBeforeUnmount, onDeactivated, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { Close, Collection, Plus, Refresh, RefreshRight, Search } from '@element-plus/icons-vue'
import { ElButton, ElMessage, ElMessageBox } from 'element-plus'
import { displayError, request, type Row } from '../../../utils/apiClient'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { useViewportRoom } from '../../../hooks/useViewportRoom'
import { useSessionStore } from '../../identity/stores/sessionStore'
import { t } from '../../localization/locale'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'

import RecordEditor from '../../directory/RecordEditor.vue'
import DirectoryPage from '../../directory/DirectoryPage.vue'
import ChangeRecord from '../../directory/ChangeRecord.vue'
import SysDict from '../../../components/SysDict.vue'
import { PageDialog as ElDialog } from '../../../components/PageOverlays'
import { pageStateKey } from '../../../hooks/workspaceState'
import { toggleDictionary } from '../../directory/dictionaryStatus'
import { builtin, isEnumDictionary, writable } from '../../directory/resources'
import { useRequestError } from '../../../hooks/useRequestError'

const showRequestError = useRequestError()

const history = ref<Row>()
const editor = ref<{ target?: Row }>()
const route = useRoute()
const session = useSessionStore()
const filters = reactive<Row>({ keyword: '' })
const { rows, size, page, total, loading, error, retryable, emptyText, load } =
  usePaginatedQuery(null, () => '/dict-types', () => filters)
const directory = ref<HTMLElement>()
const list = ref<HTMLElement>()
const height = ref<number>()
useViewportRoom(() => directory.value, (_, { room }) => { height.value = Math.max(280, room) })

const workspace = inject(pageStateKey, null)
const target = route.query.dictTypeId ?? route.query.typeId ?? route.params.id
const selectedId = ref(typeof target === 'string' && /^\d+$/.test(target) ? target : '')
watch(selectedId, id => {
  if (id && /^\d+$/.test(id)) void workspace?.replaceQuery?.({ dictTypeId:id, typeId:undefined })
})
// 深链不一定落在当前分页。目录外的目标置顶，避免为定位一行逐页扫描全库。
const pinned = ref<Row>()
const types = computed(() => pinned.value && !rows.value.some(row => String(row.id) === String(pinned.value?.id))
  ? [pinned.value, ...rows.value] : rows.value)
const selected = computed(() => types.value.find(row => String(row.id) === selectedId.value))
let intent = 0
let timer: ReturnType<typeof setTimeout> | undefined
const scheduled = ref(false)
const detailError = ref('')
const locating = ref(false)
const saving = ref(false)
const busy = computed(() => scheduled.value || loading.value || locating.value || saving.value)

function selectType(row: Row) {
  if (!busy.value && !editor.value) selectedId.value = String(row.id)
}
watch(selected, () => {
  const el = list.value
  const row = el?.querySelector<HTMLElement>('.current')
  if (el && row) {
    if (row.offsetTop < el.scrollTop) el.scrollTop = row.offsetTop
    else if (row.offsetTop + row.offsetHeight > el.scrollTop + el.clientHeight)
      el.scrollTop = row.offsetTop + row.offsetHeight - el.clientHeight
  }
}, { flush: 'post' })

async function readTypes(next = page.value, locate = '') {
  clearTimeout(timer)
  const requestId = ++intent
  scheduled.value = false
  detailError.value = ''
  locating.value = true
  try {
    await load(next)
    if (requestId !== intent) return
    pinned.value = undefined
    if (error.value) return
    const match = rows.value.find(row => String(row.id) === (locate || selectedId.value))
    if (locate && !match) {
      const detail = await request<Row>('/dict-types/' + encodeURIComponent(locate))
      if (requestId !== intent) return
      pinned.value = { ...detail, id: locate }
    }
    selectedId.value = String((match ?? pinned.value ?? rows.value[0])?.id ?? '')
    if (list.value && !match) list.value.scrollTop = 0
  } catch (problem) {
    if (requestId === intent) {
      detailError.value = displayError(problem as Error)
    }
  } finally {
    if (requestId === intent) locating.value = false
  }
}
function queueSearch() {
  clearTimeout(timer)
  intent++
  scheduled.value = true
  timer = setTimeout(() => readTypes(1), 220)
}
function reset() {
  filters.keyword = ''
  filters.status = undefined
  void readTypes(1)
}
onActivated(() => { if (scheduled.value) void readTypes(1) })
onDeactivated(() => clearTimeout(timer))
onBeforeUnmount(() => { clearTimeout(timer); intent++ })
onMounted(() => {
  const { typesKeyword, typesPage } = route.query
  if (typeof typesKeyword === 'string') filters.keyword = typesKeyword
  const start = Number(typesPage)
  void readTypes(Number.isSafeInteger(start) && start > 0 ? start : page.value, selectedId.value)
})
const canWrite = (row?: Row) => writable(session, 'dict-types', row)
async function saved(row: Row) {
  const id = editor.value?.target?.id ?? row.id
  if (!editor.value?.target) {
    filters.keyword = ''
    filters.status = undefined
    page.value = 1
  }
  editor.value = undefined
  await readTypes(page.value, id)
  try { await session.reloadDictionaries() } catch (e) { showRequestError(e) }
}
async function toggle(row: Row) {
  if (!canWrite(row) || builtin(row) || busy.value) return
  const epoch = session.epoch
  saving.value = true
  try {
    const action = t(row.status === 1 ? 'common.disable' : 'common.enable')
    await ElMessageBox.confirm(t('space.toggle', { action, name:row.name }), t('form.confirm'), { type:'warning' })
    if (session.epoch !== epoch) return
    await toggleDictionary(session, row)
    ElMessage.success(t('common.saved'))
    await readTypes(page.value, selectedId.value)
    await session.reloadDictionaries()
  } catch (e) { showRequestError(e) }
  finally { saving.value = false }
}
async function remove(row: Row) {
  if (!canWrite(row) || builtin(row) || busy.value) return
  saving.value = true
  try {
    await ElMessageBox.confirm(t('common.confirmDelete', { name: row.name }), t('common.deleteTitle'))
    await request('/dict-types/' + row.id, { method: 'DELETE' })
    await readTypes()
    await session.reloadDictionaries()
  } catch (e) { showRequestError(e) }
  finally { saving.value = false }
}
</script>
<template>
  <div class="dictionary-layout">
    <aside ref="directory" class="panel directory" :style="{ '--available': height && height + 'px' }" :aria-label="t('facet.types')">
      <header>
        <h1>{{ t('facet.types') }}</h1>
        <el-button v-if="canWrite()" type="primary" :icon="Plus" :disabled="busy" @click="editor = {}">{{ t('common.add') }}</el-button>
        <el-button :icon="Refresh" :loading="loading" :disabled="busy" :aria-label="t('common.refresh')" @click="readTypes(page, selectedId)">{{ t('common.refresh') }}</el-button>
      </header>
      <form class="facet-search" @submit.prevent="readTypes(1)">
        <ClearableInput v-model="filters.keyword" :prefix-icon="Search" :aria-label="t('dictionary.typeName')"
          :placeholder="t('common.searchNameCode')" @update:model-value="queueSearch" />
        <SysDict v-model="filters.status" code="common_status" mode="select" numeric clearable
          :placeholder="t('records.allStatus')" :aria-label="t('dictionary.status')" @change="readTypes(1)" />
        <el-button :icon="RefreshRight" text @click="reset">{{ t('common.reset') }}</el-button>
      </form>
      <ListQueryError :error="error || detailError" :retryable="retryable || !!detailError" @retry="readTypes(page, selectedId)" />
      <div ref="list" class="types" :aria-busy="busy">
        <TableEmpty v-if="!types.length" :text="emptyText" />
        <div v-for="row in types" :key="row.id" class="type-row" :class="{ current: row === selected }">
          <button type="button" class="choose" :aria-pressed="row === selected" :data-id="row.id" :disabled="busy" @click="selectType(row)">
            <strong><Collection class="action-glyph" aria-hidden="true" />{{ row.name }}<span v-if="isEnumDictionary(row)" class="token enum-badge"
              :title="t('dictionary.enumReadOnly')">{{ t('dictionary.enum') }}</span></strong>
            <small>{{ t('space.sysFlag') }} · {{ t(row.sysFlag === 'Y' ? 'common.yes' : 'common.no') }} / {{ t('space.isTenant') }} · {{ t(row.isTenant === 'Y' ? 'common.yes' : 'common.no') }}</small>
            <small>{{ row.code }}</small>
          </button>
          <RowStatusSwitch class="type-status" :value="row.status" :name="row.name" :writable="canWrite(row)"
            :disabled="busy || builtin(row)" :toggle="() => toggle(row)" />
          <div class="type-actions">
            <TableActionIcon action="history" :label="t('space.changes')" @click="history = row" />
            <TableActionIcon v-if="canWrite(row)" action="edit" :label="t('common.edit')" :disabled="busy" @click="editor = { target: row }" />
            <TableActionIcon v-if="canWrite(row)" action="delete" :label="t('common.delete')" :disabled="busy || builtin(row)" @click="remove(row)" />
          </div>
        </div>
      </div>
      <ListPagination compact :disabled="busy" :total="total" :size="size" :page="page" @change="readTypes" />
    </aside>
    <section class="items" :aria-label="t('configuration.dictionaryItems.title')">
      <DirectoryPage v-if="selected" :key="selectedId" resource="dict-items" :dictionary="selected" />
      <TableEmpty v-else class="panel" :text="emptyText" />
    </section>
  </div>
  <RecordEditor v-if="editor" resource="dict-types" v-bind="editor" @saved="saved" @close="editor = undefined" />
  <el-dialog :model-value="!!history" :title="history?.name" width="min(540px,94vw)" @close="history = undefined">
    <ChangeRecord v-if="history" :row="history" />
    <template #footer><el-button :icon="Close" @click="history = undefined">{{ t('common.close') }}</el-button></template>
  </el-dialog>
</template>

<style scoped>
.dictionary-layout { display: grid; grid-template-columns: clamp(280px, 23%, 320px) minmax(0, 1fr); gap: var(--gap); align-items: start; }
.directory { display: flex; flex-direction: column; block-size: var(--available); min-block-size: 0; }
.directory header, .type-actions { display: flex; align-items: center; gap: 4px; flex-wrap: wrap; }
.directory header { padding: 10px; }
.directory h1 { margin-inline-end: auto; font-size: 17px; }
.facet-search { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 6px; padding: 0 10px 8px; }
.facet-search > :first-child { grid-column: 1 / -1; }
.types:has(> .table-empty) { display: grid; align-items: center; }
.types { flex: 1; position: relative; overflow-y: auto; padding: 0 6px; }
.type-row { position: relative; display: flex; flex-wrap: wrap; align-items: center; padding: 5px 6px; border-radius: 9px; gap: 6px; }
.type-row:hover { background: var(--hover); }
.type-row.current { background: var(--tint); color: var(--accent); }
.choose { display: grid; flex: 1 1 104px; min-width: 0; gap: 2px; overflow-wrap: anywhere; text-align: start; }
.choose::before { content: ''; position: absolute; inset: 0; }
.choose small { color: var(--muted); }
.enum-badge { vertical-align: middle; margin: 0; margin-inline-start: 6px; padding: 1px 6px; border-radius: 6px; font-size: 11px; font-weight: 600; white-space: nowrap; }
.type-actions { position: relative; flex-wrap: nowrap; gap: 6px; margin-inline-start: auto; }
.type-status { position: relative; }
.directory > .pager { padding-inline: 10px; border: 0; border-block-start: 1px solid var(--hair); border-radius: 0 0 var(--radius) var(--radius); }
.items { min-width: 0; overflow-wrap: anywhere; }
@media (width > 900px) {
  .items:has(> .table-empty) { align-self: stretch; }
  .items > .table-empty { height: 100%; }
}
@media (max-width: 900px) {
  .dictionary-layout { grid-template-columns: minmax(0, 1fr); }
  .directory { block-size: auto; }
  .types { flex: auto; max-block-size: clamp(108px, 25dvh, 240px); }
  .types:has(> .table-empty) { max-block-size: none; }
}
</style>
