import type {DatasetOption, ReportAggregate, ReportField, ReportQuery, ReportLimits} from '../../types/v1.generated'
import { t } from '../localization/messages'

export const sources = ['org_staff_summary','organization','notices','files']
export function planOf(json?:string): ReportQuery | undefined {
  try {
    const plan = JSON.parse(json ?? '{}')
    if (!plan || typeof plan !== 'object' || Array.isArray(plan)) return
    for (const key of ['columns','metrics','dimensions','groupBy']) {
      if (plan[key] != null && (!Array.isArray(plan[key]) || plan[key].some((k:unknown)=>typeof k!=='string'))) return
    }
    if (plan.aggregates != null && (!Array.isArray(plan.aggregates) || plan.aggregates.some((a:ReportAggregate)=>
      !a || typeof a.function !== 'string' || [a.field,a.alias].some(k=>k!=null && typeof k!=='string')))) return
    if (plan.filters != null && (typeof plan.filters !== 'object' || Array.isArray(plan.filters))) return
    if (plan.sort != null && (typeof plan.sort.key!=='string' || typeof plan.sort.direction!=='string')) return
    return plan
  } catch { return }
}
export function label(key:string,fields?:ReportField[]|null) {
  const backend = fields?.find(f=>f.key===key)?.label
  if (backend && backend!==key) return backend
  if (key==='count' || key==='sourceCount') return t('wave.'+key)
  return t('insights.'+key,{},key)
}
export function keys(dataset?:DatasetOption) {
  return dataset?.fields?.flatMap(f=>f.key ? [f.key] : []) ?? []
}
export function aggregateKey(a:ReportAggregate) {
  const fn = a.function?.toLowerCase()
  if (!fn || (fn!=='count' && !a.field)) return ''
  return a.alias ?? (fn==='count'?'count':fn+'_'+a.field)
}
export function output(plan:ReportQuery,dataset:DatasetOption) {
  const groups = plan.groupBy ?? plan.dimensions ?? []
  const measures = [...(plan.metrics ?? []),...(plan.aggregates ?? []).map(aggregateKey).filter(Boolean)]
  if (!groups.length && !measures.length) return keys(dataset)
  return [...groups,...(measures.length ? measures : ['count'])]
}
export function validPlan(plan:ReportQuery,dataset:DatasetOption,limits?:ReportLimits) {
  const groups = plan.groupBy ?? plan.dimensions ?? []
  const available = keys(dataset)
  const result = output(plan,dataset)
  const columns = plan.columns ?? result
  return (limits?.maxDimensions == null || groups.length<=limits.maxDimensions)
    && groups.every(k=>available.includes(k))
    && (plan.metrics ?? []).every(k=>dataset.metrics?.includes(k))
    && (plan.aggregates ?? []).every(a=>{
      const fn = a.function?.toLowerCase()
      const key = aggregateKey(a)
      return /^[A-Za-z][A-Za-z0-9_]{0,63}$/.test(key) && (!available.includes(key) || a.field===key)
        && (fn==='count' ? (!a.field || a.field==='*' || available.includes(a.field))
          : ['sum','avg','min','max'].includes(fn ?? '') && dataset.fields?.some(f=>f.numeric && f.key===a.field))
    })
    && result.length<=64 && new Set(result).size===result.length
    && columns.length>0 && columns.every(k=>result.includes(k))
    && new Set(columns.map(k=>k.toLowerCase())).size===columns.length
    && (!plan.sort || (!!plan.sort.key && result.includes(plan.sort.key) && ['ASC','DESC'].includes(plan.sort.direction?.toUpperCase() ?? '')))
}
// Retain explicit empty strings to override the saved definition at query time.
export function filterValues(plan?:ReportQuery) {
  return Object.fromEntries(Object.entries(plan?.filters ?? {}).map(([k,v])=>[k,String(v ?? '')]))
}
export function criteria(values:Record<string,string>) {
  return Object.fromEntries(Object.entries(values).map(([k,v])=>[k,v.trim()]))
}
