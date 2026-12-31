<script setup lang="ts">
import { Button as TButton, Input as TInput, Option as TOption, MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { vNativeField } from '../../../components/nativeField'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { computed, reactive, ref, shallowRef, watch } from 'vue'
import { CheckIcon as Check, CloseIcon as Close, DeleteIcon as Delete, SendIcon as Promotion, BrowseIcon as View, ZoomInIcon as ZoomIn, ZoomOutIcon as ZoomOut } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import SysDict from '../../../components/SysDict.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { displayError, request } from '../../../utils/apiClient'
import { relationName } from '../../../utils/displayFormatters'
import type { PrintSource, PrintLimits, PrintTemplate, PrintInput } from '../../../types/v1.generated'
import { initialStatus, useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import HiprintFrame from './HiprintFrame.vue'
import { bindingKey, emptyLayout } from '../model/layout'
import PrintSnapshot from './PrintSnapshot.vue'

const props = defineProps<{ row?: PrintTemplate; sources: PrintSource[]; limits?: PrintLimits }>()
const emit = defineEmits<{ close: []; saved: [] }>()
const session = useSessionStore()
const frame = ref<InstanceType<typeof HiprintFrame>>()
const busy = ref(false)
const ready = ref(false)
const error = ref('')
const attempted = ref(false)
const scale = ref(100)
const preview = shallowRef<PrintTemplate>()
const saved = shallowRef(props.row)
const layout = ref(props.row?.layoutJson ?? '')
const savedLayout = ref<string>()
const invalidLayout = ref(false)
function paperDefault(code:string) {
  const option = session.dicts[code]?.find(item => item.isDefault === true && Number(item.status) !== 2)
  return option ? String(option.value) : undefined
}
const form = reactive({
  name:props.row?.name ?? undefined, code:props.row?.code ?? undefined, category:props.row?.category ?? undefined,
  status:props.row ? props.row.status : initialStatus(session.dicts.common_status),
  paperSize:props.row ? props.row.paperSize ?? undefined : paperDefault('print_paper_size'),
  orientation:props.row ? props.row.orientation ?? undefined : paperDefault('print_orientation'),
  binding:props.row?.binding,
})
// 新建模板在明确选定纸张和方向后才创建画布，首次挂载后由 hiprint 原位调整尺寸。
watch([() => form.paperSize, () => form.orientation], ([paper, orientation]) => {
  if (layout.value || !paper || !orientation) return
  try {
    layout.value = JSON.stringify(emptyLayout(paper, orientation))
    error.value = ''
  } catch (e) { error.value = displayError(e as Error) }
}, { immediate:true })
const baseline = ref(JSON.stringify(form))
const dirty = computed(() => invalidLayout.value || (savedLayout.value !== undefined && layout.value !== savedLayout.value)
  || JSON.stringify(form) !== baseline.value)
const needsSave = computed(() => !saved.value?.id || bindingKey(form.binding) !== bindingKey(saved.value.binding))
const canClose = useUnsavedForm(() => dirty.value, () => busy.value)

// 切换缓存页签时弹层里的 iframe 会销毁。在设计器组件内保留草稿，撤销到原布局即恢复干净状态。
function captureLayout() {
  if (!ready.value || !frame.value) return
  try {
    layout.value = frame.value.serialize()
    invalidLayout.value = false
  } catch {
    // 尚未通过布局校验的编辑也不能静默丢弃。
    invalidLayout.value = true
  }
}
function onReady() {
  ready.value = true
  if (savedLayout.value !== undefined) return
  // 首次加载时引擎会规范化页码等字段，使用同样的序列化结果做比较。
  captureLayout()
  savedLayout.value = layout.value
}
const chosen = computed(() => props.sources.find(item => bindingKey(item) === bindingKey(form.binding)))
function sourceLabel(source:PrintSource) {
  return (source.reportId ? t('insights.reports') + ' · ' : '') + (relationName(source.reportId || source.definitionId, source.name) || '—')
}
function choose(key:string) {
  const item = props.sources.find(s => bindingKey(s) === key)
  form.binding = item ? { type:item.type, ...(item.reportId && { reportId:item.reportId }),
    ...(item.type === 'oa' && item.definitionId && { definitionId:item.definitionId }) } : undefined
}
async function close() {
  if (await canClose()) emit('close')
}
async function clear() {
  try { await confirmAction(t('printing.confirmClear'), t('printing.clear'), t('printing.clear')) }
  catch { return }
  frame.value?.clear()
  captureLayout()
}
function showPreview() {
  if (!ready.value || busy.value || needsSave.value) return
  try { preview.value = { ...saved.value, layoutJson:frame.value!.serialize() } }
  catch (e) { error.value = displayError(e as Error) }
}
const validation = computed(() => {
  if (!attempted.value) return ''
  for (const [value, label] of [[form.name?.trim(),'common.name'], [form.code?.trim(),'common.code'],
    [form.status,'common.status'], [form.paperSize,'insights.paper'], [form.orientation,'insights.orientation']] as const) {
    if (!value) return t('form.required', { label:t(label) })
  }
  return form.binding && !chosen.value ? t('wave.unavailable') : ''
})
async function save() {
  if (!ready.value || busy.value || !session.allowed('print.manage')) return
  error.value = ''
  attempted.value = true
  if (validation.value) return
  attempted.value = false
  busy.value = true
  try {
    const id = saved.value?.id
    const body = { ...form, status:form.status!, orientation:form.orientation!, paperSize:form.paperSize!,
      layoutJson:frame.value!.serialize(), version:saved.value?.version } satisfies PrintInput
    saved.value = await request<PrintTemplate>('/print-templates' + (id ? '/' + id : ''), {
      method:id ? 'PUT' : 'POST', body:{ ...body, binding:form.binding ?? null },
    })
    baseline.value = JSON.stringify(form)
    savedLayout.value = layout.value = body.layoutJson
    invalidLayout.value = false
    MessagePlugin.success(t('common.done'))
    emit('saved')
  } catch (e) { error.value = displayError(e as Error) }
  finally { busy.value = false }
}
async function publish() {
  if (busy.value || dirty.value || !saved.value?.id || !session.allowed('print.manage')) return
  try { await confirmAction(t('printing.publishQuestion',{name:form.name!}),t('printing.publishTitle'),t('common.publish')) }
  catch { return }
  busy.value = true
  error.value = ''
  try {
    saved.value = await request<PrintTemplate>('/print-templates/' + saved.value.id + '/publish', {method:'POST'})
    MessagePlugin.success(t('printing.publishedVersion',{version:saved.value.publishedVersion!}))
    emit('saved')
  } catch (e) { error.value = displayError(e as Error) }
  finally { busy.value = false }
}
</script>

<template>
  <PageDialog class="template-designer" :model-value="true" :title="t('printing.designer')" width="min(1460px,97vw)" :before-close="close">
    <form class="designer grid min-w-0 grid-cols-1 gap-3" @submit.prevent="save">
      <div class="designer-settings grid min-w-0 grid-cols-1 gap-3">
        <div class="print-actions flex min-w-0 flex-wrap items-center gap-2">
          <t-button theme="primary" type="submit" :loading="busy" :disabled="!ready"><template #icon><Check /></template>{{ t('printing.draft') }}</t-button>
          <t-button theme="default" variant="outline" :disabled="busy || !ready || needsSave" @click="showPreview"><template #icon><View /></template>{{ t('common.preview') }}</t-button>
          <t-button theme="default" variant="outline" :disabled="busy || !ready || !saved?.id || dirty" @click="publish"><template #icon><Promotion /></template>{{ t('common.publish') }}</t-button>
          <t-button theme="default" variant="outline" :disabled="busy || !ready" @click="clear"><template #icon><Delete /></template>{{ t('printing.clear') }}</t-button>
          <div class="zoom inline-flex max-w-full flex-wrap items-center gap-2">
            <t-button theme="default" variant="outline" :disabled="scale <= 30 || busy" @click="scale -= 10"><template #icon><ZoomOut /></template>{{ t('printing.zoomOut') }}</t-button>
            <span>{{ scale }}%</span>
            <t-button theme="default" variant="outline" :disabled="scale >= 180 || busy" @click="scale += 10"><template #icon><ZoomIn /></template>{{ t('printing.zoomIn') }}</t-button>
          </div>
        </div>
        <div class="metadata grid min-w-0 gap-3">
          <label>{{ t('common.name') }} *<t-input v-native-field v-model="form.name" :aria-label="t('common.name')" :maxlength="100" :disabled="busy" /></label>
          <label>{{ t('common.code') }} *<t-input v-native-field v-model="form.code" :aria-label="t('common.code')" :maxlength="64" :disabled="busy" /></label>
          <label>{{ t('common.category') }}<t-input v-native-field v-model="form.category" :aria-label="t('common.category')" :maxlength="64" :disabled="busy" /></label>
          <label>{{ t('common.status') }} *<SysDict v-model="form.status" mode="select" numeric code="common_status" :disabled="busy" /></label>
          <label>{{ t('insights.paper') }} *
            <SysDict mode="select" code="print_paper_size" v-model="form.paperSize" :disabled="busy" :aria-label="t('insights.paper')" />
          </label>
          <label>{{ t('insights.orientation') }} *
            <SysDict mode="select" code="print_orientation" v-model="form.orientation" :disabled="busy" :aria-label="t('insights.orientation')" />
          </label>
          <label class="binding-field" :title="chosen && sourceLabel(chosen)">{{ t('wave.binding') }}
            <AdaptiveSelect filterable :disabled="busy" :model-value="bindingKey(form.binding)" :aria-label="t('wave.binding')" @update:model-value="choose">
              <t-option value="" :label="t('wave.unbound')" />
              <t-option v-for="source in sources" :key="bindingKey(source)" :value="bindingKey(source)"
                :label="sourceLabel(source)" />
            </AdaptiveSelect>
            <small v-if="chosen" class="wrap-anywhere md:hidden">{{ sourceLabel(chosen) }}</small>
          </label>
        </div>
        <small>{{ t(form.binding?.type === 'oa' ? 'oa.printHint' : 'wave.printData') }} {{ needsSave || dirty ? t('printing.saveFirst') : '' }}</small>
        <ListQueryError :error="validation || error" />
      </div>
      <p v-if="!layout" class="rounded-lg bg-surface p-4 text-center text-muted">{{ t('form.required',{label:t(!form.paperSize ? 'insights.paper' : 'insights.orientation')}) }}</p>
      <HiprintFrame v-else ref="frame" :layout-json="layout" :limits="limits" :source="chosen" :disabled="busy"
        :paper-size="form.paperSize!" :orientation="form.orientation!" :scale="scale/100"
        @ready="onReady" @changed="captureLayout" @escape="close" @error="error=$event" />
    </form>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="busy" @click="close"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
    </template>
    <PrintSnapshot v-if="preview" :row="preview" :history="false" @close="preview=undefined" />
  </PageDialog>
</template>
<style scoped>
@media (width > 840px) {
  .designer { display:flex; flex-direction:column; min-height:0; flex:1 1 auto }
  .designer-settings { min-height:0; overflow:auto; overscroll-behavior:contain }
  /* 矮屏先收缩参数区，保留可用画布。常规高度由画布填满其余空间。 */
  .designer > :deep(.print-frame) { flex:1 0 auto; flex-basis:min(192px,28dvh); min-height:0; height:auto }
}
.metadata { grid-template-columns:repeat(auto-fit,minmax(min(160px,100%),1fr)) }
.metadata .binding-field { grid-column:span 2 }
.metadata label { min-width:0; display:grid; gap:4px }
small { color:var(--muted) }
.print-actions .t-button { margin:0; padding-inline:12px }
@media (max-width:600px) { .metadata { grid-template-columns:minmax(0,1fr) } .metadata .binding-field { grid-column:1/-1 } }
</style>
