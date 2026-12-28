<script setup lang="ts">
import TableEmpty from '../../components/TableEmpty.vue'
import { computed, ref, watch } from 'vue'
import { createReusableTemplate } from '@vueuse/core'
import { ElButton, ElInput, ElMessage, ElMessageBox, ElTooltip } from 'element-plus'
import { Check, Close, Collection, EditPen, List, Plus, Promotion, Search, Warning } from '@element-plus/icons-vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { PageDialog } from '../../components/PageOverlays'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { mainListHeight, useViewportRoom } from '../../hooks/useViewportRoom'
import { usePageGuard } from '../../hooks/workspaceState'
import { confirmFormClose } from '../../hooks/useUnsavedForm'
import { useRequestError } from '../../hooks/useRequestError'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { languageLabel, useBundleDrafts } from './useBundleDrafts'
import { builtInText, effectiveText, bundleTerms, isBuiltInKey, matchesTerm, type BundleLanguage, type Term, type TermStatus } from './bundleTerms'

const props = defineProps<{ code?: string; languages?: BundleLanguage[]; languageName?: string }>()
const [DefineActions, BundleActions] = createReusableTemplate()
const emit = defineEmits<{ changed: [] }>()
const { drafts, primary, ordered, loading, failure, load, writeKey, includeInactive, retry,
  pending, publish, unknown } = useBundleDrafts(props)
const incomplete = computed(() => loading.value || !!failure.value)
const pendingNames = computed(() => pending.value.map(languageLabel).join(' · '))
const publishError = ref('')
const keyword = ref('')
const status = ref<TermStatus | 'all'>('all')
const filterIcons = { all: List, builtin: Collection, custom: EditPen, missing: Warning }
const statuses = ['all','builtin','custom','missing'] as const
const editor = ref<{
  row?: Term
  key: string
  initial: Record<string,string>
  values: Record<string,string>
  done: string[]
  errors: string[]
  attempted: boolean
}>()
const failedReset = ref<{ row: Term; message: string }>()
const busy = ref(false)
const confirming = ref(false)
const showError = useRequestError()
const page = ref(1)
const size = ref(useSessionStore().pagination.defaultSize)
const table = ref<HTMLElement>()
const narrow = ref(false)
const combined = computed(() => !props.code || narrow.value)
useViewportRoom(() => table.value, (el, { room, width }) => {
  narrow.value = width > 0 && width <= 820
  const fill = !props.code && mainListHeight(el, room)
  el.style.setProperty('--list-room', (fill || Math.max(240, Math.floor(room))) + 'px')
  el.classList.toggle('fill-list', !!fill)
})
const catalog = computed(() => bundleTerms(ordered.value,drafts))
const filtered = computed(() => {
  const search = keyword.value.trim().toLowerCase()
  const matches = catalog.value.terms.filter(row => matchesTerm(row, status.value, search))
  // 短键可能同时匹配多页译文，精确匹配的词条始终定位到首行。
  const exact = search ? matches.findIndex(row => row.key === keyword.value.trim()) : -1
  if (exact > 0) matches.unshift(...matches.splice(exact, 1))
  return matches
})
const currentPage = computed(() => Math.min(page.value, Math.max(1, Math.ceil(filtered.value.length / size.value))))
const rows = computed(() => filtered.value.slice((currentPage.value - 1) * size.value, currentPage.value * size.value))
const keyError = computed(() => {
  const key = editor.value?.key.trim()
  if (!key) return t('form.required', { label: t('wave.term') })
  if (!/^[a-zA-Z][\w.-]{0,159}$/.test(key) ||
      key.split('.').some(part => !part || ['__proto__','prototype','constructor'].includes(part))) {
    return t('bundle.invalidKey')
  }
  // 部分成功后只跳过本次已经写入的语种，仍检查其他语种的并发同名键。
  const done = editor.value?.done ?? []
  if (isBuiltInKey(key)) return t('bundle.duplicateKey')
  for (const [code, snapshot] of drafts) {
    if (!done.includes(code) && Object.hasOwn(snapshot.texts ?? {},key)) return t('bundle.duplicateKey')
  }
  return ''
})
function dirty() {
  const form = editor.value
  return !!(form && ((!form.row && form.key) ||
    Object.keys(form.values).some(code => form.values[code] !== form.initial[code])))
}
usePageGuard(dirty, () => busy.value || confirming.value)

async function canLeave() {
  if (busy.value || confirming.value) return false
  confirming.value = true
  try { return await confirmFormClose(dirty(), false) }
  finally { confirming.value = false }
}
defineExpose({ canLeave, loading, editing: () => !!editor.value || busy.value || loading.value })

function navigate(next = 1) {
  page.value = next
  if (table.value) table.value.scrollTop = 0
}
function edit(row?: Term) {
  const initial = Object.fromEntries(ordered.value.map(({code}) => [code, row ? effectiveText(code,row.key,drafts.get(code)?.texts) : '']))
  editor.value = { row, key: row?.key ?? '', initial, values: {...initial}, done: [], errors: [], attempted: false }
}
function cancel() {
  if (!busy.value) editor.value = undefined
}
function partial(successes: string[], errors: string[]) {
  return t('bundle.partial', { success: successes.join(', ') || '—', failed: errors.join(' / ') })
}
async function commit() {
  const form = editor.value
  if (!form || busy.value || loading.value) return
  form.attempted = true
  const key = form.key.trim()
  if (!form.row && keyError.value) return
  if ((!form.row || form.row.customKey) && !form.values[primary.value.code]?.trim()) return
  busy.value = true
  try {
    if (!form.row && !await includeInactive()) return
    if (failure.value || (!form.row && keyError.value)) return
    const updates = new Map<string,string>()
    for (const { code } of ordered.value) {
      if (form.done.includes(code)) continue
      const value = form.values[code].trim()
      const baseline = builtInText(code,key)
      const actual = effectiveText(code,key,drafts.get(code)?.texts)
      if ((value || baseline) !== actual) updates.set(code, value === baseline ? '' : value)
    }
    const { successes, errors } = await writeKey(key, updates)
    form.done.push(...successes)
    form.errors = errors
    if (successes.length) emit('changed')
    if (errors.length) return
    if (!form.row) {
      keyword.value = key
      status.value = 'all'
      navigate()
    }
    editor.value = undefined
    if (form.done.length) {
      ElMessage.success({ message:t('common.saved'), grouping:true })
      await load()
    }
  } finally { busy.value = false }
}
async function deleteKey(row: Term) {
  if (busy.value || incomplete.value) return
  if (!row.customKey) return
  busy.value = true
  try {
    await ElMessageBox.confirm(t('bundle.deleteConfirm',{key:row.key}),
      t('bundle.deleteKey'), {
        type:'warning', confirmButtonClass: 'box-delete', confirmButtonText:t('common.delete'), cancelButtonText:t('common.cancel'),
      })
    if (!await includeInactive()) return
    const updates = new Map<string,string>()
    for (const lang of props.languages ?? ordered.value) {
      const texts = drafts.get(lang.code)?.texts
      if (texts && Object.hasOwn(texts,row.key)) updates.set(lang.code,'')
    }
    const { successes, errors } = await writeKey(row.key, updates)
    if (successes.length) emit('changed')
    if (errors.length) failedReset.value = { row, message: row.key + ' · ' + partial(successes,errors) }
    else {
      if (failedReset.value?.row.key === row.key) failedReset.value = undefined
      if (keyword.value === row.key) keyword.value = ''
      ElMessage.success({ message:t('common.saved'), grouping:true })
    }
    await load()
  } catch (error) { showError(error) }
  finally { busy.value = false }
}

async function publishChanges() {
  if (busy.value || loading.value || editor.value || !pending.value.length) return
  const targets = pending.value
  busy.value = true
  try {
    const names = targets.map(lang => languageLabel(lang) + ' · ' +
      t('wave.draftVersion',{version:drafts.get(lang.code)?.version})).join(' / ')
    await ElMessageBox.confirm(t('bundle.publishConfirm',{names}), t('common.publish'),
      { confirmButtonClass: 'box-publish', confirmButtonText:t('common.publish'), cancelButtonText:t('common.cancel') })
    const { successes, errors } = await publish(targets.map(lang => lang.code))
    publishError.value = errors.length ? partial(successes,errors) : ''
    if (successes.length) emit('changed')
    if (!errors.length) ElMessage.success(t('localization.published'))
  } catch (error) { showError(error) }
  finally { busy.value = false }
}
watch(() => props.languages, () => {
  if (!busy.value && !editor.value) void load()
}, { immediate:true })
</script>

<template>
  <DefineActions>
    <div class="bundle-top" :class="{ 'toolbar-actions': !code }">
      <span v-if="pending.length" class="pending-names" :title="pendingNames">{{ pendingNames }}</span>
      <div class="inline-actions bundle-actions">
        <el-button type="primary" :icon="Plus" :disabled="busy || incomplete" @click="edit()">{{ t('wave.addKey') }}</el-button>
        <el-button :icon="Promotion" class="publish" :disabled="busy || loading || !pending.length" @click="publishChanges">
          {{ t('bundle.publishChanges') }} ({{ pending.length }})
        </el-button>
      </div>
    </div>
  </DefineActions>
  <BundleActions v-if="code" />
  <section class="bundle-panel" :class="code ? 'bundle-embedded' : 'panel'">
    <ListQueryError v-if="failure" :error="t('bundle.incomplete') + ' ' + failure" retryable @retry="retry" />
    <ListQueryError v-if="unknown.size" :error="t('bundle.unknown',{codes:[...unknown].join(', ')})" retryable @retry="retry" />
    <ListQueryError v-if="publishError" :error="publishError" />
    <ListQueryError v-if="failedReset" :error="failedReset.message" :retryable="!busy && !incomplete"
      @retry="deleteKey(failedReset.row)" />
    <p v-if="!drafts.size && loading" :class="{ 'panel-body': !code }" role="status">{{ t('common.loading') }}</p>
    <div v-if="!code || drafts.size" class="toolbar bundle-tools">
      <template v-if="drafts.size">
        <div class="term-filters" role="group" :aria-label="t('common.status')">
          <el-button :icon="filterIcons[kind]" v-for="kind in statuses" :key="kind" :data-status="kind" :aria-pressed="status === kind"
            @click="status = kind; navigate()">
            {{ t(kind === 'missing' ? 'bundle.hasMissing' : 'bundle.'+kind) }} <strong>{{ kind === 'all' ? catalog.terms.length : catalog.counts[kind] }}</strong>
          </el-button>
        </div>
        <el-input v-model="keyword" clearable :prefix-icon="Search" :aria-label="t('bundle.search')" :placeholder="t('bundle.search')" @input="navigate()" />
      </template>
      <BundleActions v-if="!code" />
    </div>
    <template v-if="drafts.size">
      <div ref="table" class="term-list">
        <table class="term-matrix" :class="{ combined }" :style="{ '--languages': ordered.length }">
          <colgroup>
            <col class="key-col" />
            <col v-if="combined" />
            <template v-else><col v-for="lang in ordered" :key="lang.code" /></template>
            <col class="state-col" /><col class="action-col" />
          </colgroup>
          <thead>
            <tr>
              <th scope="col">{{ t('wave.term') }}</th>
              <th v-if="combined" scope="col">{{ t('bundle.translations') }}</th>
              <template v-else>
                <th v-for="lang in ordered" :key="lang.code" scope="col" :class="{ focused: code === lang.code }">
                  <span class="ellipsize" :title="languageLabel(lang)">{{ languageLabel(lang) }}</span>
                </th>
              </template>
              <th scope="col">{{ t('common.status') }}</th><th scope="col">{{ t('common.actions') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in rows" :key="row.key" :data-key="row.key" class="term-row"
              :class="{ highlighted: row.key === keyword.trim() && row.customKey }">
              <th scope="row">
                <el-tooltip placement="top" transition="el-zoom-in-bottom" :show-after="250">
                  <template #content><div class="translation-tip">{{ row.key }}</div></template>
                  <span class="term-key mono ellipsize">{{ row.key }}</span>
                </el-tooltip>
              </th>
              <td v-if="combined" class="translations">
                <div class="translation-grid">
                  <div v-for="(cell, i) in row.cells" :key="cell.code" class="translation-entry">
                    <span class="language-code mono ellipsize" :class="{ custom: cell.status === 'custom', focused: code === cell.code }"
                      :title="languageLabel(ordered[i])" dir="ltr">{{ cell.code }}</span>
                    <span v-if="!cell.status" :data-code="cell.code">—</span>
                    <span v-else-if="cell.status === 'missing'" :data-code="cell.code" class="badge" data-status="missing">
                      {{ t('bundle.missing') }}
                    </span>
                    <el-tooltip v-else placement="top" transition="el-zoom-in-bottom" :show-after="250">
                      <template #content><div class="translation-tip" dir="auto">{{ cell.value }}</div></template>
                      <span :data-code="cell.code" class="ellipsize" dir="auto">{{ cell.value }}</span>
                    </el-tooltip>
                  </div>
                </div>
              </td>
              <template v-else>
                <td v-for="cell in row.cells" :key="cell.code" :data-code="cell.code">
                  <span v-if="!cell.status">—</span>
                  <span v-else-if="cell.status === 'missing'" class="badge" data-status="missing">{{ t('bundle.missing') }}</span>
                  <el-tooltip v-else placement="top" transition="el-zoom-in-bottom" :show-after="250">
                    <template #content><div class="translation-tip">{{ cell.value }}</div></template>
                    <span class="ellipsize" :class="{ overridden: cell.status === 'custom' }">{{ cell.value }}</span>
                  </el-tooltip>
                </td>
              </template>
              <td>
                <div class="term-state">
                  <span v-for="kind in row.statuses" :key="kind" class="badge" :data-status="kind">
                    {{ t(kind === 'missing' ? 'bundle.hasMissing' : 'bundle.'+kind) }}
                  </span>
                </div>
              </td>
              <td>
                <div class="term-actions">
                  <TableActionIcon action="edit" :label="t('common.edit')" :disabled="busy || incomplete" @click="edit(row)" />
                  <TableActionIcon v-if="row.customKey" action="delete" :label="t('bundle.deleteKey')"
                    :disabled="busy || incomplete" @click="deleteKey(row)" />

                </div>
              </td>
            </tr>
          </tbody>
        </table>
        <TableEmpty v-if="!rows.length" />
      </div>
      <ListPagination :page="currentPage" :size="size" :total="filtered.length" @change="navigate" @size="size=$event; navigate()" />
    </template>
  </section>
  <PageDialog v-if="editor" :model-value="true" append-to-body width="min(560px,94vw)"
    :title="editor.row ? t('common.edit') + ' · ' + t('wave.term') : t('wave.addKey')" :close-on-click-modal="false" :before-close="cancel">
    <div class="term-editor">
      <div v-if="editor.row">{{ t('wave.term') }}<p class="mono">{{ editor.key }}</p></div>
      <label v-else>
        <span>{{ t('wave.term') }} <b aria-hidden="true">*</b></span>
        <el-input v-model="editor.key" placeholder="module.action" required :aria-label="t('wave.term')"
          :disabled="busy || !!editor.done.length" :aria-invalid="!!(editor.attempted && keyError)" />
        <Transition name="form-feedback">
          <small v-if="editor.attempted && keyError" role="alert">{{ keyError }}</small>
        </Transition>
      </label>
      <section v-for="lang in ordered" :key="lang.code" :data-language="lang.code">
        <header>
          <span>{{ languageLabel(lang) }}
            <b v-if="lang === primary && (!editor.row || editor.row.customKey)" aria-hidden="true">*</b>
          </span>
          <small v-if="!editor.values[lang.code]?.trim() && !builtInText(lang.code,editor.key)">{{ t('bundle.missing') }}</small>

        </header>
        <el-input v-model="editor.values[lang.code]" type="textarea" :rows="2" :placeholder="t('translation.content')"
          :aria-label="languageLabel(lang)" :disabled="busy || editor.done.includes(lang.code)"
          :required="lang === primary && (!editor.row || editor.row.customKey)" />
        <Transition name="form-feedback">
          <small v-if="editor.attempted && lang === primary && (!editor.row || editor.row.customKey) && !editor.values[lang.code]?.trim()" role="alert">
            {{ t('form.required', { label: languageLabel(lang) }) }}
          </small>
        </Transition>
      </section>
      <Transition name="form-feedback">
        <small v-if="editor.errors.length" role="alert">{{ partial(editor.done,editor.errors) }}</small>
      </Transition>
      <ListQueryError v-if="failure" :error="t('bundle.incomplete') + ' ' + failure" retryable @retry="retry" />
    </div>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="cancel">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Check" type="primary" :loading="busy" :disabled="incomplete" @click="commit">{{ t('form.confirm') }}</el-button>
    </template>
  </PageDialog>
</template>

<style scoped>
.bundle-panel { container-type: inline-size; min-width: 0; color: var(--ink); font-size: 13px; }
.bundle-top { display: flex; align-items: center; justify-content: flex-end; flex-wrap: wrap; min-width: 0; gap: 9px; }
.pending-names { color: var(--muted); font-size: 13px; max-width: min(28vw, 350px); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.bundle-actions > .el-button { margin: 0; }
.bundle-tools { justify-content: space-between; }
.bundle-embedded > .toolbar { margin: 0; padding-inline: 0; border: 0; background: transparent; }
.bundle-tools .el-input { flex: 1 1 230px; max-width: 350px; }
.term-filters { display: flex; flex-wrap: wrap; gap: 6px; }
.term-filters .el-button { padding: 6px 10px; font-variant-numeric: tabular-nums; }
.term-filters button strong { padding-inline-start: 6px; margin-inline-start: auto; }
.term-filters button:hover { background: var(--hover); }
.term-filters button[aria-pressed=true] { background: var(--tint); color: var(--accent); border-color: currentColor; }
.term-list { overflow: auto; max-block-size: var(--list-room, 49dvh); }
.term-list.fill-list { height: var(--list-room); }
.term-list:has(> .table-empty) { display: flex; flex-direction: column; max-block-size: none; }
.term-list > .table-empty { flex: 1; }
.language-code.focused { font-weight: bold; color: var(--accent); }
.term-matrix {
  --key-width: clamp(182px,22cqi,288px);
  --state-width: 178px;
  --action-width: 88px;
  width: 100%;
  min-width: calc(var(--key-width) + var(--languages) * 200px + var(--state-width) + var(--action-width));
  table-layout: fixed; border-collapse: separate; border-spacing: 0; text-align: start;
}
.key-col { width: var(--key-width); }
.state-col { width: var(--state-width); }
.action-col { width: var(--action-width); }
.term-matrix :is(th,td) { padding: 6px 8px; text-align: start; background: var(--row-bg,var(--panel)); }
.term-matrix th:first-child { position: sticky; inset-inline-start: 0; z-index: 1; }
.term-matrix thead th { position: sticky; top: 0; z-index: 2; background: var(--sub); font-weight: 510; color: var(--muted); padding-block: 7px; line-height: 1.45; height: 36px; }
.term-matrix thead th:first-child { z-index: 3; }
.term-matrix thead th:last-child { text-align: end; }
.term-matrix thead .focused { color: var(--accent); }
.term-row > * { border-block-start: 1px solid var(--hair); }
.term-row:hover { --row-bg: color-mix(in srgb,var(--accent) 4%,var(--panel)); }
.term-row.highlighted { --row-bg: color-mix(in srgb,var(--accent) 7%,var(--panel)); }
.term-key { font: 12px/1.6 ui-monospace, monospace; }
.ellipsize { display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.translation-tip { max-width: min(460px,80vw); max-height: 45dvh; overflow: auto; overflow-wrap: anywhere; white-space: pre-wrap; }
.term-state, .term-editor header { display: flex; align-items: center; flex-wrap: wrap; gap: 6px; }
.overridden::before { content: ''; display: inline-block; width: 6px; height: 6px; margin-inline-end: 6px; border-radius: 50%; background: var(--good); vertical-align: 2px; }
.badge { --tone: var(--muted); justify-self: start; font-size: 12px; padding: 3px 8px; border-radius: 6px; background: color-mix(in srgb,var(--tone) 10%,var(--panel)); }
.badge[data-status=custom] { --tone: var(--good); }
.badge[data-status=missing] { --tone: color-mix(in srgb,var(--warning) 75%,var(--ink)); }
.badge::before { content: ''; display: inline-block; width: 6px; height: 6px; border-radius: 50%; margin-inline-end: 6px; background: var(--tone); vertical-align: 2px; }
.term-actions { display: flex; justify-content: flex-end; gap: 3px; }
.term-editor { display: grid; gap: 14px; overflow-wrap: anywhere; }
.term-editor p { margin: 5px 0 0; color: var(--muted); white-space: pre-wrap; }
.term-editor label, .term-editor section { display: grid; gap: 6px; min-width: 0; }
.term-editor b, .term-editor [role=alert] { color: var(--bad); }
.term-editor header :is(small,.el-button) { margin-inline-start: auto; }
.term-editor header small { color: var(--muted); }
@container (max-width: 820px) {
  .term-matrix { --key-width: clamp(106px,37cqi,180px); }
  .bundle-tools .el-input { max-width: none; }
}
@container (max-width: 530px) {
  .term-matrix { --state-width: 114px; --action-width: 78px; }
  .term-matrix :is(th,td) { padding-inline: 7px; }
  .term-state .badge { padding-inline: 5px; }
  .term-filters { width: 100%; display: grid; grid-template-columns: repeat(2, minmax(0,1fr)); }
  .term-filters .el-button { padding: 6px; font-size: 12px; overflow-wrap: anywhere; }
}
@media (max-width: 760px) {
  .bundle-top:not(.toolbar-actions) { justify-content: flex-start; }
  .bundle-top.toolbar-actions .bundle-actions { justify-content: flex-end; }
  .pending-names { order: 1; max-width: 100%; }
  .bundle-actions .el-button { padding-inline: 8px; font-size: 12px; }
}
/* 词条包页固定四列，语种只增加译文格的高度，语种管理弹窗保留原列布局。 */
.term-matrix.combined {
  --key-width: clamp(158px, 21cqi, 258px);
  --state-width: 118px;
  --action-width: 88px;
  min-width: 0;
}
.translation-grid {
  display: grid;
  grid-template-columns: repeat(min(var(--languages), 3), minmax(0, 1fr));
  gap: 6px 16px;
}
.translation-entry { display: flex; align-items: center; min-width: 0; gap: 8px; }
.language-code {
  flex: none; min-width: 54px; max-width: 38%; padding: 2px 6px;
  font: 11px/1.5 ui-monospace, monospace; text-align: center;
  background: var(--sub); border: 1px solid var(--hair); border-radius: 5px; color: var(--muted);
}
.language-code.custom { background: var(--tint); color: var(--accent); border-color: color-mix(in srgb, var(--accent) 18%, var(--panel)); }
.translation-entry .badge { background: color-mix(in srgb, var(--warning) 12%, var(--panel)); color: var(--tone); }
.translation-entry .badge::before { display: none; }
@container (max-width: 1080px) {
  .translation-grid { grid-template-columns: repeat(min(var(--languages), 2), minmax(0, 1fr)); }
}
@container (max-width: 840px) {
  .translation-grid { grid-template-columns: minmax(0, 1fr); }
}
@container (max-width: 610px) {
  .combined, .combined tbody { display: block; }
  .combined colgroup { display: none; }
  .combined thead { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
  .combined .term-row {
    display: grid; grid-template-columns: minmax(0,1fr) auto; align-items: center;
    gap: 8px; padding: 10px; background: var(--row-bg,var(--panel));
  }
  .combined .term-row + .term-row { border-block-start: 1px solid var(--border); }
  .combined .term-row > :is(th,td) { position: static; min-width: 0; border: 0; padding: 0; background: transparent; }
  .combined .term-row > :last-child { grid-column: 2; grid-row: 1; }
  .combined .translations, .combined .term-row > :nth-child(3) { grid-column: 1 / -1; }
}
</style>
