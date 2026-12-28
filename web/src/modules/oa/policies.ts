import type { OaNodeInput, OaWebhookInfo, OaWebhookInput } from '../../types/v1.generated'
import type { BuilderField } from '../devtools/formSchema'
import { validId } from './formModel'

export const bindingModes = ['FORM_SCHEMA','CUSTOM_ROUTE'] as const
export const selfPolicies = ['AUTO_APPROVE','MANAGER'] as const
export const resubmitModes = ['RESTART','DIRECT_BACK'] as const
export const slaActions = ['REMIND','ESCALATE','AUTO_APPROVE','AUTO_REJECT'] as const
export const stepActions = ['APPROVE','REJECT','RETURN','TRANSFER','DELEGATE','ADD_BEFORE','ADD_AFTER','REMOVE_SIGN','CC'] as const
export const poolActions = ['CLAIM','UNCLAIM'] as const
export const hookEvents = ['START','ARRIVE','APPROVE','REJECT','RETURN','WITHDRAW','TIMEOUT','APPROVED','REJECTED','TERMINATED'] as const
export const operationKey = (code:string) => 'oa.' + code.toLowerCase().replaceAll('_','-')
export const userSource = (field:BuilderField) => ['user','integer','select'].includes(field.kind)
export const validBusinessKey = (key:string) => /^[a-zA-Z0-9_-][a-zA-Z0-9_.-]{0,127}$/.test(key)
export const validRoute = (path:string) => path.length <= 256 &&
  /^\/(?:[A-Za-z0-9_-]+\/)*(?:[A-Za-z0-9_-]+|\{businessKey\})(?:\/\{businessKey\}|\?[A-Za-z][A-Za-z0-9_]*=\{businessKey\})?$/.test(path) &&
  path.indexOf('{businessKey}') === path.lastIndexOf('{businessKey}')

export function policyError(step:OaNodeInput, fields:BuilderField[]) {
  const { selfPolicy, skipRepeated, resubmitMode, candidatePool, allowedActions, signatureRequired, sla } = step
  if (step.type !== 'APPROVAL') {
    return [selfPolicy,skipRepeated,resubmitMode,candidatePool,allowedActions,signatureRequired,sla].some(v=>v!=null)
      ? 'error.OA_FLOW_INVALID' : undefined
  }
  if (selfPolicy != null && !selfPolicies.some(v=>v===selfPolicy) ||
      resubmitMode != null && !resubmitModes.some(v=>v===resubmitMode) ||
      candidatePool && step.mode !== 'OR') return 'error.OA_FLOW_INVALID'
  if (allowedActions) {
    const enabled = new Set(allowedActions)
    const available = new Set<string>(candidatePool ? [...stepActions,...poolActions] : stepActions)
    if (enabled.size !== allowedActions.length || allowedActions.some(key=>!available.has(key)) ||
        !(enabled.has('APPROVE') || enabled.has('REJECT')) || candidatePool && !enabled.has('CLAIM')) return 'oa.actionHint'
  }
  const manual = signatureRequired || fields.some(f=>f.required && step.fieldPermissions?.[f.key] === 'EDIT')
  if (manual && (selfPolicy === 'AUTO_APPROVE' || skipRepeated || step.emptyPolicy === 'AUTO_PASS')) return 'oa.manualHint'
  if (!sla) return
  const { hours, action, escalateTo, targetUserId } = sla
  if (!(hours > 0 && hours <= 87600 && Number(hours.toFixed(3)) === hours) || !slaActions.some(a=>a===action) ||
    (action === 'ESCALATE' ? !(escalateTo === 'MANAGER' && targetUserId == null || escalateTo === 'USER' && validId(targetUserId)) :
      escalateTo != null || targetUserId != null) ||
    (action === 'AUTO_APPROVE' && manual || action === 'AUTO_REJECT' && signatureRequired)) return 'error.OA_SLA_INVALID'
}

// undefined 保留既有密钥与订阅，null 明确移除。已保存的密钥永远不复制到前端草稿。
export type HookDraft = OaWebhookInput | null | undefined
export function validHook(value:HookDraft, saved?:OaWebhookInfo) {
  if (!value) return true
  const {url,secret,events} = value
  let target:URL
  try { target = new URL(url) } catch { return false }
  if (target.protocol !== 'https:' || target.username || target.password || /[?#\s]/.test(url) ||
    !events.length || new Set(events).size!==events.length || !events.every(e=>hookEvents.some(v=>v===e))) return false
  return secret ? secret.length>=16 && secret.length<=256 && !/[\u0000-\u001f\u007f-\u009f]/.test(secret) :
    saved?.hasSecret===true && url===saved.url
}
