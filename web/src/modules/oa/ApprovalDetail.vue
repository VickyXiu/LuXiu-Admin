<script setup lang="ts">
import { computed, defineAsyncComponent, onActivated, onDeactivated, ref, shallowRef, watch } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { useMediaQuery } from '@vueuse/core'
import { ElAlert, ElAvatar, ElButton, ElDropdown, ElDropdownItem, ElDropdownMenu, ElForm, ElIcon, ElMessage, ElTag } from 'element-plus'
import { Clock, Close, DocumentChecked, Link, List, MoreFilled, Printer, Refresh, RefreshRight, Warning } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import ListQueryError from '../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import { displayError, request } from '../../utils/apiClient'
import { queryClient, queryScope } from '../../utils/queryClient'
import { dateTime } from '../../utils/displayFormatters'
import type { OaInstanceDetail, OaResubmitInput } from '../../types/v1.generated'
import { useSessionStore } from '../identity/stores/sessionStore'
import { localeState, t } from '../localization/messages'
import OfflineIcon from '../menu/OfflineIcon.vue'
import { acceptsEvidence, actionRequest, ownActions, taskActions, type Operation, type Reference, type ActionChoice } from './actions'
import { approvalFields, prepareForm, validId, type Selections, type Values } from './formModel'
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
const submitted = ref(false)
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
  submitted.value = false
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
const extra = computed(() => mobile.value && actions.value.length > 3 ? actions.value.slice(2) : [])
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
  } catch (e) { ElMessage.error(displayError(e as Error)) }
  finally { pending.value=false }
}
function choose(op: Operation) {
  if (pending.value || stale.value || !actions.value.includes(op)) return
  submitted.value = op === 'approve' || op === 'resubmit'
  if (submitted.value && !prepareForm(form.value,values.value,selections.value).valid) {
    ElMessage.warning(t('error.OA_FIELD_INVALID'))
    return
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
    ElMessage.success(t('common.completed'))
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
  <PageDialog :model-value="true" :title="t('oa.detail')" width="min(1130px, 96vw)" class="oa-detail"
    :before-close="close" append-to-body>
    <ListQueryError :error="error ? displayError(error) : ''" retryable @retry="refresh" />
    <p v-if="!detail && isFetching">{{ t('common.loading') }}</p>
    <template v-if="detail && row">
      <header class="doc-hero">
        <div class="doc-title">
          <h2>{{ row.title }}</h2>
          <StateTag :state="row.status" />
        </div>
        <div class="doc-meta">
          <span v-if="row.processName" :title="t('oa.workflow')">{{ row.processName }}</span>
          <code v-if="row.serialNo" :title="t('oa.serialNo')">{{ row.serialNo }}</code>
          <span v-if="row.initiatorName" class="initiator" :title="t('oa.initiator')">
            <el-avatar :size="22" aria-hidden="true">{{ Array.from(row.initiatorName.trim())[0] }}</el-avatar>
            {{ row.initiatorName }}
          </span>
          <span v-if="row.createdAt" :title="t('oa.submittedAt')">
            <el-icon><Clock /></el-icon><time :datetime="row.createdAt">{{ dateTime(row.createdAt) }}</time>
          </span>
        </div>
        <el-button :icon="Refresh" :loading="isFetching" :disabled="pending" @click="refresh">{{ t('common.refresh') }}</el-button>
      </header>
      <Transition name="form-feedback">
        <el-alert v-if="stale" type="warning" :closable="false" :title="t('oa.refreshPrompt')" />
      </Transition>
      <div class="request-grid">
        <section class="form-area">
          <el-form label-position="top" @submit.prevent>
            <ApprovalFields :form="form" :values="values" :selections="selections" :submitted="submitted" document-mode
              :custom="row.bindingMode==='CUSTOM_ROUTE'" :readonly="!writable" :disabled="pending || stale">
              <template #heading="{ count, editable }">
                <header class="sheet-head">
                  <h3>{{ t(row.bindingMode==='CUSTOM_ROUTE' ? 'oa.binding.CUSTOM_ROUTE' : 'oa.form') }}</h3>
                  <span v-if="count">{{ t('oa.fieldCount', { count }) }}</span>
                  <el-tag v-if="!editable" type="info" size="small" round>{{ t('oa.access.READONLY') }}</el-tag>
                </header>
                <p v-if="row.bindingMode==='CUSTOM_ROUTE'">
                  {{ row.businessType }} · {{ row.businessKey }}
                  <el-button v-if="businessLink" link type="primary" :icon="Link" @click="$router.push(businessLink)">{{ t('oa.viewBusiness') }}</el-button>
                </p>
                <p v-if="task">{{ task.nodeName }} · {{ t('oa.kind.'+task.kind) }} <StateTag :state="task.status" />
                  <StateTag v-if="task.claimState && task.claimState !== task.status" group="claim" :state="task.claimState" />
                </p>
                <p v-if="task?.dueAt">{{ t('oa.dueAt') }} · {{ dateTime(task.dueAt) }}</p>
                <p v-if="task?.timeoutAt" class="late">{{ t('oa.timeoutAt') }} · {{ dateTime(task.timeoutAt) }}</p>
              </template>
            </ApprovalFields>
          </el-form>
        </section>
        <ApprovalProgress :detail="live || detail" :monitor="context==='monitor'"
          @draft="(dirty,busy)=>{commentDirty=dirty; commenting=busy}" />
      </div>
      <p v-if="commentOpen" role="status" class="muted">{{ t('oa.commentPending') }}</p>
    </template>
    <template #footer>
      <div class="request-actions">
        <el-button :icon="Close" :disabled="pending" @click="close">{{ t('common.close') }}</el-button>
        <el-button v-if="monitor && row?.definitionId" :icon="List" @click="deliveries=true">{{ t('oa.deliveries') }}</el-button>
        <el-button v-if="monitor && (row?.status==='RUNNING' || row?.status==='RETURNED')" type="danger" plain
          :icon="Warning" :disabled="stale || commentOpen" @click="intervening=true">{{ t('oa.intervention') }}</el-button>
        <el-button v-if="detail?.canPrint && context!=='monitor' && session.allowed('oa.instance.print')" :icon="Printer"
          :disabled="pending" @click="printing=true">{{ t('oa.print') }}</el-button>
        <el-button v-if="unread" type="primary" :icon="DocumentChecked" :loading="pending" @click="read">{{ t('oa.markRead') }}</el-button>
        <el-button v-if="canRestart" type="primary" :disabled="commentOpen" :icon="RefreshRight" @click="emit('again',detail!)">{{ t('oa.again') }}</el-button>
        <el-button v-for="op in primary" :key="op" :disabled="pending || stale || commentOpen"
          :type="['approve','resubmit','remind','claim'].includes(op) ? 'primary' : ['reject','withdraw'].includes(op) ? 'danger' : undefined"
          :plain="op==='reject' || op==='withdraw'" @click="choose(op)">
          <template #icon><OfflineIcon :name="icons[op]" /></template>{{ t('oa.'+op) }}
        </el-button>
        <el-dropdown v-if="extra.length" trigger="click" placement="top" :disabled="pending || stale || commentOpen"
          @command="choose">
          <el-button :icon="MoreFilled" :disabled="pending || stale || commentOpen">{{ t('table.more') }}</el-button>
          <template #dropdown>
            <el-dropdown-menu>
              <el-dropdown-item v-for="op in extra" :key="op" :command="op">
                <span class="extra-action"><el-icon><OfflineIcon :name="icons[op]" /></el-icon>{{ t('oa.'+op) }}</span>
              </el-dropdown-item>
            </el-dropdown-menu>
          </template>
        </el-dropdown>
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
  gap:6px var(--gap);
  padding:var(--panel-inset);
  margin-bottom:var(--gap);
  border:1px solid var(--hair);
  border-radius:12px;
  background:linear-gradient(110deg,color-mix(in srgb,var(--el-color-primary) 5%,var(--panel)),var(--sub) 75%);
  overflow-wrap:anywhere;
}
.doc-title, .doc-meta, .doc-meta span, .sheet-head { display:flex; align-items:center; gap:8px; min-width:0; flex-wrap:wrap }
.doc-title h2 { font-size:18px; font-weight:650; margin:0; line-height:1.45; color:var(--ink) }
.doc-title .oa-state { border-radius:999px; padding-inline:10px }
.doc-meta { gap:6px 14px; color:var(--muted); font-size:13px; line-height:1.5 }
.doc-meta span { gap:4px; flex-wrap:nowrap }
.doc-meta code {
  font:12px/1.5 ui-monospace,Consolas,monospace;
  padding:1px 6px;
  background:var(--panel);
  border:1px solid var(--border);
  border-radius:5px;
}
.doc-meta time { font-variant-numeric:tabular-nums }
.initiator .el-avatar { color:var(--accent); background:var(--el-color-primary-light-8); font-size:12px }
.doc-hero .el-button { grid-column:2; grid-row:1/3; margin:0 }
.request-grid { display:grid; grid-template-columns:minmax(0,1.25fr) minmax(0,.85fr); gap:var(--gap); align-items:start }
.form-area { min-width:0; border:1px solid var(--border); border-radius:10px; overflow:clip; overflow-wrap:anywhere }
.sheet-head { background:var(--sub); min-height:44px; padding:8px 14px; color:var(--quiet); font-size:12px; border-bottom:1px solid var(--border) }
.sheet-head h3 { display:flex; gap:8px; align-items:center; color:var(--ink); font-size:15px; margin:0 }
.sheet-head h3::before { content:""; width:3px; height:15px; border-radius:2px; background:var(--el-color-primary) }
.sheet-head .el-tag { margin-inline-start:auto }
.form-area :deep(p) { margin:0; padding:10px 14px; line-height:1.5 }
.late { color:var(--el-color-danger) }
.request-actions { display:flex; align-items:center; flex-wrap:wrap; justify-content:flex-end; gap:6px; min-width:0; width:100% }
.request-actions .el-button { margin:0; max-width:100%; height:auto; min-height:var(--el-component-size); white-space:normal; line-height:1.3 }
.extra-action { display:inline-flex; align-items:center; gap:4px }
@media(max-width:860px) {
  .doc-hero { padding:12px; gap:8px }
  .doc-hero .el-button { grid-row:1; align-self:start }
  .doc-title h2 { font-size:16px; text-wrap:balance }
  .doc-meta { grid-column:1/-1; gap:6px 10px; font-size:12px }
  .request-grid { grid-template-columns:minmax(0,1fr) }
  .request-actions { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)) }
  .request-actions > :last-child:nth-child(odd) { grid-column:1/-1 }
  .request-actions .el-button { padding:6px; min-height:36px; width:100%; overflow-wrap:anywhere }
}
</style>
