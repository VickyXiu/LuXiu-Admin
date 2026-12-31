<script setup lang="ts">
import { Alert as TAlert, Button as TButton, Form as TForm, FormItem as TFormItem, Input as TInput, TabPanel as TTabPanel, Tabs as TTabs, Textarea as TTextarea, MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { revealInvalidField, vNativeField } from '../../../components/nativeField'
import { computed, defineAsyncComponent, nextTick, ref, shallowRef } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { CheckIcon as Check, CloseIcon as Close, TaskCheckedIcon as DocumentChecked } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import ListQueryError from '../../../components/ListQueryError.vue'
import SysDict from '../../../components/SysDict.vue'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { displayError, request } from '../../../utils/apiClient'
import { queryClient, queryScope } from '../../../utils/queryClient'
import type { OaDefinitionDetail, OaDefinitionInput, OaVersionDetail, OaWebhookInfo } from '../../../types/v1.generated'
import { useSnapshot } from '../../collaboration/composables/useActivity'
import { initialStatus, useSessionStore, type DictOption } from '../../tenancy/composables/sessionStore'
import { parseFields, type BuilderField } from '../../devtools/model/formSchema'
import { t } from '../../configuration/composables/messageStore'
import { fieldFeedback, validId, required } from '../model/formModel'
import { readableOaName } from '../composables/useOaOptions'
import { flowProblem, skeleton, validCode, walk, type Step } from '../model/flow'
import { branchKey, designerGraph } from '../model/graph'
import { bindingModes, validHook, validRoute, type HookDraft } from '../model/policies'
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
  if (!validHook(row.webhook,savedHook.value,session.dicts.oa_hook_event)) result.webhook=t('error.OA_WEBHOOK_INVALID')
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
function resetPropertyScroll() {
  const content = panel.value?.querySelector<HTMLElement>(':scope > .t-tabs > .t-tabs__content')
  if (content) content.scrollTop = 0
}
function choose(key:string, focus=true) {
  current.value=key
  tab.value='node'
  void nextTick(() => {
    resetPropertyScroll()
    if (focus) canvas.value?.center()
  })
}
async function changeBinding(mode:string) {
  const row=draft.value
  if (readonly.value || mode===row.bindingMode) return
  if (row.formId && !await bind()) return
  if (custom.value && (row.businessType || row.detailRoute)) {
    try { await confirmAction(t('oa.routeChange'),t('form.confirm'),t('form.confirm')) } catch { return }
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
    try { await confirmAction(t('oa.formChange'),t('form.confirm'),t('form.confirm')) } catch { return }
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
    void nextTick(() => {
      if (!panel.value) return
      if (window.innerWidth > 840) resetPropertyScroll()
      else revealInvalidField(panel.value.querySelector('.t-form-item-tips, .field-error'))
    })
    return false
  }
  return true
}
function check() {
  if (!validateInfo()) return
  const problem=flowProblem(draft.value.nodes,fields.value,session.dicts,props.id)
  if (problem) {
    issue.value=problem.message
    const target = problem.lane == null ? problem.key : branchKey(problem.key,problem.lane)
    if (tab.value !== 'node' || current.value !== target) choose(target)
  } else MessagePlugin.success(t('oa.valid'))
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
    MessagePlugin.success(t('oa.finishDraft'))
    emit('saved')
  } catch (e) { issue.value=displayError(e as Error) }
  finally { pending.value=false }
}
void open()
</script>
<template>
  <PageDialog :model-value="true" align-center class="oa-designer" :before-close="close"
    width="min(1360px,97vw)" :title="version ? t('oa.versionDetail')+' · '+version : t('oa.designer')">
    <ListQueryError v-if="error" :error="error" retryable @retry="open" />
    <p v-if="loading">{{ t('common.loading') }}</p>
    <Transition name="form-feedback"><t-alert v-if="issue" :title="issue" theme="error" :close-btn="true" @close="issue=''" /></Transition>
    <div v-if="original" class="designer-workspace">
      <FlowCanvas ref="canvas" :graph="graph" :current="current" interactive @select="choose($event.key,false)" />
      <aside ref="panel" class="properties">
        <t-tabs v-model="tab" @change="resetPropertyScroll">
          <t-tab-panel :destroy-on-hide="false" value="info" :label="t('oa.info')">
            <t-form class="flow-info" label-align="top" :disabled="readonly || pending">
              <p class="hint">{{ t(readonly ? 'oa.versionHint' : 'oa.bindingHint') }}</p>
              <t-form-item :label="t('oa.name')" required-mark v-bind="fieldFeedback(submitted ? errors.name : '')">
                <t-input v-native-field v-model="draft.name" :maxlength="100" :aria-label="t('oa.name')" />
              </t-form-item>
              <t-form-item :label="t('oa.processCode')" required-mark v-bind="fieldFeedback(submitted ? errors.code : '')">
                <t-input v-native-field v-model="draft.code" :maxlength="64" :aria-label="t('oa.processCode')" />
                <small v-if="!readonly">{{ t('oa.codeHint') }}</small>
              </t-form-item>
              <t-form-item :label="t('oa.category')" required-mark v-bind="fieldFeedback(submitted ? errors.category : '')">
                <SysDict :disabled="readonly || pending" v-model="draft.category" code="oa_process_category" mode="select" :filter="activeCategory" clearable :aria-label="t('oa.category')" />
                <small v-if="!readonly && !categories.length">{{ t('oa.emptyCategory') }}</small>
              </t-form-item>
              <t-form-item v-if="!version" :label="t('common.status')" required-mark v-bind="fieldFeedback(submitted ? errors.status : '')">
                <SysDict :disabled="readonly || pending" v-model="draft.status" mode="radio" code="common_status" numeric />
              </t-form-item>
              <t-form-item :label="t('oa.bindingMode')" required-mark v-bind="fieldFeedback(submitted ? errors.bindingMode : '')">
                <ProtocolChoice :model-value="draft.bindingMode" code="oa_binding_mode"
                  :label="t('oa.bindingMode')" @update:model-value="changeBinding" />
              </t-form-item>
              <Transition name="form-feedback">
                <div v-if="custom">
                  <t-form-item :label="t('oa.businessType')" required-mark v-bind="fieldFeedback(submitted ? errors.businessType : '')">
                    <t-input v-native-field :model-value="draft.businessType ?? undefined" @update:model-value="draft.businessType=$event.trim()" :maxlength="64" :aria-label="t('oa.businessType')" />
                  </t-form-item>
                  <t-form-item :label="t('oa.detailRoute')" required-mark v-bind="fieldFeedback(submitted ? errors.detailRoute : '')">
                    <t-input v-native-field :model-value="draft.detailRoute ?? undefined" @update:model-value="draft.detailRoute=$event.trim()" :maxlength="256" :aria-label="t('oa.detailRoute')" />
                    <small>{{ t('oa.routeHint',{token:'{businessKey}'}) }}</small>
                  </t-form-item>
                </div>
              </Transition>
              <Transition name="form-feedback">
                <t-form-item v-if="draft.bindingMode==='FORM_SCHEMA'" :label="t('oa.form')" required-mark v-bind="fieldFeedback(submitted ? errors.formId : '')">
                  <OaPicker :readonly="readonly" :label="t('oa.form')" kind="FORM" :model-value="draft.formId" @update:model-value="bind" />
                  <ListQueryError v-if="schema.error.value" :error="displayError(schema.error.value)" retryable @retry="schema.refetch()" />
                </t-form-item>
              </Transition>
              <t-form-item :label="t('oa.template')">
                <span v-if="version != null">{{ historicalTemplate }}</span>
                <OaPicker v-else :readonly="readonly" kind="PRINT" :model-value="draft.printTemplateId" :label="t('oa.template')"
                  @update:model-value="draft.printTemplateId = typeof $event==='string' ? $event : null" />
              </t-form-item>
              <t-form-item v-if="!version" :label="t('oa.remark')"><t-textarea v-native-field :model-value="draft.remark ?? undefined" @update:model-value="draft.remark=$event" :maxlength="500" /></t-form-item>
              <WebhookSettings v-if="!version" v-model="draft.webhook" :saved="savedHook" :readonly="readonly"
                :error="submitted ? errors.webhook : ''" />
            </t-form>
          </t-tab-panel>
          <t-tab-panel :destroy-on-hide="false" value="node" :label="t('oa.node')">
            <StepEditor :tree="draft.nodes" :fields="fields" :graph="graph" :current="current"
              :readonly="readonly || pending" :definition-id="id" :custom="custom" @select="choose" />
          </t-tab-panel>
        </t-tabs>
      </aside>
    </div>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="pending" @click="close"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <template v-if="original && !readonly">
        <t-button theme="default" variant="outline" :disabled="pending || schema.isFetching.value" @click="check"><template #icon><DocumentChecked /></template>{{ t('oa.validation') }}</t-button>
        <t-button theme="primary" :loading="pending" :disabled="schema.isFetching.value" @click="save"><template #icon><Check /></template>{{ t('oa.draft') }}</t-button>
      </template>
    </template>
  </PageDialog>
</template>
<style scoped>
.designer-workspace {
  display:grid; flex:1 1 auto; min-width:0; min-height:0; gap:var(--gap,16px);
  grid-template-columns:minmax(0,1fr) minmax(324px,34%); grid-template-rows:minmax(0,1fr);
}
.properties { min-width:0; min-height:0; overflow-wrap:anywhere }
.properties :deep(.t-tabs__header) { position:relative; background:var(--td-bg-color-container) }
.properties :deep(.t-form-item-tips), .properties :deep(.t-input__extra) {
  position:static; width:100%; line-height:1.45; white-space:normal; overflow:visible; overflow-wrap:anywhere;
}
.properties small, .hint { color:var(--td-text-color-secondary); line-height:1.6 }
.hint { font-size:13px; margin:0 0 16px }
@media (width > 840px) {
  .properties { overflow:clip; padding-inline-start:4px }
  /* 页签头和间隔都在滚动区外，表单文字无法从下划线后面透出。 */
  .properties > :deep(.t-tabs) {
    display:grid; height:100%; grid-template-columns:minmax(0,1fr);
    grid-template-rows:auto minmax(0,1fr); row-gap:12px;
  }
  .properties > :deep(.t-tabs > .t-tabs__content) {
    min-height:0; overflow:auto; overscroll-behavior:contain; scrollbar-gutter:stable;
    padding-block-start:0; padding-block-end:12px; padding-inline-end:12px; scroll-padding-block:12px;
  }
  .flow-info > :deep(.t-form__item:has(~ .t-form__item)) { margin-block-end:20px }
}
@media(max-width:840px) {
  .designer-workspace { grid-template-columns:minmax(0,1fr); grid-template-rows:clamp(252px,44dvh,420px) auto }
  /* 手机由弹窗正文统一滚动，页签与表单处于同一文档流。 */
  .properties, .properties :deep(.t-tabs), .properties :deep(.t-tabs__content) { overflow:visible }
}
@media(max-width:500px) {
  :global(.oa-designer > .t-dialog__footer) { flex-wrap:nowrap; gap:8px }
  :global(.oa-designer > .t-dialog__footer > .t-button) {
    min-width:0; flex:1 1 auto; padding:8px; min-height:36px; height:auto;
    white-space:normal; overflow-wrap:anywhere; line-height:1.3; align-self:stretch
  }
}
</style>
