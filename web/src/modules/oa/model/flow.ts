import type { OaNodeInput, OaCondition, OaBranch } from '../../../types/v1.generated'
import type { BuilderField } from '../../devtools/model/formSchema'
import type { DictOption } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { validId, validIds } from './formModel'
import { policyError, userSource } from './policies'

export type Step = OaNodeInput
export type Dictionaries = Record<string, DictOption[]>
export type Location = { step: Step; siblings: Step[]; index:number; parent?: Step; lane?: OaBranch; depth:number }
export type FlowError = { key:string; message:string; lane?:number }
export const insertTypes = ['APPROVAL','CC','CONDITION','PARALLEL','INCLUSIVE','SUB_PROCESS'] as const
const modes = ['OR','AND','RATIO','SEQ'] as const
const policies = ['MANAGER','ADMIN','AUTO_PASS'] as const
const accessTypes = ['EDIT','READONLY','HIDDEN'] as const
export const supportsOperator = (source:string, operator:string) => operator === 'EQ' || operator === 'NE' ||
  (source === 'FIELD' && ['GT','GE','LT','LE'].includes(operator))
export const isGateway = (step:Step) => ['CONDITION','INCLUSIVE','PARALLEL'].includes(step.type)
export const usesFields = (step:Step) => ['START','APPROVAL','CC'].includes(step.type)
export const validCode = (value:string) => /^[a-zA-Z0-9][a-zA-Z0-9_.-]*$/.test(value)
export const canEdit = (step:Step,field:BuilderField) => step.type !== 'CC' && !field.disabled
export function* walk(siblings: Step[], depth=0, parent?:Step, lane?:OaBranch):Generator<Location> {
  for (const [index,step] of siblings.entries()) {
    yield {step,siblings,index,parent,lane,depth}
    for (const branch of step.branches ?? []) yield* walk(branch.nodes, depth+1, step, branch)
  }
}
export function findStep(tree:Step[], key:string) {
  for (const location of walk(tree)) if (location.step.key === key) return location
}

export function makeNode(type:typeof insertTypes[number], tree:Step[]):Step {
  const keys = new Set(Array.from(walk(tree), ({step}) => step.key.toLowerCase()))
  let n=1
  while (keys.has('node'+n)) n++
  const step:Step = { key:'node'+n, name:'', type }
  if (usesFields(step)) step.fieldPermissions = {}
  if (isGateway(step)) step.branches = [{nodes:[]},{nodes:[]}]
  if (type === 'SUB_PROCESS') step.subProcess = {definitionId:'',mode:''}
  return step
}

export function skeleton():Step[] {
  return [
    { key:'start', type:'START', name:t('oa.node.START'), fieldPermissions:{} },
    { key:'end', type:'END', name:t('oa.node.END') },
  ]
}

export function dictionaryField(field:BuilderField) {
  return field.kind === 'select' && field.options?.some(option => !option.disabled)
}

export function conditionOptions(rule:OaCondition, fields:BuilderField[], dicts:Dictionaries) {
  const options = fields.find(field => field.kind === 'select' && field.key === rule.field)?.options ?? []
  const code = rule.dictCode
  if (!code || !Object.hasOwn(dicts,code)) return []
  const enabled = new Set(options.filter(option => !option.disabled).map(option => String(option.value)))
  return dicts[code].filter(entry => Number(entry.status) !== 2 && enabled.has(String(entry.value)))
}

export function validateRule(rule:OaCondition, fields:BuilderField[], dicts:Dictionaries) {
  if (!supportsOperator(rule.source,rule.operator) || !rule.value?.trim() || rule.value.length > 256) return false
  switch (rule.source) {
    case 'FIELD': return !rule.dictCode && fields.some(field => field.key === rule.field && field.kind === 'integer') &&
      /^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/.test(rule.value)
    case 'DICT': return conditionOptions(rule,fields,dicts).some(item => String(item.value) === rule.value)
    case 'ORG': case 'POSITION': return !rule.field && !rule.dictCode && validId(rule.value)
    default: return false
  }
}
const integer = (value:number|null|undefined,min:number,max:number) =>
  value != null && Number.isInteger(value) && value >= min && value <= max

function validSelector(step: Step, fields:BuilderField[]) {
  const rule = step.selector
  if (!rule || !policies.some(p=>p===step.emptyPolicy)) return false
  if (rule.untilRoleId != null || rule.untilPositionId != null) {
    return rule.type==='MANAGER_CHAIN' && rule.field==null && rule.levels==null && !rule.ids?.length &&
      (rule.untilRoleId==null ? validId(rule.untilPositionId) : rule.untilPositionId==null && validId(rule.untilRoleId))
  }
  if (rule.type==='FORM_USER') return !rule.ids?.length && rule.levels==null &&
    fields.some(field=>field.key===rule.field && userSource(field))
  if (rule.field != null) return false
  if (['MANAGER','MANAGER_CHAIN'].includes(rule.type)) return integer(rule.levels,1,20) && !rule.ids?.length
  if (rule.levels != null) return false
  if (['ORG_LEADER','SELF_SELECT'].includes(rule.type)) return !rule.ids?.length
  return ['USER','ROLE','POSITION'].includes(rule.type) && validIds(rule.ids)
}

export function isFallback(step:Step, branch:OaBranch) {
  return (step.type==='CONDITION' || step.type==='INCLUSIVE') && branch.priority != null && !!step.branches?.every(other=>
    other === branch || other.priority != null && other.priority < branch.priority!)
}
function branchProblem(step:Step, fields:BuilderField[], dicts:Dictionaries): FlowError | undefined {
  const lanes = step.branches ?? []
  const problem = (lane?:number, message='error.OA_CONDITION_INVALID') => ({
    key:step.key, lane,
    message:[step.name, lane == null ? '' : t('oa.lane',{n:lane+1}), t(message)].filter(Boolean).join(' · '),
  })
  if (lanes.length < 2 || lanes.length > 20) return problem()
  if (!fields.some(dictionaryField)) {
    const missing = lanes.findIndex(lane => lane.conditions?.some(rule => rule.source === 'DICT'))
    if (missing >= 0) return problem(missing,'oa.noDictionaryField')
  }
  const priorities = new Set<number>()
  for (const [index,lane] of lanes.entries()) {
    if (!lane.nodes.length) return problem(index,'oa.noBranch')
    const conditions = lane.conditions ?? []
    if (step.type === 'PARALLEL') {
      if (lane.priority != null || conditions.length) return problem(index)
      continue
    }
    if (!integer(lane.priority,0,2147483647) || priorities.has(lane.priority!)) return problem(index)
    priorities.add(lane.priority!)
    if (isFallback(step,lane) ? conditions.length > 0 :
        !conditions.length || conditions.length > 20 || !conditions.every(rule => validateRule(rule,fields,dicts))) {
      return problem(index)
    }
  }
}

// 草稿可分次编排。检查与发布均以现有表单结构校验，不推测字段授权或选人配置。
export function readableFields(tree:Step[], fields:BuilderField[]) {
  const nodes = Array.from(walk(tree), item=>item.step).filter(usesFields)
  return fields.filter(field=>nodes.every(node=>['EDIT','READONLY'].includes(node.fieldPermissions?.[field.key] ?? '')))
}

export function flowProblem(tree:Step[], fields:BuilderField[], dicts:Dictionaries={}, definitionId?:string):FlowError|undefined {
  const problem = (step?:Step, message='error.OA_FLOW_INVALID') => ({key:step?.key ?? '',message:t(message)})
  if (tree[0]?.type!=='START' || tree.at(-1)?.type!=='END') return problem(tree[0])
  const keys = new Set<string>()
  let hasApproval = false
  for (const {step,depth,index} of walk(tree)) {
    const key = step.key.toLowerCase()
    if (!validCode(step.key) || keys.has(key) || keys.size >= 150 || depth > 6 ||
        !['START','END',...insertTypes].includes(step.type) || !step.name.trim() || step.name.length > 100 ||
        step.type==='START' && (depth !== 0 || index !== 0) || step.type==='END' && (depth!==0 || index!==tree.length-1)) return problem(step)
    keys.add(key)
    if (step.type==='APPROVAL' || step.type==='CC') {
      if (!validSelector(step,fields)) return problem(step,'error.OA_ASSIGNEE_INVALID')
    } else if (step.selector || step.emptyPolicy) return problem(step)
    if (step.type==='APPROVAL') {
      hasApproval = true
      if (!modes.some(mode=>mode===step.mode) || (step.mode==='RATIO' ? !integer(step.ratio,1,100) : step.ratio != null)) return problem(step)
    } else if (step.mode || step.ratio != null) return problem(step)
    const policy = policyError(step,fields)
    if (policy) return problem(step,policy)
    if (step.type === 'SUB_PROCESS') {
      const sub = step.subProcess
      hasApproval = true
      if (!sub || !validId(sub.definitionId) || sub.definitionId===definitionId || !['SYNC','ASYNC'].includes(sub.mode) ||
        Object.values(sub.fieldMap ?? {}).some(key=>!readableFields(tree,fields).some(field=>field.key===key))) {
        return problem(step,'error.OA_SUBPROCESS_INVALID')
      }
    } else if (step.subProcess) return problem(step)
    const map = step.fieldPermissions ?? {}
    if (usesFields(step)) {
      if (Object.keys(map).length !== fields.length || fields.some(field => !accessTypes.some(level=>level===map[field.key]) ||
          !canEdit(step,field) && map[field.key]==='EDIT')) return problem(step,'error.OA_FIELD_INVALID')
    } else if (Object.keys(map).length) return problem(step)
    if (isGateway(step)) {
      const issue = branchProblem(step,fields,dicts)
      if (issue) return issue
    } else if (step.branches?.length) return problem(step)
  }
  if (!hasApproval) return problem(tree[0],'oa.noApproval')
}
