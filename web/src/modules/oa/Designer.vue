<script setup lang="ts">
import { computed, defineAsyncComponent, nextTick, ref, shallowRef } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { ElCollapseTransition, ElAlert, ElButton, ElForm, ElFormItem, ElInput, ElMessage, ElMessageBox, ElTabPane, ElTabs } from 'element-plus'
import { Check, Close, DocumentChecked } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import ListQueryError from '../../components/ListQueryError.vue'
import SysDict from '../../components/SysDict.vue'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import { displayError, request } from '../../utils/apiClient'
import { queryClient, queryScope } from '../../utils/queryClient'
import type { OaDefinitionDetail, OaDefinitionInput, OaVersionDetail, OaWebhookInfo } from '../../types/v1.generated'
import { useSnapshot } from '../collaboration/activity'
import { initialStatus, useSessionStore, type DictOption } from '../identity/stores/sessionStore'
import { parseFields, type BuilderField } from '../devtools/formSchema'
import { t } from '../localization/messages'
import { validId, required } from './formModel'
import { readableOaName } from './options'
import { flowProblem, skeleton, validCode, walk, type Step } from './flow'
import { designerGraph } from './graph'
import { bindingModes, validHook, validRoute, type HookDraft } from './policies'
import ProtocolChoice from './ProtocolChoice.vue'
import WebhookSettings from './WebhookSettings.vue'
import StepEditor from './StepEditor.vue'
import OaPicker from './OaPicker.vue'

const FlowCanvas = defineAsyncComponent(() => import('./FlowCanvas.vue'))
const props = defineProps<{ id?:string; readonly?:boolean; version?:number }>()
const emit = defineEmits<{close:[]; saved:[]}>()
const session = useSessionStore()
const readonly = computed(() => !!props.readonly || props.version != null || !session.allowed('oa.definition.manage'))
const activeCategory = (item: DictOption) => Number(item.status) !== 2
const categories = computed(() => session.dicts.oa_process_category?.filter(activeCategory) ?? [])
const path = '/oa/definitions'
const base = path+'/'+props.id
const { data: source, load, loading, error } = useSnapshot<OaDefinitionDetail | OaVersionDetail>(
  props.version == null ? base : base+'/versions/'+props.version)
const historicalTemplate = computed(() => {
  const detail = source.value
  if (!detail || !('version' in detail)) return '—'
  const snapshotId = detail.version?.printTemplateVersionId
  return readableOaName(snapshotId, detail.printTemplateName) ?? (validId(snapshotId) ? t('printing.version') : '—')
})
type Draft = Partial<Omit<OaDefinitionInput,'webhook'>> & { nodes: Step[]; webhook?:HookDraft }
const draft = ref<Draft>({nodes:[]})
const savedHook = shallowRef<OaWebhookInfo>()
const custom = computed(()=>draft.value.bindingMode==='CUSTOM_ROUTE')
const frozen = shallowRef<BuilderField[]>()
const original = ref('')
const current = ref('')
const tab = ref('info')
const pending = ref(false)
const issue = ref('')
const submitted = ref(false)
const panel = ref<HTMLElement>()
const canvas = ref<InstanceType<typeof FlowCanvas>>()
const graph = computed(() => designerGraph(draft.value.nodes))
const snapshot = computed(() => JSON.stringify(draft.value))
const canClose = useUnsavedForm(() => !readonly.value && !!original.value && original.value!==snapshot.value, () => pending.value)
async function close() { if (await canClose()) emit('close') }
const schema = useQuery({
  queryKey:computed(() => ['oa-fields',queryScope.value,draft.value.formId] as const),
  enabled:computed(() => props.version==null && session.allowed('oa.definition.manage') && validId(draft.value.formId)),
  gcTime:0,
  queryFn:async ({signal,queryKey}) => parseFields(JSON.stringify(await request<unknown[]>(path+'/forms/'+queryKey[2]+'/fields',{signal}))),
},queryClient)
const fields = computed(() => custom.value ? [] : frozen.value ?? schema.data.value ?? [])
const errors = computed(() => {
  const row = draft.value
  const result:Record<string,string> = {}
  if (!row.name?.trim()) result.name=required(t('oa.name'))
  if (!row.code?.trim()) result.code=required(t('oa.processCode'))
  else if (!validCode(row.code.trim())) result.code=t('oa.invalidCode')
  if (!row.category || !categories.value.some(entry=>String(entry.value)===row.category)) result.category=t('error.OA_CATEGORY_INVALID')
  if (!row.status || !session.dicts.common_status?.some(item=>Number(item.value)===row.status && Number(item.status)!==2)) result.status=required(t('common.status'))
  if (!bindingModes.some(mode=>mode===row.bindingMode)) result.bindingMode=required(t('oa.bindingMode'))
  else if (custom.value) {
    if (!row.businessType || !validCode(row.businessType)) result.businessType=t('error.OA_BINDING_INVALID')
    if (!validRoute(row.detailRoute ?? '')) result.detailRoute=t('error.OA_BINDING_INVALID')
  } else if (!validId(row.formId) || !fields.value.length || schema.error.value) result.formId=t('error.OA_FORM_INVALID')
  if (!validHook(row.webhook,savedHook.value)) result.webhook=t('error.OA_WEBHOOK_INVALID')
  return result
})
async function open() {
  issue.value=''
  if (!props.id) {
    const category = categories.value.find(item=>item.isDefault===true)
    draft.value={nodes:skeleton(),status:initialStatus(session.dicts.common_status),category:category ? String(category.value) : undefined}
  } else {
    if (!await load() || !source.value) return
    const detail = source.value
    const row = 'definition' in detail ? detail.definition : (detail as OaVersionDetail).version
    if (!row || !detail.nodes) { issue.value=t('error.OA_FLOW_INVALID'); return }
    try {
      const nodes:Step[] = JSON.parse(JSON.stringify(detail.nodes))
      draft.value = { code:row.code ?? undefined,name:row.name ?? undefined,category:row.category ?? undefined,
        bindingMode:row.bindingMode ?? undefined,businessType:row.businessType,detailRoute:row.detailRoute,
        formId:row.formId, nodes, version:row.version }
      if ('definition' in detail && detail.definition) {
        const {status,printTemplateId,remark} = detail.definition
        savedHook.value=detail.webhook
        Object.assign(draft.value,{status,printTemplateId,remark})
      } else if ('fields' in detail) {
        frozen.value = parseFields(JSON.stringify(detail.fields))
        tab.value='node'
      }
    } catch (e) { issue.value=displayError(e as Error); return }
  }
  current.value = draft.value.nodes[0]?.key ?? ''
  original.value=snapshot.value
}
function choose(key:string, focus=true) {
  current.value=key
  tab.value='node'
  void nextTick(() => {
    if (panel.value) panel.value.scrollTop=0
    if (focus) canvas.value?.center()
  })
}
async function changeBinding(mode:string) {
  const row=draft.value
  if (readonly.value || mode===row.bindingMode) return
  if (row.formId && !await bind()) return
  if (custom.value && (row.businessType || row.detailRoute)) {
    try { await ElMessageBox.confirm(t('oa.routeChange'),t('form.confirm'),{type:'warning'}) } catch { return }
  }
  row.bindingMode=mode || undefined
  delete row.businessType
  delete row.detailRoute
}
async function bind(value?:string|string[]) {
  const id = typeof value==='string' ? value : undefined
  const row = draft.value
  if (id===row.formId || readonly.value) return
  if (row.formId && [...walk(row.nodes)].some(({step})=>Object.keys(step.fieldPermissions??{}).length ||
      step.selector?.type==='FORM_USER' || step.subProcess?.fieldMap ||
      step.branches?.some(lane=>lane.conditions?.some(rule=>rule.source==='FIELD'||rule.source==='DICT')))) {
    try { await ElMessageBox.confirm(t('oa.formChange'),t('form.confirm'),{type:'warning'}) } catch { return }
    for (const {step} of walk(row.nodes)) {
      if (step.fieldPermissions) step.fieldPermissions={}
      if (step.selector?.type==='FORM_USER') delete step.selector
      if (step.subProcess) delete step.subProcess.fieldMap
      for (const lane of step.branches ?? []) {
        if (lane.conditions) lane.conditions=lane.conditions.filter(rule=>rule.source!=='FIELD' && rule.source!=='DICT')
      }
    }
  }
  row.formId=id
  return true
}
function validateInfo() {
  submitted.value=true
  issue.value=''
  if (Object.keys(errors.value).length) {
    tab.value='info'
    if (panel.value) panel.value.scrollTop=0
    return false
  }
  return true
}
function check() {
  if (!validateInfo()) return
  const problem=flowProblem(draft.value.nodes,fields.value,session.dicts,props.id)
  if (problem) {
    issue.value=problem.message
    choose(problem.key)
  } else ElMessage.success(t('oa.valid'))
}
async function save() {
  if (pending.value || readonly.value || !validateInfo()) return
  const row=draft.value
  if (!row.name || !row.code || !row.bindingMode || !row.status || !row.category) return
  const body:Omit<OaDefinitionInput,'webhook'> & {webhook?:HookDraft}={
    name:row.name.trim(),code:row.code.trim(),bindingMode:row.bindingMode,printTemplateId:row.printTemplateId ?? null,
    ...(custom.value ? {businessType:row.businessType,detailRoute:row.detailRoute} : {formId:row.formId}),
    ...(row.webhook !== undefined && {webhook:row.webhook}),
    category:row.category,status:row.status,nodes:row.nodes,remark:row.remark,version:row.version,
  }
  pending.value=true
  try {
    await request(props.id ? base : path,{ method:props.id?'PUT':'POST',body })
    original.value=snapshot.value
    ElMessage.success(t('oa.finishDraft'))
    emit('saved')
  } catch (e) { issue.value=displayError(e as Error) }
  finally { pending.value=false }
}
void open()
</script>
<template>
  <PageDialog :model-value="true" append-to-body align-center class="oa-designer" :before-close="close"
    width="min(1360px,97vw)" :title="version ? t('oa.versionDetail')+' · '+version : t('oa.designer')">
    <ListQueryError v-if="error" :error="error" retryable @retry="open" />
    <p v-if="loading">{{ t('common.loading') }}</p>
    <Transition name="form-feedback"><el-alert v-if="issue" :title="issue" type="error" @close="issue=''" /></Transition>
    <div v-if="original" class="designer-workspace">
      <FlowCanvas ref="canvas" :graph="graph" :current="current" interactive @select="choose($event.key,false)" />
      <aside ref="panel" class="properties">
        <el-tabs v-model="tab">
          <el-tab-pane name="info" :label="t('oa.info')">
            <el-form label-position="top" :disabled="readonly || pending" @submit.prevent>
              <p class="hint">{{ t(readonly ? 'oa.versionHint' : 'oa.bindingHint') }}</p>
              <el-form-item :label="t('oa.name')" required :error="submitted ? errors.name : ''">
                <el-input v-model="draft.name" maxlength="100" :aria-label="t('oa.name')" />
              </el-form-item>
              <el-form-item :label="t('oa.processCode')" required :error="submitted ? errors.code : ''">
                <el-input v-model="draft.code" maxlength="64" :aria-label="t('oa.processCode')" />
                <small v-if="!readonly">{{ t('oa.codeHint') }}</small>
              </el-form-item>
              <el-form-item :label="t('oa.category')" required :error="submitted ? errors.category : ''">
                <SysDict v-model="draft.category" code="oa_process_category" mode="select" :filter="activeCategory" clearable :aria-label="t('oa.category')" />
                <small v-if="!readonly && !categories.length">{{ t('oa.emptyCategory') }}</small>
              </el-form-item>
              <el-form-item v-if="!version" :label="t('common.status')" required :error="submitted ? errors.status : ''">
                <SysDict v-model="draft.status" mode="radio" code="common_status" numeric />
              </el-form-item>
              <el-form-item :label="t('oa.bindingMode')" required :error="submitted ? errors.bindingMode : ''">
                <ProtocolChoice :model-value="draft.bindingMode" group="binding" :codes="bindingModes"
                  :label="t('oa.bindingMode')" @update:model-value="changeBinding" />
              </el-form-item>
              <el-collapse-transition>
                <div v-if="custom">
                  <el-form-item :label="t('oa.businessType')" required :error="submitted ? errors.businessType : ''">
                    <el-input v-model.trim="draft.businessType" maxlength="64" :aria-label="t('oa.businessType')" />
                  </el-form-item>
                  <el-form-item :label="t('oa.detailRoute')" required :error="submitted ? errors.detailRoute : ''">
                    <el-input v-model.trim="draft.detailRoute" maxlength="256" :aria-label="t('oa.detailRoute')" />
                    <small>{{ t('oa.routeHint',{token:'{businessKey}'}) }}</small>
                  </el-form-item>
                </div>
              </el-collapse-transition>
              <el-collapse-transition>
                <el-form-item v-if="draft.bindingMode==='FORM_SCHEMA'" :label="t('oa.form')" required :error="submitted ? errors.formId : ''">
                  <OaPicker :readonly="readonly" :label="t('oa.form')" kind="FORM" :model-value="draft.formId" @update:model-value="bind" />
                  <ListQueryError v-if="schema.error.value" :error="displayError(schema.error.value)" retryable @retry="schema.refetch()" />
                </el-form-item>
              </el-collapse-transition>
              <el-form-item :label="t('oa.template')">
                <span v-if="version != null">{{ historicalTemplate }}</span>
                <OaPicker v-else :readonly="readonly" kind="PRINT" :model-value="draft.printTemplateId" :label="t('oa.template')"
                  @update:model-value="draft.printTemplateId = typeof $event==='string' ? $event : null" />
              </el-form-item>
              <el-form-item v-if="!version" :label="t('oa.remark')"><el-input v-model="draft.remark" type="textarea" maxlength="500" /></el-form-item>
              <WebhookSettings v-if="!version" v-model="draft.webhook" :saved="savedHook" :readonly="readonly"
                :error="submitted ? errors.webhook : ''" />
            </el-form>
          </el-tab-pane>
          <el-tab-pane name="node" :label="t('oa.node')">
            <StepEditor :tree="draft.nodes" :fields="fields" :graph="graph" :current="current"
              :readonly="readonly || pending" :definition-id="id" :custom="custom" @select="choose" />
          </el-tab-pane>
        </el-tabs>
      </aside>
    </div>
    <template #footer>
      <el-button :icon="Close" :disabled="pending" @click="close">{{ t('common.close') }}</el-button>
      <template v-if="original && !readonly">
        <el-button :icon="DocumentChecked" :disabled="pending || schema.isFetching.value" @click="check">{{ t('oa.validation') }}</el-button>
        <el-button :icon="Check" type="primary" :loading="pending" :disabled="schema.isFetching.value" @click="save">{{ t('oa.draft') }}</el-button>
      </template>
    </template>
  </PageDialog>
</template>
<style scoped>
.designer-workspace { display:grid; grid-template-columns:minmax(0,1fr) minmax(325px,34%); gap:var(--gap,14px);
  height:min(68dvh,820px); min-height:360px; min-width:0 }
.properties { overflow:auto; min-height:0; padding-inline:4px 10px; overflow-wrap:anywhere; overscroll-behavior:contain }
.properties :deep(.el-tabs__header) { position:sticky; top:0; z-index:3; background:var(--el-bg-color) }
.properties :deep(.el-tabs__content) { overflow:visible }
.properties :deep(.el-form-item__error) { position:static; width:100%; line-height:1.45 }
.properties small, .hint { color:var(--el-text-color-secondary); line-height:1.6 }
.hint { font-size:13px; margin:0 0 14px }
@media(max-width:840px) {
  .designer-workspace { grid-template-columns:minmax(0,1fr); grid-template-rows:clamp(250px,44dvh,420px) auto; height:auto }
  .properties { overflow:visible; padding:0 }
}
@media(max-width:500px) {
  :global(.oa-designer > .el-dialog__footer) { flex-wrap:nowrap; gap:6px }
  :global(.oa-designer > .el-dialog__footer > .el-button) {
    min-width:0; flex:1 1 auto; padding:6px; min-height:36px; height:auto;
    white-space:normal; overflow-wrap:anywhere; line-height:1.3; align-self:stretch
  }
}
</style>
