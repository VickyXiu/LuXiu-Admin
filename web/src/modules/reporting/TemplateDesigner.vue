<script setup lang="ts">
import { computed, reactive, ref, shallowRef } from 'vue'
import { Check, Close, Delete, Promotion, RefreshRight, View, ZoomIn, ZoomOut } from '@element-plus/icons-vue'
import { ElButton, ElInput, ElMessage, ElMessageBox, ElOption, ElSelect } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import SysDict from '../../components/SysDict.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import { displayError, request } from '../../utils/apiClient'
import type { PrintSource, PrintLimits, PrintTemplate, PrintInput } from '../../types/v1.generated'
import { initialStatus, useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import HiprintFrame from '../printing/components/HiprintFrame.vue'
import { bindingKey, emptyLayout, paperSizes } from '../printing/layout'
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
const layout = ref(props.row ? props.row.layoutJson! : JSON.stringify(emptyLayout()))
const savedLayout = ref<string>()
const invalidLayout = ref(false)
const form = reactive({
  name:props.row?.name, code:props.row?.code, category:props.row?.category,
  status:props.row ? props.row.status : initialStatus(session.dicts.common_status),
  paperSize:props.row ? props.row.paperSize : 'A4',
  orientation:props.row ? props.row.orientation : 'PORTRAIT',
  binding:props.row?.binding,
})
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
function choose(key:string) {
  const item = props.sources.find(s => bindingKey(s) === key)
  form.binding = item ? { type:item.type, ...(item.reportId && { reportId:item.reportId }),
    ...(item.type === 'oa' && item.definitionId && { definitionId:item.definitionId }) } : undefined
}
async function close() {
  if (await canClose()) emit('close')
}
async function clear() {
  try { await ElMessageBox.confirm(t('printing.confirmClear'), t('printing.clear'), { type:'warning' }) }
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
    ElMessage.success(t('common.done'))
    emit('saved')
  } catch (e) { error.value = displayError(e as Error) }
  finally { busy.value = false }
}
async function publish() {
  if (busy.value || dirty.value || !saved.value?.id || !session.allowed('print.manage')) return
  try { await ElMessageBox.confirm(t('printing.publishQuestion',{name:form.name!}),t('printing.publishTitle')) }
  catch { return }
  busy.value = true
  error.value = ''
  try {
    saved.value = await request<PrintTemplate>('/print-templates/' + saved.value.id + '/publish', {method:'POST'})
    ElMessage.success(t('printing.publishedVersion',{version:saved.value.publishedVersion!}))
    emit('saved')
  } catch (e) { error.value = displayError(e as Error) }
  finally { busy.value = false }
}
</script>

<template>
  <PageDialog :model-value="true" :title="t('printing.designer')" width="min(1460px,97vw)" :before-close="close">
    <form class="designer" @submit.prevent="save">
      <div class="print-actions">
        <el-button :icon="Check" type="primary" native-type="submit" :loading="busy" :disabled="!ready">{{ t('printing.draft') }}</el-button>
        <el-button :icon="View" :disabled="busy || !ready || needsSave" @click="showPreview">{{ t('common.preview') }}</el-button>
        <el-button :icon="Promotion" :disabled="busy || !ready || !saved?.id || dirty" @click="publish">{{ t('common.publish') }}</el-button>
        <el-button :icon="Delete" :disabled="busy || !ready" @click="clear">{{ t('printing.clear') }}</el-button>
        <el-button :icon="RefreshRight" :disabled="busy || !ready" @click="form.orientation = form.orientation === 'PORTRAIT' ? 'LANDSCAPE' : 'PORTRAIT'">
          {{ t('insights.orientation') }} · {{ t('insights.' + form.orientation) }}
        </el-button>
        <div class="zoom">
          <el-button :icon="ZoomOut" :disabled="scale <= 30 || busy" @click="scale -= 10">{{ t('printing.zoomOut') }}</el-button>
          <span>{{ scale }}%</span>
          <el-button :icon="ZoomIn" :disabled="scale >= 180 || busy" @click="scale += 10">{{ t('printing.zoomIn') }}</el-button>
        </div>
      </div>
      <div class="metadata">
        <label>{{ t('common.name') }} *<el-input v-model="form.name" maxlength="100" :disabled="busy" /></label>
        <label>{{ t('common.code') }} *<el-input v-model="form.code" maxlength="64" :disabled="busy" /></label>
        <label>{{ t('common.category') }}<el-input v-model="form.category" maxlength="64" :disabled="busy" /></label>
        <label>{{ t('common.status') }} *<SysDict v-model="form.status" mode="select" numeric code="common_status" :disabled="busy" /></label>
        <label>{{ t('insights.paper') }} *
          <el-select v-model="form.paperSize" :disabled="busy">
            <el-option v-for="paper in Object.keys(paperSizes)" :key="paper" :value="paper" />
          </el-select>
        </label>
        <label>{{ t('wave.binding') }}
          <el-select filterable :disabled="busy" :model-value="bindingKey(form.binding)" :aria-label="t('wave.binding')" @update:model-value="choose">
            <el-option value="" :label="t('wave.unbound')" />
            <el-option v-for="source in sources" :key="bindingKey(source)" :value="bindingKey(source)"
              :label="source.reportId ? t('insights.reports')+' · '+source.name+' · '+source.reportId : source.name || source.type!" />
          </el-select>
        </label>
      </div>
      <small>{{ t(form.binding?.type === 'oa' ? 'oa.printHint' : 'wave.printData') }} {{ needsSave || dirty ? t('printing.saveFirst') : '' }}</small>
      <ListQueryError :error="validation || error" />
      <HiprintFrame ref="frame" :layout-json="layout" :limits="limits" :source="chosen" :disabled="busy"
        :paper-size="form.paperSize!" :orientation="form.orientation!" :scale="scale/100"
        @ready="onReady" @changed="captureLayout" @escape="close" @error="error=$event" />
    </form>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="close">{{ t('common.close') }}</el-button>
    </template>
    <PrintSnapshot v-if="preview" :row="preview" :history="false" @close="preview=undefined" />
  </PageDialog>
</template>
<style scoped>
.designer { display:grid; grid-template-columns:minmax(0,1fr); gap:10px }
.metadata { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(160px,100%),1fr)); gap:10px }
.metadata label { min-width:0; display:grid; gap:5px }
small { color:var(--muted) }
.print-actions,.zoom { display:flex; align-items:center; gap:6px; flex-wrap:wrap }
.print-actions .el-button { margin:0; padding-inline:10px }
@media (max-width:600px) { .metadata { grid-template-columns:repeat(2,minmax(0,1fr)) } }
</style>
