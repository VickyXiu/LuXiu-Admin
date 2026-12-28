import type {
  OaActionInput, OaApproveInput, OaAssignInput, OaCcInput, OaInstanceDetail, OaRejectInput, OaRemoveSignInput, OaReturnInput, OaTask,
} from '../../types/v1.generated'
import { validId, validIds, type Values } from './formModel'

export type Action = 'approve' | 'reject' | 'return' | 'transfer' | 'delegate' | 'add-before' | 'add-after' | 'remove-sign' | 'cc' | 'claim' | 'unclaim'
export type Operation = Action | 'withdraw' | 'remind' | 'resubmit'
export interface ActionChoice {
  comment?: string
  targetUserId?: string
  targetNodeKey?: string
  targetTaskId?: string
  recipientIds?: string[]
  attachmentIds?: string[]
  signatureFileId?: string
}
type Allowed = (code: string) => boolean
export type Context = 'mine' | 'task' | 'cc' | 'monitor'
export interface Reference { context: Context; id: string }

export const instanceStates = ['RUNNING','RETURNED','APPROVED','REJECTED','WITHDRAWN','TERMINATED'] as const
export const acceptsEvidence = (op:Operation) => op === 'approve' || op === 'reject' || op === 'return'
export function signTargets(task: OaTask, detail: OaInstanceDetail) {
  return (detail.tasks ?? []).filter(other => other.batchId === task.batchId && other.id !== task.id &&
    (other.status === 'PENDING' || other.status === 'WAITING') && other.kind !== 'DELEGATE' &&
    (!other.parentTaskId || other.parentTaskId === task.id) && (other.kind !== 'APPROVAL' || task.status === 'PENDING'))
}
export function assignmentExclusions(task: OaTask, detail: OaInstanceDetail) {
  return (detail.tasks ?? []).filter(other => other.batchId === task.batchId &&
    other.status !== 'REMOVED' && other.status !== 'CANCELLED')
    .flatMap(other => [other.assigneeId, other.originalUserId]).filter(validId)
}
export function taskActions(task: OaTask, detail: OaInstanceDetail, uid: string | undefined, allowed: Allowed): Action[] {
  const actions: Action[] = []
  if (!uid || task.assigneeId !== uid || detail.instance?.status !== 'RUNNING' || !task.id || task.version == null) return actions
  const policy = detail.actionPolicy
  if (policy?.nodeKey && policy.nodeKey !== task.nodeKey || task.claimState === 'RESERVED') return actions
  const permits = (action:Action) => !policy?.allowedActions || policy.allowedActions.includes(action.toUpperCase().replaceAll('-','_'))
  const active = task.status === 'PENDING'
  const canClaim = active && allowed('oa.task.approve') &&
    !detail.tasks?.some(other => other.parentTaskId === task.id && other.status !== 'REMOVED')
  if (task.claimState === 'OPEN') return canClaim && permits('claim') ? ['claim'] : []
  if (active && allowed('oa.task.approve')) {
    actions.push('approve','reject')
    if (task.kind !== 'DELEGATE') actions.push('return')
  }
  if (active && allowed('oa.task.transfer')) actions.push('transfer')
  if (task.kind === 'APPROVAL') {
    if (active && allowed('oa.task.delegate')) actions.push('delegate')
    if (allowed('oa.task.sign')) {
      if (active) actions.push('add-before','add-after')
      if ((active || task.status === 'BLOCKED' || task.status === 'AFTER') && signTargets(task, detail).length) actions.push('remove-sign')
    }
  }
  if (active && allowed('oa.task.cc')) actions.push('cc')
  if (task.claimState === 'CLAIMED' && canClaim) actions.push('unclaim')
  return actions.filter(permits)
}

export function ownActions(detail: OaInstanceDetail, uid: string | undefined, allowed: Allowed) {
  const row = detail.instance
  const actions: Operation[] = []
  if (!uid || row?.initiatorId !== uid || row.version == null) return actions
  if (row.status === 'RETURNED' && allowed('oa.start')) actions.push('resubmit')
  if (row.status === 'RUNNING' && allowed('oa.instance.remind')) actions.push('remind')
  if ((row.status === 'RETURNED' || row.status === 'RUNNING') && allowed('oa.instance.withdraw')) actions.push('withdraw')
  return actions
}

// 始终以任务版本办理，申请版本只用于发起人的操作。不同命令不共享业务字段。
export function actionRequest(action: Action, task: OaTask, choice: ActionChoice, data: Values) {
  if (!validId(task.id) || task.version == null) return
  const path = '/oa/tasks/' + task.id + '/' + action
  const base = { version:task.version, comment:choice.comment?.trim() || null } satisfies OaActionInput
  const { attachmentIds, signatureFileId } = choice
  if (acceptsEvidence(action) && (attachmentIds?.length && (attachmentIds.length > 20 || !validIds(attachmentIds)) ||
      signatureFileId != null && !validId(signatureFileId))) return
  const decision = { ...base, ...(attachmentIds?.length ? { attachmentIds } : {}),
    ...(signatureFileId ? { signatureFileId } : {}) } satisfies OaRejectInput
  switch (action) {
    case 'claim': case 'unclaim': return { path, body:base }
    case 'approve': return { path, body: { ...decision, data } satisfies OaApproveInput }
    case 'reject': return { path, body: decision }
    case 'return': return choice.targetNodeKey ? { path, body: { ...decision, targetNodeKey:choice.targetNodeKey } satisfies OaReturnInput } : undefined
    case 'cc': return validIds(choice.recipientIds) ? { path, body: { ...base, recipientIds:choice.recipientIds! } satisfies OaCcInput } : undefined
    case 'remove-sign': return validId(choice.targetTaskId) ? { path, body: { ...base, targetTaskId:choice.targetTaskId } satisfies OaRemoveSignInput } : undefined
    default: return validId(choice.targetUserId) ? { path, body: { ...base, targetUserId:choice.targetUserId } satisfies OaAssignInput } : undefined
  }
}
