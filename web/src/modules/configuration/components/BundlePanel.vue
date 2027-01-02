<script setup lang="ts">
import { Button as TButton, Input as TInput, Textarea as TTextarea, Tooltip as TTooltip, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { vNativeField } from '../../../components/nativeField'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { computed, ref, watch } from 'vue'
import { createReusableTemplate, useElementSize } from '@vueuse/core'
import { RollbackIcon, CheckIcon as Check, CloseIcon as Close, BookIcon as Collection, Edit1Icon as EditPen, ViewListIcon as List, AddIcon as Plus, SendIcon as Promotion, SearchIcon as Search, ErrorCircleIcon as Warning } from 'tdesign-icons-vue-next'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { PageDialog } from '../../../components/PageOverlays'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePageGuard } from '../../../hooks/workspaceState'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { useRequestError } from '../../../hooks/useRequestError'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { localeState, t } from '../composables/messageStore'
import { selectLanguage } from '../composables/activeLanguagesStore'
import { useOverrides } from '../composables/useOverrides'
import type { LanguageBundle } from '../../../types/v1.generated'
import { languageLabel, useBundleDrafts } from '../composables/useBundleDrafts'
import { builtInText, effectiveText, bundleTerms, isBuiltInKey, matchesTerm, type BundleLanguage, type Term, type TermStatus } from '../model/bundleTerms'

const props = defineProps<{ code?: string; languages?: BundleLanguage[]; languageName?: string }>()
const [DefineActions, BundleActions] = createReusableTemplate()
const [DefineTranslation, Translation] = createReusableTemplate<{ cell: Term['cells'][number] }>()
const emit = defineEmits<{ changed: [] }>()
const { drafts, primary, ordered, loading, failure, load, writeKey, includeInactive, retry,
  pending, publish, unknown, applyReset } = useBundleDrafts(props)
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
const session = useSessionStore()
const size = ref(session.pagination.defaultSize)
const { canReset, restore } = useOverrides(busy)
function restoreBundle(code: string, key?: string) {
  if (incomplete.value || (key !== undefined && key !== editor.value?.row?.key)) return
  return restore<LanguageBundle>('bundle', drafts.get(code), async result => {
    await applyReset(code, result)
    const form = editor.value
    if (form && key && form.row?.key === key) {
      const value = effectiveText(code, key, result.texts)
      form.values[code] = form.initial[code] = value
      form.done = form.done.filter(item => item !== code)
      form.errors = []
    }
    if (localeState.code === code) await selectLanguage(code, session.current?.tenantId)
    emit('changed')
  }, key)
}
const table = ref<{ $el: HTMLElement; setScrollTop: (value: number) => void }>()
const { width } = useElementSize(computed(() => table.value?.$el))
const combined = computed(() => !props.code || (width.value > 0 && width.value <= 820))
const termAttributes = ({ row }: { row: Term }) => ({ 'data-key': row.key })
const termClass = ({ row }: { row: Term }) =>
  row.key === keyword.value.trim() && row.customKey ? 'term-row highlighted' : 'term-row'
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
  table.value?.setScrollTop(0)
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
      MessagePlugin.success(t('common.saved'))
      await load()
    }
  } finally { busy.value = false }
}
async function deleteKey(row: Term) {
  if (busy.value || incomplete.value) return
  if (!row.customKey) return
  busy.value = true
  try {
    await confirmAction(t('bundle.deleteConfirm',{key:row.key}),
      t('bundle.deleteKey'), t('common.delete'))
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
      MessagePlugin.success(t('common.saved'))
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
    await confirmAction(t('bundle.publishConfirm',{names}), t('common.publish'),
      t('common.publish'))
    const { successes, errors } = await publish(targets.map(lang => lang.code))
    publishError.value = errors.length ? partial(successes,errors) : ''
    if (successes.length) emit('changed')
    if (!errors.length) MessagePlugin.success(t('localization.published'))
  } catch (error) { showError(error) }
  finally { busy.value = false }
}
watch(() => props.languages, () => {
  if (!busy.value && !editor.value) void load()
}, { immediate:true })
</script>

<template>
  <DefineTranslation v-slot="{ cell }">
    <span v-if="!cell.status" :data-code="cell.code">—</span>
    <t-tag variant="light-outline" v-else-if="cell.status === 'missing'" theme="warning" :data-code="cell.code" data-status="missing">
      {{ t('bundle.missing') }}
    </t-tag>
    <span v-else :data-code="cell.code" class="translation-value block min-w-0"
      :class="{ overridden: !combined && cell.status === 'custom' }" dir="auto">{{ cell.value }}</span>
  </DefineTranslation>
  <DefineActions>
    <div class="bundle-top flex min-w-0 flex-wrap items-center justify-end gap-2" :class="{ 'toolbar-actions': !code }">
      <span v-if="pending.length" class="pending-names" :title="pendingNames">{{ pendingNames }}</span>
      <div class="inline-actions bundle-actions">
        <t-button v-if="code && !session.isSystem" theme="default" variant="outline"
          :disabled="incomplete || !canReset('bundle', drafts.get(code))" @click="restoreBundle(code)">
          <template #icon><RollbackIcon /></template>{{ t('workspace.reset') }}
        </t-button>
        <t-button theme="primary" :disabled="busy || incomplete" @click="edit()"><template #icon><Plus /></template>{{ t('wave.addKey') }}</t-button>
        <t-button theme="default" variant="outline" class="publish" :disabled="busy || loading || !pending.length" @click="publishChanges"><template #icon><Promotion /></template>
          {{ t('bundle.publishChanges') }} ({{ pending.length }})
        </t-button>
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
        <div class="term-filters flex flex-wrap gap-2" role="group" :aria-label="t('common.status')">
          <t-button theme="default" variant="outline" v-for="kind in statuses" :key="kind" :data-status="kind" :aria-pressed="status === kind"
            @click="status = kind; navigate()"><template #icon><component :is="filterIcons[kind]" /></template>
            {{ t(kind === 'missing' ? 'bundle.hasMissing' : 'bundle.'+kind) }} <strong>{{ kind === 'all' ? catalog.terms.length : catalog.counts[kind] }}</strong>
          </t-button>
        </div>
        <t-input v-native-field v-model="keyword" clearable :aria-label="t('bundle.search')" :placeholder="t('bundle.search')" @input="navigate()"><template #prefix-icon><Search /></template></t-input>
      </template>
      <BundleActions v-if="!code" />
    </div>
    <template v-if="drafts.size">
      <AdaptiveTable ref="table" class="term-list term-matrix" :class="{ combined }" :style="{ '--languages': ordered.length }"
        :data="rows" row-key="key" :row-attributes="termAttributes" :row-class-name="termClass" data-card-below="620">
        <RecordColumn col-key="key" :title="t('wave.term')" :width="combined ? '22%' : 200" :ellipsis="false" fixed="left">
          <template #default="{ row }">
            <t-tooltip placement="top" :delay="250" destroy-on-close>
              <template #content><div class="translation-tip">{{ row.key }}</div></template>
              <span class="term-key mono block truncate" role="rowheader">{{ row.key }}</span>
            </t-tooltip>
          </template>
        </RecordColumn>
        <RecordColumn v-if="combined" col-key="translations" class-name="translations" :title="t('bundle.translations')" :ellipsis="false">
          <template #default="{ row }">
            <div class="translation-grid">
              <div v-for="(cell, i) in (row as Term).cells" :key="cell.code" class="translation-entry flex min-w-0 items-center gap-2">
                <span class="language-code mono truncate" :class="{ custom: cell.status === 'custom', focused: code === cell.code }"
                  :title="languageLabel(ordered[i])" dir="ltr">{{ cell.code }}</span>
                <Translation :cell="cell" />
              </div>
            </div>
          </template>
        </RecordColumn>
        <template v-else>
          <RecordColumn v-for="(lang, i) in ordered" :key="lang.code" :col-key="'lang-' + lang.code"
            :title="languageLabel(lang)" :min-width="164" :ellipsis="false">
            <template #header>
              <span class="block truncate" :class="{ focused: code === lang.code }" :title="languageLabel(lang)">{{ languageLabel(lang) }}</span>
            </template>
            <template #default="{ row }"><Translation :cell="row.cells[i]" /></template>
          </RecordColumn>
        </template>
        <RecordColumn col-key="statuses" :title="t('common.status')" :width="128" :ellipsis="false">
          <template #default="{ row }">
            <div class="term-state flex flex-wrap items-center gap-2">
              <t-tag variant="light-outline" v-for="kind in row.statuses" :key="kind" :data-status="kind"
                :theme="kind === 'missing' ? 'warning' : kind === 'custom' ? 'success' : 'primary'">
                {{ t(kind === 'missing' ? 'bundle.hasMissing' : 'bundle.'+kind) }}
              </t-tag>
            </div>
          </template>
        </RecordColumn>
        <RecordColumn col-key="actions" class-name="operation-column" fixed="right" :title="t('common.actions')" :width="96" align="right">
          <template #default="{ row }">
            <div class="term-actions flex justify-end gap-1">
              <TableActionIcon action="edit" :label="t('common.edit')" :disabled="busy || incomplete" @click="edit(row as Term)" />
              <TableActionIcon v-if="row.customKey" action="delete" :label="t('bundle.deleteKey')"
                :disabled="busy || incomplete" @click="deleteKey(row as Term)" />
            </div>
          </template>
        </RecordColumn>
      </AdaptiveTable>
      <ListPagination :page="currentPage" :size="size" :total="filtered.length" @change="navigate" @size="size=$event; navigate()" />
    </template>
  </section>
  <PageDialog v-if="editor" :model-value="true" width="min(560px,94vw)"
    :title="editor.row ? t('common.edit') + ' · ' + t('wave.term') : t('wave.addKey')" :close-on-click-modal="false" :before-close="cancel">
    <div class="term-editor grid">
      <div v-if="editor.row">{{ t('wave.term') }}<p class="mono">{{ editor.key }}</p></div>
      <label v-else class="feedback-field">
        <span>{{ t('wave.term') }} <b aria-hidden="true">*</b></span>
        <t-input v-native-field v-model="editor.key" placeholder="module.action" required :aria-label="t('wave.term')"
          :disabled="busy || !!editor.done.length" :aria-invalid="!!(editor.attempted && keyError)" />
        <Transition name="form-feedback">
          <small v-if="editor.attempted && keyError" role="alert">{{ keyError }}</small>
        </Transition>
      </label>
      <section v-for="lang in ordered" :key="lang.code" class="feedback-field" :data-language="lang.code">
        <header>
          <span>{{ languageLabel(lang) }}
            <b v-if="lang === primary && (!editor.row || editor.row.customKey)" aria-hidden="true">*</b>
          </span>
          <small v-if="!editor.values[lang.code]?.trim() && !builtInText(lang.code,editor.key)">{{ t('bundle.missing') }}</small>
          <t-button v-if="editor.row && !session.isSystem" theme="default" variant="outline" size="small"
            :disabled="incomplete || !canReset('bundle', drafts.get(lang.code), editor.row.key)"
            @click="restoreBundle(lang.code, editor.row.key)">
            <template #icon><RollbackIcon /></template>{{ t('workspace.reset') }}
          </t-button>
        </header>
        <t-textarea v-native-field v-model="editor.values[lang.code]" :rows="2" :placeholder="t('translation.content')"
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
      <t-button theme="default" variant="outline" :disabled="busy" @click="cancel"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :loading="busy" :disabled="incomplete" @click="commit"><template #icon><Check /></template>{{ t('form.confirm') }}</t-button>
    </template>
  </PageDialog>
</template>

<style scoped>
.bundle-top:not(.toolbar-actions) { margin-block-end:8px }
.bundle-panel { container-type: inline-size; min-width: 0; color: var(--ink); font-size: var(--td-font-size-body-small); }
.pending-names { color: var(--muted); font-size: var(--td-font-size-body-small); max-width: min(28vw, 350px); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.bundle-actions > .t-button { margin: 0; }
.bundle-tools { justify-content: space-between; }
.bundle-embedded > .toolbar { margin: 0; padding-inline: 0; border: 0; background: transparent; }
.bundle-tools .t-input__wrap { flex: 1 1 230px; max-width: 350px; }
.term-filters .t-button { height: auto; min-height: var(--td-comp-size-m); padding: 4px 8px; white-space: normal; font-variant-numeric: tabular-nums; }
.term-filters button strong { padding-inline-start: 4px; margin-inline-start: auto; }
.term-filters button:hover { background: var(--hover); }
.term-filters button[aria-pressed=true] { background: var(--tint); color: var(--accent); border-color: currentColor; }
.term-list :deep(.term-row.highlighted td) { background: var(--tint); }
.focused { font-weight: 600; color: var(--accent); }
.term-key { font: 12px/1.6 ui-monospace, monospace; }
.translation-value { white-space:pre-wrap; overflow-wrap:anywhere }
.translation-tip { max-width: min(460px,80vw); max-height: 45dvh; overflow: auto; overflow-wrap: anywhere; white-space: pre-wrap; }
.term-editor header { display: flex; align-items: center; flex-wrap: wrap; gap: 8px; }
.overridden::before { content: ''; display: inline-block; width: 6px; height: 6px; margin-inline-end: 8px; border-radius: 50%; background: var(--good); vertical-align: 2px; }
.term-editor { overflow-wrap: anywhere; }
.term-editor > :not(.feedback-field, :last-child) { margin-block-end:16px; }
.term-editor p { margin: 4px 0 0; color: var(--muted); white-space: pre-wrap; }
.term-editor b, .term-editor [role=alert] { color: var(--bad); }
.term-editor header :is(small,.t-button) { margin-inline-start: auto; }
.term-editor header small { color: var(--muted); }
@container (max-width: 820px) {
  .bundle-tools .t-input__wrap { max-width: none; }
}
@container (max-width: 530px) {
  .term-filters { width: 100%; display: grid; grid-template-columns: repeat(2, minmax(0,1fr)); }
  .term-filters .t-button { padding: 8px; font-size: var(--td-font-size-body-small); overflow-wrap: anywhere; }
}
@media (max-width: 760px) {
  .bundle-top:not(.toolbar-actions) { justify-content: flex-start; }
  .bundle-top.toolbar-actions .bundle-actions { justify-content: flex-end; }
  .pending-names { order: 1; max-width: 100%; }
  .bundle-actions .t-button { padding-inline: 8px; font-size: var(--td-font-size-body-small); }
}
/* 词条包页固定四列，语种只增加译文格的高度，语种管理弹窗保留原列布局。 */
.translation-grid {
  display: grid;
  grid-template-columns: repeat(min(var(--languages), 3), minmax(0, 1fr));
  gap: 8px 16px;
}
.language-code {
  flex: none; min-width: 54px; max-width: 38%; padding: 0 8px;
  font: 12px/1.5 ui-monospace, monospace; text-align: center;
  background: var(--sub); border: 1px solid var(--hair); border-radius: 4px; color: var(--muted);
}
.language-code.custom { background: var(--tint); color: var(--accent); border-color: color-mix(in srgb, var(--accent) 18%, var(--panel)); }
@container (max-width: 1080px) {
  .translation-grid { grid-template-columns: repeat(min(var(--languages), 2), minmax(0, 1fr)); }
}
@container (max-width: 840px) {
  .translation-grid { grid-template-columns: minmax(0, 1fr); }
}
</style>
