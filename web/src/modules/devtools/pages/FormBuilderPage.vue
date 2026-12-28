<script setup lang="ts">
import { VueDraggable, type SortableEvent } from 'vue-draggable-plus'
import { useMotionDisabled } from '../../../appearance/motion'
import { displayError } from '../../../utils/apiClient'
import { computed, nextTick, ref, shallowRef } from 'vue'
import {
  ArrowDown, ArrowUp, Calendar, Close, CopyDocument, Delete, Document,
  EditPen, List, Memo, Notebook, Operation, SwitchButton, Upload, User, View,
} from '@element-plus/icons-vue'
import { ElAlert, ElButton, ElIcon, ElInput, ElMessage, ElMessageBox } from 'element-plus'
import DynamicFormControl from '../../../components/DynamicFormControl.vue'
import DynamicFormDialog from '../../../components/DynamicFormDialog.vue'
import { fieldColumn, formColumns } from '../../../components/formGrid'
import PageHeader from '../../../components/PageHeader.vue'
import { PageDialog } from '../../../components/PageOverlays'
import { confirmFormClose, useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { t } from '../../localization/locale'
import CodePreviewDialog from '../components/CodePreviewDialog.vue'
import type { PreviewFile as CodeFile } from '../preview'
import { fieldKinds, type FieldKind } from '../fieldKinds'
import {
  exampleFields, initialValues, newField, nextKey, parseFields, schemaError, vueSnippet, type BuilderField,
} from '../formSchema'
import FieldProperties from '../components/FieldProperties.vue'
import SchemaToolbar from '../components/SchemaToolbar.vue'

const icons = { text: EditPen, textarea: Memo, integer: Operation, select: List, user: User, switch: SwitchButton, date: Calendar }
const fields = ref<BuilderField[]>([])
const active = ref(-1)
const current = computed(() => fields.value[active.value])
const error = computed(() => schemaError(fields.value))
const preview = ref(false)
const values = ref<Record<string, unknown>>({})
const output = shallowRef<CodeFile>()
const importing = ref(false)
const source = ref('')
const problem = ref('')
const inspector = ref<HTMLElement>()
const baseline = ref('[]')
const dirty = computed(() => JSON.stringify(fields.value) !== baseline.value)
const saving = ref(false)
useUnsavedForm(() => dirty.value || (importing.value && !!source.value), () => saving.value)
function loadSchema(next: BuilderField[]) {
  fields.value = next
  active.value = next.length ? 0 : -1
  baseline.value = JSON.stringify(next)
}

function select(index: number) {
  active.value = index
  void nextTick(() => {
    const box = inspector.value
    if (box && box.getBoundingClientRect().top > window.innerHeight - 100) box.scrollIntoView({ block: 'start' })
  })
}

function add(kind: FieldKind) {
  fields.value.push(newField(fields.value, kind))
  select(fields.value.length - 1)
}

const tools = (Object.keys(fieldKinds) as FieldKind[]).map(kind => ({ kind }))
const motionDisabled = useMotionDisabled()
const dragOptions = computed(() => ({
  animation: motionDisabled.value ? 0 : 160, forceFallback: true, fallbackOnBody: true, fallbackTolerance: 5,
  delayOnTouchOnly: true, delay: 150, touchStartThreshold: 5, ghostClass: 'drop-target',
}))
const paletteGroup = { name: 'form-fields', pull: 'clone', put: false } as const
const canvasGroup = { name: 'form-fields', pull: false, put: true }

function cloneTool(tool: { kind: FieldKind }) {
  return newField(fields.value, tool.kind)
}
function selectDropped(event: SortableEvent) {
  if (event.newDraggableIndex != null) select(event.newDraggableIndex)
}

function duplicate(index: number) {
  const from = fields.value[index]
  fields.value.splice(index + 1, 0, {
    ...from, key: nextKey(fields.value, from.kind), ...(from.options && { options: from.options.map(option => ({ ...option })) }),
  })
  select(index + 1)
}

function move(index: number, step: number) {
  const target = index + step
  if (target < 0 || target >= fields.value.length) return
  const [field] = fields.value.splice(index, 1)
  fields.value.splice(target, 0, field)
  active.value = target
}

function remove(index: number) {
  fields.value.splice(index, 1)
  active.value = Math.min(active.value - Number(index < active.value), fields.value.length - 1)
}

async function replace(fieldsToLoad: BuilderField[]) {
  if (fields.value.length) {
    try {
      await ElMessageBox.confirm(t('devtools.formBuilder.replace'), t('devtools.formBuilder.canvas'), {
        type: 'warning', confirmButtonText: t('form.confirm'), cancelButtonText: t('common.cancel'),
      })
    } catch { return }
  }
  fields.value = fieldsToLoad
  active.value = fieldsToLoad.length ? 0 : -1
  importing.value = false
}

async function cancelImport() {
  if (await confirmFormClose(!!source.value,saving.value)) importing.value = false
}
function importSchema() {
  problem.value = ''
  try { void replace(parseFields(source.value)) }
  catch (e) { problem.value = displayError(e as Error) }
}

function show(mode: 'preview' | 'json' | 'vue') {
  if (error.value || !fields.value.length) return
  if (mode === 'preview') {
    values.value = initialValues(fields.value)
    preview.value = true
  } else {
    output.value = mode === 'json'
      ? { path: 'fields.json', language: mode, content: JSON.stringify(fields.value, null, 2) }
      : { path: 'FormPreview.vue', language: mode, content: vueSnippet(fields.value) }
  }
}

function checked() {
  preview.value = false
  ElMessage.success(t('devtools.formBuilder.checked'))
}
</script>

<template>
  <PageHeader :title="t('devtools.formBuilder.title')">
    <template #actions>
      <el-button :icon="Upload" :disabled="saving" @click="source = ''; problem = ''; importing = true">{{ t('devtools.formBuilder.import') }}</el-button>
      <el-button :icon="Document" :disabled="!fields.length || !!error" @click="show('json')">{{ t('devtools.formBuilder.schema') }}</el-button>
      <el-button :icon="Notebook" :disabled="!fields.length || !!error" @click="show('vue')">{{ t('devtools.formBuilder.vue') }}</el-button>
      <el-button :disabled="!fields.length || !!error" type="primary" :icon="View" @click="show('preview')">
        {{ t('devtools.formBuilder.preview') }}
      </el-button>
    </template>
  </PageHeader>
  <SchemaToolbar :fields="fields" :dirty="dirty" :invalid="!!error || !fields.length" @busy="saving = $event"
    @load="loadSchema" @saved="baseline = $event" />
  <section class="builder" :inert="saving">
    <aside class="panel palette">
      <div class="panel-heading"><h2>{{ t('devtools.formBuilder.tools') }}</h2></div>
      <div class="panel-body">
        <VueDraggable class="tools" :model-value="tools" v-bind="dragOptions" :group="paletteGroup"
          :sort="false" :clone="cloneTool" :disabled="saving">
          <button v-for="{ kind } in tools" :key="kind" type="button" class="tool" @click="add(kind)">
            <el-icon><component :is="icons[kind]" /></el-icon>{{ t(fieldKinds[kind]) }}
          </button>
        </VueDraggable>
        <el-button plain type="primary" :icon="Document" @click="replace(exampleFields())">{{ t('devtools.formBuilder.example') }}</el-button>
      </div>
    </aside>

    <section class="panel canvas">
      <div class="panel-heading">
        <h2>{{ t('devtools.formBuilder.canvas') }} <small>{{ fields.length }}</small></h2>
        <el-button :icon="Delete" link :disabled="!fields.length" @click="replace([])">{{ t('appearance.clear') }}</el-button>
      </div>
      <div v-if="!fields.length" class="empty">
        <el-icon :size="34"><Memo /></el-icon>
        <p>{{ t('devtools.formBuilder.empty') }}</p>
      </div>
      <VueDraggable v-model="fields" class="panel-body field-list schema-grid" v-bind="dragOptions" :group="canvasGroup"
        handle=".pick" :disabled="saving" @add="selectDropped" @update="selectDropped">
        <article v-for="(item, i) in fields" :key="i" class="field schema-cell" :class="{ active: active === i }" :style="fieldColumn(item)">
          <button class="pick" type="button" :aria-pressed="active === i" :aria-label="item.label || item.key"
            :title="[item.label, item.key, (item.span ?? formColumns) + '/' + formColumns].join(' · ')" @click="select(i)" />
          <div class="field-info" inert>
            <div class="field-top">
              <strong>{{ item.label }}<span v-if="item.required"> *</span></strong>
              <span class="span-badge">{{ item.span ?? formColumns }}/{{ formColumns }}</span>
            </div>
            <code>{{ item.key }}</code>
            <DynamicFormControl :key="item.kind" :field="item" />
            <small v-if="item.help">{{ item.help }}</small>
          </div>
        </article>
      </VueDraggable>
    </section>

    <aside ref="inspector" class="panel inspector">
      <div class="panel-heading"><h2>{{ t('devtools.formBuilder.props') }}</h2></div>
      <div class="panel-body">
        <Transition name="form-feedback"><el-alert v-if="error" :title="error" type="error" :closable="false" /></Transition>
        <div v-if="current" class="field-actions" role="group" :aria-label="current.label || current.key">
          <el-button link :icon="ArrowUp" :disabled="!active" @click="move(active, -1)">{{ t('common.moveUp') }}</el-button>
          <el-button link :icon="ArrowDown" :disabled="active === fields.length - 1" @click="move(active, 1)">{{ t('common.moveDown') }}</el-button>
          <el-button link :icon="CopyDocument" @click="duplicate(active)">{{ t('devtools.formBuilder.duplicate') }}</el-button>
          <el-button link type="danger" :icon="Delete" @click="remove(active)">{{ t('common.delete') }}</el-button>
        </div>
        <FieldProperties v-if="current" :key="active" v-model="fields[active]" />
        <p v-else>{{ t('devtools.formBuilder.selectField') }}</p>
      </div>
    </aside>
  </section>
  <DynamicFormDialog v-model="values" :open="preview" :fields="fields" width="min(760px, 95vw)" :title="t('devtools.formBuilder.preview')"
    @close="preview = false" @submit="checked" />
  <PageDialog v-if="importing" :model-value="true" width="640px" :title="t('devtools.formBuilder.import')" :before-close="cancelImport">
    <el-input v-model="source" type="textarea" :rows="10" :placeholder="t('devtools.formBuilder.schema')" :aria-label="t('devtools.formBuilder.schema')" />
    <Transition name="form-feedback"><el-alert v-if="problem" :title="problem" type="error" :closable="false" /></Transition>
    <template #footer>
      <el-button :icon="Close" @click="cancelImport">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Upload" type="primary" @click="importSchema">{{ t('devtools.formBuilder.import') }}</el-button>
    </template>
  </PageDialog>
  <CodePreviewDialog v-if="output" :files="[output]" :title="t(output.language === 'json' ? 'devtools.formBuilder.schema' : 'devtools.formBuilder.vue')"
    @close="output = undefined" />
</template>

<style scoped>
.builder { display: grid; gap: 16px; grid-template-columns: minmax(195px, 21fr) minmax(0, 49fr) minmax(275px, 30fr); align-items: start; }
.builder .panel { margin: 0; --gap: 16px; }
.builder p, .field small, .field code, h2 small { color: var(--muted); font-weight: 400; }
.tools { display: grid; grid-template-columns: repeat(2, minmax(0,1fr)); gap: 9px; }
.tool { display: grid; justify-items: center; align-content: center; gap: 4px; padding: 11px 3px; color: var(--text); background: var(--sub); border: 1px solid var(--hair); border-radius: 11px; font-size: 13px; overflow-wrap: anywhere; }
.tool .el-icon { font-size: 20px; color: var(--accent); }
.tool { cursor: grab; user-select: none; }
.tool:active { cursor: grabbing; }
.tool:hover { background: var(--hover); border-color: var(--action); }
.palette .el-button { margin-top: 16px; width: 100%; }
.canvas { background: radial-gradient(var(--border) .8px, transparent 1px) 0 0 / 14px 14px, var(--sub); }
.canvas { display: grid; grid-template-columns: minmax(0, 1fr); }
.field-list, .empty { grid-area: 2 / 1; }
.field-list { align-content:start; --schema-row-gap:10px; }
.canvas:has(.drop-target) .empty { visibility: hidden; }
.field-list .drop-target { border: 2px dashed var(--accent); background: var(--tint); opacity: .68; }
.field-list .tool { width: 100%; margin-block: 6px; }
.field .pick { cursor: grab; }
.empty { pointer-events: none; display: grid; min-height: 310px; place-content: center; justify-items: center; gap: 14px; text-align: center; color: var(--accent); }
.empty p { max-width: 28ch; }
.field { position:relative; border:1px solid var(--border); background:var(--panel); border-radius:10px; transition:border-color var(--motion-fast), box-shadow var(--motion-fast), background-color var(--motion-fast); }
.field:hover, .field.active { border-color: var(--accent); }
.field.active { box-shadow:0 0 0 3px var(--tint); background:color-mix(in srgb, var(--accent) 3%, var(--panel)); }
.field .pick { position:absolute; inset:0; border:none; padding:0; background:none; border-radius:inherit; width:100%; z-index:1; }
.field .pick:focus-visible { outline:2px solid var(--accent); outline-offset:2px; }
.field-info { pointer-events:none; display:grid; grid-template-columns:minmax(0,1fr); gap:6px; padding:10px min(6cqi,12px); }
.field-top { display:flex; gap:5px; justify-content:space-between; align-items:center; }
.field-top strong, .field-info code { white-space:nowrap; overflow:hidden; text-overflow:ellipsis; font-size:13px; }
.span-badge { flex:none; font:11px/1.5 ui-monospace,monospace; padding:1px 5px; border-radius:5px; color:var(--accent); background:var(--tint); border:1px solid var(--el-color-primary-light-7); }
.field-info strong span { color: var(--bad); }
.field-info :deep(:is(.el-input,.el-input-number,.el-date-editor,.el-select)) { inline-size: 100%; min-width: 0; }
.field-info code { font-size: 12px; }
.field-actions { display:flex; flex-wrap:wrap; gap:4px 8px; justify-content:space-between; border-bottom:1px solid var(--hair); margin-bottom:12px; padding-bottom:8px; }
.field-actions .el-button { margin:0; min-height:30px; font-size:12px; padding-inline:0; }
@container schema-cell (max-width: 116px) {
  .field-top { flex-direction:column-reverse; align-items:flex-start; }
  .field-top strong { max-inline-size:100%; }
}
@container schema-cell (max-width: 65px) {
  .field-info { padding:7px 0; }
  .field-info > :not(.field-top) { display:none; }
  .field-top { align-items:center; }
  .field-top strong { writing-mode:vertical-rl; max-height:72px; font-size:11px; line-height:1.2; }
  .span-badge { writing-mode:vertical-rl; line-height:1; font-size:10px; padding:2px 0; border:0; }
}
.inspector { scroll-margin-block-start: calc(var(--bar) + 12px); }
.inspector .el-alert { margin-bottom: 10px; }
@media (min-width: 1111px) and (min-height: 760px) {
  .palette, .inspector { position: sticky; top: calc(var(--bar) + 16px); }
}
@media (max-width: 1110px) {
  .builder { grid-template-columns: minmax(0,1fr) minmax(258px, 36%); }
  .palette { grid-column: 1/-1; }
  .tools { grid-template-columns: repeat(6, minmax(0,1fr)); }
  .palette .el-button { width: auto; }
}
@media (max-width: 860px) {
  .builder { grid-template-columns: minmax(0,1fr); }
  .tools { grid-template-columns: repeat(3, minmax(0,1fr)); }
  .empty { min-height: 132px; }
  .field-actions .el-button { min-height:38px; font-size:13px; }
}
</style>
