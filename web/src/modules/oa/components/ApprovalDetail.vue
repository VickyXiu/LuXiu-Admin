<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Alert as TAlert, Avatar as TAvatar, Button as TButton, Dropdown as TDropdown, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import { computed, h, defineAsyncComponent, onActivated, onDeactivated, ref, shallowRef, watch } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { useMediaQuery } from '@vueuse/core'
import { TimeIcon as Clock, CloseIcon as Close, TaskCheckedIcon as DocumentChecked, LinkIcon as Link, ViewListIcon as List, EllipsisIcon as MoreFilled, PrintIcon as Printer, RefreshIcon as Refresh, ErrorCircleIcon as Warning } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { displayError, request } from '../../../utils/apiClient'
import { queryClient, queryScope } from '../../../utils/queryClient'
import { dateTime } from '../../../utils/displayFormatters'
import type { OaInstanceDetail, OaResubmitInput } from '../../../types/v1.generated'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { localeState, t } from '../../configuration/composables/messageStore'
import OfflineIcon from '../../../components/icons/OfflineIcon.vue'
import { acceptsEvidence, actionRequest, ownActions, taskActions, type Operation, type Reference, type ActionChoice } from '../model/actions'
import { approvalFields, prepareForm, validId, type Selections, type Values } from '../model/formModel'
import ApprovalFields from './ApprovalFields.vue'
import ActionDialog from './ActionDialog.vue'
import ApprovalProgress from './ApprovalProgress.vue'
import Deliveries from './Deliveries.vue'
import Intervention from './Intervention.vue'
import StateTag from './StateTag.vue'

const ApprovalPrint = defineAsyncComponent(() => import('./ApprovalPrint.vue'))
const props = defineProps<{ reference: Reference }>()
const emit = defineEmits<{ close: []; changed: []; again: [detail: OaInstanceDetail] }>()
const session = useSessionStore()
const icons: Record<Operation,string> = {
  claim:'ri:inbox-archive-line', unclaim:'ri:inbox-unarchive-line',
  approve:'ri:check-line', reject:'ri:close-circle-line', return:'ri:arrow-go-back-line',
  transfer:'ri:share-forward-line', delegate:'ri:user-shared-line', 'add-before':'ri:user-add-line',
  'add-after':'ri:user-add-line', 'remove-sign':'ri:user-unfollow-line', cc:'ri:mail-send-line',
  resubmit:'ri:send-plane-line', withdraw:'ri:arrow-go-back-line', remind:'ri:notification-3-line',
}
const { context, id } = props.reference
const url = (context === 'task' ? '/oa/tasks/' : context === 'cc' ? '/oa/tasks/cc/' : '/oa/instances/') + id
const pending = ref(false)
const editor = ref<InstanceType<typeof ApprovalFields>>()
const printing = ref(false)
const intervening=ref(false)
const deliveries=ref(false)
const monitor=computed(()=>context==='monitor' && session.allowed('oa.monitor'))
const action = ref<Operation>()
const issue = ref('')
const active = ref(true)
const detail = shallowRef<OaInstanceDetail>()
const values = ref<Values>({})
const selections = ref<Selections>({})
const snapshot = computed(() => JSON.stringify([values.value, selections.value]))
const original = ref(snapshot.value)
const dirty = computed(() => original.value !== snapshot.value)
const commentDirty=ref(false)
const commenting=ref(false)
const canClose = useUnsavedForm(() => dirty.value || commentDirty.value, () => pending.value || commenting.value)
const commentOpen=computed(()=>commentDirty.value || commenting.value)
async function close() { if (await canClose()) emit('close') }

const { data: live, isFetching, refetch, error } = useQuery({
  queryKey: computed(() => ['oa-detail', queryScope.value, localeState.code, context, id]),
  enabled: active, gcTime: 0,
  queryFn: async ({ signal }) => {
    const result = await request<OaInstanceDetail>(url, { signal, query:context === 'monitor' ? { scope:'ALL' } : undefined })
    if (!result.instance?.id) throw new Error(t('common.readFailed'))
    approvalFields(result)
    return result
  },
  refetchInterval: query => active.value && !pending.value && !query.state.error && query.state.data?.instance?.status === 'RUNNING' ? 15000 : false,
}, queryClient)
onDeactivated(() => { active.value=false })
onActivated(() => { active.value=true })

const taskOf = (info?:OaInstanceDetail) => context === 'task' ? info?.tasks?.find(row=>row.id===id) : undefined
const task = computed(() => taskOf(detail.value))
const row = computed(() => detail.value?.instance)
const businessLink = computed(() => {
  const path = row.value?.detailRoute
  return path && /^\/[\w-]+(?:\/[\w.-]+)*(?:\?[a-zA-Z][\w]*=[\w.-]+)?$/.test(path) ? path : undefined
})
const stale = computed(() => !!detail.value && !!live.value && (detail.value.instance?.version !== live.value.instance?.version ||
  task.value?.version !== taskOf(live.value)?.version || task.value?.status !== taskOf(live.value)?.status))
function apply(info: OaInstanceDetail) {
  values.value = { ...info.data }
  selections.value = {}
  original.value = snapshot.value
  detail.value = info
}
watch(live, info => {
  if (!info || pending.value || action.value || intervening.value) return
  if (!dirty.value) apply(info)
}, { immediate:true })
async function refresh() {
  if (commenting.value || dirty.value && !await canClose()) return
  const result = await refetch()
  if (result.isSuccess) apply(result.data)
}
const actions = computed<Operation[]>(() => {
  const uid = session.current?.userId
  if (!detail.value) return []
  if (task.value) return taskActions(task.value,detail.value,uid,session.allowed)
  return context === 'mine' ? ownActions(detail.value,uid,session.allowed) : []
})
const writable = computed(() => actions.value.includes('approve') || actions.value.includes('resubmit'))
const mobile = useMediaQuery('(max-width: 860px)')
const initiatorName = computed(() => readableOaName(row.value?.initiatorId,row.value?.initiatorName))
const extra = computed(() => mobile.value && actions.value.length > 3 ? actions.value.slice(2) : [])
const extraOptions = computed(() => extra.value.map(op => ({
  value: op, content: t('oa.'+op), prefixIcon: () => h(OfflineIcon, { name:icons[op] }), onClick: () => choose(op),
})))
const primary = computed(() => extra.value.length ? actions.value.slice(0,2) : actions.value)
const form = computed(() => ({ ...detail.value, selections: actions.value.includes('resubmit') ? detail.value?.selections : [] }))
const unread = computed(() => context === 'cc' && detail.value?.copies?.some(cc => cc.id===id && !cc.readAt))
const canRestart = computed(() => context === 'mine' && session.current?.userId === row.value?.initiatorId &&
  !!row.value?.definitionId && ['APPROVED','REJECTED','WITHDRAWN','TERMINATED'].includes(row.value.status ?? '') && session.allowed('oa.start'))
async function read() {
  if (pending.value || !unread.value || !session.allowed('oa.cc.view')) return
  pending.value=true
  try {
    await request(url + '/read', { method:'PUT' })
    emit('changed')
    const result = await refetch()
    if (result.isSuccess) apply(result.data)
  } catch (e) { MessagePlugin.error(displayError(e as Error)) }
  finally { pending.value=false }
}
async function choose(op: Operation) {
  if (pending.value || stale.value || !actions.value.includes(op)) return
  if (op === 'approve' || op === 'resubmit') {
    if (!await editor.value?.validate() || !prepareForm(form.value,values.value,selections.value).valid) {
      MessagePlugin.warning(t('error.OA_FIELD_INVALID'))
      return
    }
    if (pending.value || action.value || stale.value || !actions.value.includes(op)) return
  }
  issue.value = ''
  action.value = op
}
function command(op:Operation, choice:ActionChoice) {
  const version = row.value?.version
  if (version == null || !row.value?.id) return
  const path = '/oa/instances/' + row.value.id + '/' + op
  const base = { version, comment:choice.comment?.trim() || null }
  if (op === 'withdraw' || op === 'remind') return { path, body:base }
  const { data, selections: picks, valid } = prepareForm(form.value, values.value, selections.value)
  if ((op === 'resubmit' || op === 'approve') && !valid) return
  if (op === 'resubmit') return { path, body:{ ...base, data, selections:picks } satisfies OaResubmitInput }
  if (task.value) return actionRequest(op,task.value,choice,data)
}
async function execute(choice: ActionChoice) {
  const op = action.value
  if (pending.value || !op || !actions.value.includes(op) || stale.value) return
  if (acceptsEvidence(op) && detail.value?.actionPolicy?.signatureRequired && !validId(choice.signatureFileId)) {
    issue.value=t('error.OA_SIGNATURE_REQUIRED')
    return
  }
  const next = command(op, choice)
  if (!next) { issue.value=t('error.OA_FIELD_INVALID'); return }
  pending.value=true
  issue.value=''
  try {
    await request(next.path,{method:'POST',body:next.body})
    original.value=snapshot.value
    action.value=undefined
    MessagePlugin.success(t('common.completed'))
    emit('changed')
    if (op === 'claim') {
      const result=await refetch()
      if (result.isSuccess) apply(result.data)
      else emit('close')
      return
    }
    emit('close')
  } catch (e) {
    issue.value=displayError(e as Error)
    if ((e as {status?:number}).status === 409) void refetch()
  } finally { pending.value=false }
}
</script>
<template>
  <PageDialog :model-value="true" :preparing="!detail && isFetching" :title="t('oa.detail')" width="min(1130px, 96vw)" class="oa-detail"
    :before-close="close">
    <ListQueryError :error="error ? displayError(error) : ''" retryable @retry="refresh" />
    <template v-if="detail && row">
      <header class="doc-hero">
        <div class="doc-title">
          <h2>{{ row.title }}</h2>
          <StateTag :state="row.status" />
        </div>
        <div class="doc-meta">
          <span v-if="row.processName" :title="t('oa.workflow')">{{ readableOaName(row.definitionId,row.processName) || '—' }}</span>
          <code :title="t('oa.serialNo')">{{ readableOaName(row.id,row.serialNo) || '—' }}</code>
          <span v-if="initiatorName" class="initiator" :title="t('oa.initiator')">
            <t-avatar size="24px" aria-hidden="true">{{ Array.from(initiatorName)[0] }}</t-avatar>
            {{ initiatorName }}
          </span>
          <span v-if="row.createdAt" :title="t('oa.submittedAt')">
            <span><Clock /></span><time :datetime="row.createdAt">{{ dateTime(row.createdAt) }}</time>
          </span>
        </div>
        <t-button theme="default" variant="outline" :loading="isFetching" :disabled="pending" @click="refresh"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
      </header>
      <Transition name="form-feedback">
        <t-alert v-if="stale" theme="warning" :title="t('oa.refreshPrompt')" />
      </Transition>
      <div class="request-grid grid min-w-0 items-start">
        <section class="form-area">
          <ApprovalFields ref="editor" :form="form" :values="values" :selections="selections" document-mode
            :custom="row.bindingMode==='CUSTOM_ROUTE'" :readonly="!writable" :disabled="pending || stale">
            <template #heading="{ count, editable }">
              <header class="sheet-head">
                <h3>{{ t(row.bindingMode==='CUSTOM_ROUTE' ? 'oa.detail' : 'oa.form') }}</h3>
                <span v-if="count">{{ t('oa.fieldCount', { count }) }}</span>
                <t-tag variant="light-outline" v-if="!editable" theme="primary" data-tone="info">{{ t('oa.access.READONLY') }}</t-tag>
              </header>
              <p v-if="row.bindingMode==='CUSTOM_ROUTE'">
                {{ t('oa.businessKey') }} · {{ readableOaName(row.id, row.businessKey) || '—' }}
                <t-button theme="primary" variant="text" v-if="businessLink" @click="$router.push(businessLink)"><template #icon><Link /></template>{{ t('oa.viewBusiness') }}</t-button>
              </p>
              <p v-if="task" class="tag-line"><span>{{ readableOaName(task.nodeKey,task.nodeName) || '—' }} · {{ t('oa.kind.'+task.kind, {}, '—') }}</span><StateTag :state="task.status" />
                <StateTag v-if="task.claimState && task.claimState !== task.status" group="claim" :state="task.claimState" />
              </p>
              <p v-if="task?.dueAt">{{ t('oa.dueAt') }} · {{ dateTime(task.dueAt) }}</p>
              <p v-if="task?.timeoutAt" class="late">{{ t('oa.timeoutAt') }} · {{ dateTime(task.timeoutAt) }}</p>
            </template>
          </ApprovalFields>
        </section>
        <ApprovalProgress :detail="live || detail" :monitor="context==='monitor'"
          @draft="(dirty,busy)=>{commentDirty=dirty; commenting=busy}" />
      </div>
      <p v-if="commentOpen" role="status" class="muted">{{ t('oa.commentPending') }}</p>
    </template>
    <template #footer>
      <div class="request-actions flex w-full min-w-0 flex-wrap items-center justify-end gap-2">
        <t-button theme="default" variant="outline" :disabled="pending" @click="close"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
        <t-button theme="default" variant="outline" v-if="monitor && row?.definitionId" @click="deliveries=true"><template #icon><List /></template>{{ t('oa.deliveries') }}</t-button>
        <t-button theme="danger" v-if="monitor && (row?.status==='RUNNING' || row?.status==='RETURNED')" variant="outline" :disabled="stale || commentOpen" @click="intervening=true"><template #icon><Warning /></template>{{ t('oa.intervention') }}</t-button>
        <t-button theme="default" variant="outline" v-if="detail?.canPrint && context!=='monitor' && session.allowed('oa.instance.print')"
          :disabled="pending" @click="printing=true"><template #icon><Printer /></template>{{ t('oa.print') }}</t-button>
        <t-button theme="primary" v-if="unread" :loading="pending" @click="read"><template #icon><DocumentChecked /></template>{{ t('oa.markRead') }}</t-button>
        <t-button theme="primary" v-if="canRestart" :disabled="commentOpen" @click="emit('again',detail!)"><template #icon><Refresh /></template>{{ t('oa.again') }}</t-button>
        <t-button :theme="['approve','resubmit','remind','claim'].includes(op) ? 'primary' : ['reject','withdraw'].includes(op) ? 'danger' : 'default'" v-for="op in primary" :key="op" :disabled="pending || stale || commentOpen"
          :variant="op==='reject' || op==='withdraw' ? 'outline' : 'base'" @click="choose(op)">
          <template #icon><OfflineIcon :name="icons[op]" /></template>{{ t('oa.'+op) }}
        </t-button>
        <t-dropdown max-column-width="var(--lx-dropdown-width)" v-if="extra.length" trigger="click" placement="top" :disabled="pending || stale || commentOpen"
          :options="extraOptions">
          <t-button theme="default" variant="outline" :disabled="pending || stale || commentOpen"><template #icon><MoreFilled /></template>{{ t('table.more') }}</t-button>
        </t-dropdown>
      </div>
    </template>
  </PageDialog>
  <ActionDialog v-if="action && detail" :detail="detail" :task="task" :action="action" :pending="pending" :issue="issue" :stale="stale"
    :has-edits="dirty" @close="action=undefined" @confirm="execute" />
  <ApprovalPrint v-if="printing && row?.id" :reference="reference" :instance-id="row.id" @close="printing=false" />
  <Deliveries v-if="monitor && deliveries && row?.definitionId" :definition-id="row.definitionId" :instance-id="row.id"
    :name="row.title" @close="deliveries=false" />
  <Intervention v-if="monitor && intervening && detail" :detail="detail" :stale="stale" @close="intervening=false"
    @changed="emit('changed');emit('close')" />
</template>
<style scoped>
.doc-hero {
  display:grid;
  grid-template-columns:minmax(0,1fr) auto;
  align-items:center;
  gap:8px var(--gap);
  padding:var(--panel-inset);
  margin-bottom:var(--gap);
  border:1px solid var(--hair);
  border-radius:12px;
  background:linear-gradient(110deg,color-mix(in srgb,var(--td-brand-color) 5%,var(--panel)),var(--sub) 75%);
  overflow-wrap:anywhere;
}
.doc-title, .doc-meta, .doc-meta span, .sheet-head { display:flex; align-items:center; gap:8px; min-width:0; flex-wrap:wrap }
.doc-title h2 { font-size:18px; font-weight:600; margin:0; line-height:1.45; color:var(--ink) }
.doc-meta { gap:8px 16px; color:var(--muted); font-size:var(--td-font-size-body-small); line-height:1.5 }
.doc-meta span { gap:4px; flex-wrap:nowrap }
.doc-meta code {
  font:12px/1.5 ui-monospace,Consolas,monospace;
  padding:4px 8px;
  background:var(--panel);
  border:1px solid var(--border);
  border-radius:4px;
}
.doc-meta time { font-variant-numeric:tabular-nums }
.initiator .t-avatar { color:var(--accent); background:var(--td-brand-color-light); font-size:var(--td-font-size-body-small) }
.doc-hero .t-button { grid-column:2; grid-row:1/3; margin:0 }
.request-grid { grid-template-columns:minmax(0,1.25fr) minmax(0,.85fr); gap:var(--gap) }
.form-area { min-width:0; border:1px solid var(--border); border-radius:8px; overflow:clip; overflow-wrap:anywhere }
.sheet-head { background:var(--sub); min-height:44px; padding:8px 16px; color:var(--quiet); font-size:var(--td-font-size-body-small); border-bottom:1px solid var(--border) }
.sheet-head h3 { display:flex; gap:8px; align-items:center; color:var(--ink); font-size:var(--font-emphasis); margin:0 }
.sheet-head h3::before { content:""; width:4px; height:16px; border-radius:4px; background:var(--td-brand-color) }
.sheet-head .t-tag { margin-inline-start:auto }
.form-area :deep(p) { margin:0; padding:12px 16px; line-height:1.5 }
.late { color:var(--td-error-color) }
.request-actions .t-button { margin:0; max-width:100%; height:auto; min-height:var(--td-comp-size-m); white-space:normal; line-height:1.3 }
@media(max-width:860px) {
  .doc-hero { padding:12px; gap:8px }
  .doc-hero .t-button { grid-row:1; align-self:start }
  .doc-title h2 { font-size:16px; text-wrap:balance }
  .doc-meta { grid-column:1/-1; gap:8px 12px; font-size:var(--td-font-size-body-small) }
  .request-grid { grid-template-columns:minmax(0,1fr) }
  .request-actions { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)) }
  .request-actions > :last-child:nth-child(odd) { grid-column:1/-1 }
  .request-actions .t-button { padding:8px; min-height:36px; width:100%; overflow-wrap:anywhere }
}
</style>
