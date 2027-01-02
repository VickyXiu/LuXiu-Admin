<script setup lang="ts">
import { Alert as TAlert, Button as TButton, Textarea as TTextarea, MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { vNativeField } from '../../../components/nativeField'
import { VueDraggable, type SortableEvent } from 'vue-draggable-plus'
import { useMotionDisabled } from '../../../appearance/motion'
import { displayError } from '../../../utils/apiClient'
import { computed, nextTick, ref, shallowRef } from 'vue'
import { ArrowDownIcon as ArrowDown, ArrowUpIcon as ArrowUp, CalendarIcon as Calendar, CloseIcon as Close, FileCopyIcon as CopyDocument, DeleteIcon as Delete, FileIcon as Document, Edit1Icon as EditPen, ViewListIcon as List, StickyNoteIcon as Memo, BookIcon as Notebook, ControlPlatformIcon as Operation, PoweroffIcon as SwitchButton, UploadIcon as Upload, UserIcon as User, BrowseIcon as View } from 'tdesign-icons-vue-next'
import type { Rule } from '@form-create/tdesign'
import SchemaForm from '../../../components/SchemaForm.vue'
import { controlRule } from '../../../components/formRules'
import DynamicFormDialog from '../../../components/DynamicFormDialog.vue'
import { fieldColumn, formColumns } from '../../../components/formGrid'
import PageHeader from '../../../components/PageHeader.vue'
import { PageDialog } from '../../../components/PageOverlays'
import { confirmFormClose, useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { t } from '../../configuration/composables/localeStore'
import CodePreviewDialog from '../components/CodePreviewDialog.vue'
import type { PreviewFile as CodeFile } from '../composables/useCodePreview'
import { useFieldKinds, type FieldKind } from '../composables/useFieldKinds'
import {
  exampleFields, initialValues, newField, nextKey, parseFields, schemaError, vueSnippet, type BuilderField,
} from '../model/formSchema'
import FieldProperties from '../components/FieldProperties.vue'
import SchemaToolbar from '../components/SchemaToolbar.vue'

const icons = { text: EditPen, textarea: Memo, integer: Operation, select: List, user: User, switch: SwitchButton, date: Calendar }
const fields = ref<BuilderField[]>([])
// 字段键在编辑中可以暂时为空或重复。画布按位置渲染无数据绑定的控件，发布时仍保存纯 Schema。
const canvas = computed<Rule[]>(() => [{
  type:'canvas', cache:false,
  children:fields.value.map((field, index) => ({ ...controlRule(field), slot:'cell' + index, native:true })),
}])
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

function add(kind: FieldKind, label: string) {
  fields.value.push(newField(fields.value, kind, label))
  select(fields.value.length - 1)
}

const kinds = useFieldKinds()
const tools = computed(() => kinds.value.map(({value:kind, label}) => ({ kind, label })))
const motionDisabled = useMotionDisabled()
const dragOptions = computed(() => ({
  animation: motionDisabled.value ? 0 : 160, forceFallback: true, fallbackOnBody: true, fallbackTolerance: 5,
  delayOnTouchOnly: true, delay: 150, touchStartThreshold: 5, ghostClass: 'drop-target',
}))
const paletteGroup = { name: 'form-fields', pull: 'clone', put: false } as const
const canvasGroup = { name: 'form-fields', pull: false, put: true }

function cloneTool(tool: { kind: FieldKind; label: string }) {
  return newField(fields.value, tool.kind, tool.label)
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
      await confirmAction(t('devtools.formBuilder.replace'), t('devtools.formBuilder.canvas'), t('form.confirm'))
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
  MessagePlugin.success(t('devtools.formBuilder.checked'))
}
</script>

<template>
  <PageHeader :title="t('devtools.formBuilder.title')">
    <template #actions>
      <t-button theme="default" variant="outline" :disabled="saving" @click="source = ''; problem = ''; importing = true"><template #icon><Upload /></template>{{ t('devtools.formBuilder.import') }}</t-button>
      <t-button theme="default" variant="outline" :disabled="!fields.length || !!error" @click="show('json')"><template #icon><Document /></template>{{ t('devtools.formBuilder.schema') }}</t-button>
      <t-button theme="default" variant="outline" :disabled="!fields.length || !!error" @click="show('vue')"><template #icon><Notebook /></template>{{ t('devtools.formBuilder.vue') }}</t-button>
      <t-button theme="primary" :disabled="!fields.length || !!error" @click="show('preview')"><template #icon><View /></template>
        {{ t('devtools.formBuilder.preview') }}
      </t-button>
    </template>
  </PageHeader>
  <SchemaToolbar :fields="fields" :dirty="dirty" :invalid="!!error || !fields.length" @busy="saving = $event"
    @load="loadSchema" @saved="baseline = $event" />
  <section class="builder grid items-start gap-4" :inert="saving">
    <aside class="panel palette">
      <div class="panel-heading"><h2>{{ t('devtools.formBuilder.tools') }}</h2></div>
      <div class="panel-body">
        <VueDraggable class="tools grid grid-cols-2 gap-2" :model-value="tools" v-bind="dragOptions" :group="paletteGroup"
          :sort="false" :clone="cloneTool" :disabled="saving">
          <t-button v-for="{ kind, label } in tools" :key="kind" theme="default" variant="outline" class="tool button-stack" @click="add(kind, label)">
            <template #icon><component :is="icons[kind]" class="size-5 text-brand" /></template>{{ label }}
          </t-button>
        </VueDraggable>
        <t-button theme="primary" variant="outline" class="mt-4 w-full" :disabled="!kinds.length" @click="replace(exampleFields(kinds))"><template #icon><Document /></template>{{ t('devtools.formBuilder.example') }}</t-button>
      </div>
    </aside>

    <section class="panel canvas">
      <div class="panel-heading">
        <h2>{{ t('devtools.formBuilder.canvas') }} <small>{{ fields.length }}</small></h2>
        <t-button theme="default" variant="text" :disabled="!fields.length" @click="replace([])"><template #icon><Delete /></template>{{ t('appearance.clear') }}</t-button>
      </div>
      <div v-if="!fields.length" class="empty">
        <Memo size="32px" />
        <p>{{ t('devtools.formBuilder.empty') }}</p>
      </div>
      <SchemaForm :rules="canvas" :values="{}" class="contents">
        <template #type-canvas="{ children }">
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
                <component :is="children['cell' + i]" />
                <small v-if="item.help">{{ item.help }}</small>
              </div>
            </article>
          </VueDraggable>
        </template>
      </SchemaForm>
    </section>

    <aside ref="inspector" class="panel inspector">
      <div class="panel-heading"><h2>{{ t('devtools.formBuilder.props') }}</h2></div>
      <div class="panel-body">
        <Transition name="form-feedback"><t-alert v-if="error" :title="error" theme="error" /></Transition>
        <div v-if="current" class="field-actions" role="group" :aria-label="current.label || current.key">
          <t-button theme="default" variant="text" :disabled="!active" @click="move(active, -1)"><template #icon><ArrowUp /></template>{{ t('common.moveUp') }}</t-button>
          <t-button theme="default" variant="text" :disabled="active === fields.length - 1" @click="move(active, 1)"><template #icon><ArrowDown /></template>{{ t('common.moveDown') }}</t-button>
          <t-button theme="default" variant="text" @click="duplicate(active)"><template #icon><CopyDocument /></template>{{ t('devtools.formBuilder.duplicate') }}</t-button>
          <t-button theme="danger" variant="text" @click="remove(active)"><template #icon><Delete /></template>{{ t('common.delete') }}</t-button>
        </div>
        <FieldProperties v-if="current" :key="active" v-model="fields[active]" />
        <p v-else>{{ t('devtools.formBuilder.selectField') }}</p>
      </div>
    </aside>
  </section>
  <DynamicFormDialog v-model="values" :open="preview" :fields="fields" width="min(760px, 95vw)" :title="t('devtools.formBuilder.preview')"
    @close="preview = false" @submit="checked" />
  <PageDialog v-if="importing" :model-value="true" width="640px" :title="t('devtools.formBuilder.import')" :before-close="cancelImport">
    <div class="grid min-w-0 grid-cols-1 gap-3">
      <t-textarea v-native-field v-model="source" :autosize="{ minRows: 10 }" :placeholder="t('devtools.formBuilder.schema')" :aria-label="t('devtools.formBuilder.schema')" />
      <Transition name="form-feedback"><t-alert v-if="problem" :message="problem" theme="error" /></Transition>
    </div>
    <template #footer>
      <t-button theme="default" variant="outline" @click="cancelImport"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" @click="importSchema"><template #icon><Upload /></template>{{ t('devtools.formBuilder.import') }}</t-button>
    </template>
  </PageDialog>
  <CodePreviewDialog v-if="output" :files="[output]" :title="t(output.language === 'json' ? 'devtools.formBuilder.schema' : 'devtools.formBuilder.vue')"
    @close="output = undefined" />
</template>

<style scoped>
.builder { grid-template-columns: minmax(196px, 21fr) minmax(0, 49fr) minmax(276px, 30fr); }
.builder .panel { margin: 0; --gap: 16px; }
.builder p, .field small, .field code, h2 small { color: var(--muted); font-weight: 400; }
.tool { cursor:grab; display:flex; height:auto; min-width:0; padding:12px 4px; white-space:normal; overflow-wrap:anywhere; }
.tool:active { cursor:grabbing; }
.canvas { background: radial-gradient(var(--border) .8px, transparent 1px) 0 0 / 16px 16px, var(--sub); }
.canvas { display: grid; grid-template-columns: minmax(0, 1fr); }
.field-list, .empty { grid-area: 2 / 1; }
.field-list { align-content:start;  }
.canvas:has(.drop-target) .empty { visibility: hidden; }
.field-list .drop-target { border: 2px dashed var(--accent); background: var(--tint); opacity: .68; }
.field-list .tool { width: 100%; margin-block: 8px; }
.field .pick { cursor: grab; }
.empty { pointer-events: none; display: grid; min-height: 312px; place-content: center; justify-items: center; gap: 12px; text-align: center; color: var(--accent); }
.empty p { max-width: 28ch; }
.field { position:relative; border:1px solid var(--border); background:var(--panel); border-radius:8px; transition:border-color var(--motion-fast), box-shadow var(--motion-fast), background-color var(--motion-fast); }
.field:hover, .field.active { border-color: var(--accent); }
.field.active { box-shadow:0 0 0 3px var(--tint); background:color-mix(in srgb, var(--accent) 3%, var(--panel)); }
.field .pick { position:absolute; inset:0; border:none; padding:0; background:none; border-radius:inherit; width:100%; z-index:1; }
.field .pick:focus-visible { outline:2px solid var(--accent); outline-offset:2px; }
.field-info { pointer-events:none; display:grid; grid-template-columns:minmax(0,1fr); gap:8px; padding:12px min(6cqi,12px); }
.field-top { display:flex; gap:4px; justify-content:space-between; align-items:center; }
.field-top strong, .field-info code { white-space:nowrap; overflow:hidden; text-overflow:ellipsis; font-size:var(--td-font-size-body-small); }
.span-badge { flex:none; font:11px/1.5 ui-monospace,monospace; padding:0 4px; border-radius:4px; color:var(--accent); background:var(--tint); border:1px solid var(--td-brand-color-3); }
.field-info strong span { color: var(--bad); }
.field-info :deep(:is(.t-input,.t-input-number,.t-date-picker,.t-select__wrap)) { inline-size: 100%; min-width: 0; }
.field-info code { font-size: var(--td-font-size-body-small); }
.field-actions { display:flex; flex-wrap:wrap; gap:4px 8px; justify-content:space-between; border-bottom:1px solid var(--hair); margin-bottom:12px; padding-bottom:8px; }
.field-actions .t-button { margin:0; height:auto; min-height:32px; font-size:var(--td-font-size-body-small); padding:4px 8px; border-radius:8px; }
@container schema-cell (max-width: 116px) {
  .field-top { flex-direction:column-reverse; align-items:flex-start; }
  .field-top strong { max-inline-size:100%; }
}
@container schema-cell (max-width: 65px) {
  .field-info { padding:8px 0; }
  .field-info > :not(.field-top) { display:none; }
  .field-top { align-items:center; }
  .field-top strong { writing-mode:vertical-rl; max-height:72px; font-size:11px; line-height:1.2; }
  .span-badge { writing-mode:vertical-rl; line-height:1; font-size:10px; padding:4px 0; border:0; }
}
.inspector { scroll-margin-block-start: calc(var(--bar) + 12px); }
.inspector .t-alert { margin-bottom: 12px; }
@media (min-width: 1111px) {
  .builder { flex:1 1 0; grid-template-rows:minmax(0,1fr); align-items:stretch; min-height:0 }
  .palette, .canvas, .inspector {
    min-height:0; overflow:auto; overscroll-behavior:contain;
  }
  .canvas { grid-template-rows:auto 1fr; align-content:start }
}
@media (max-width: 1110px) {
  .builder { grid-template-columns: minmax(0,1fr) minmax(258px, 36%); }
  .palette { grid-column: 1/-1; }
  .tools { grid-template-columns: repeat(6, minmax(0,1fr)); }
  .palette .t-button { width: auto; }
}
@media (max-width: 860px) {
  .builder { grid-template-columns: minmax(0,1fr); }
  .tools { grid-template-columns: repeat(3, minmax(0,1fr)); }
  .empty { min-height: 132px; }
  .field-actions .t-button { min-height:40px; font-size:var(--td-font-size-body-small); }
}
</style>
