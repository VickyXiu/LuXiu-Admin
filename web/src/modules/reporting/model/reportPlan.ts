import type {DatasetOption, ReportFilterOption, ReportAggregate, ReportField, ReportQuery, ReportLimits} from '../../../types/v1.generated'
import { isEnglish, localeState, t } from '../../configuration/composables/messageStore'

export function reportChoices(items?:ReportFilterOption[] | null) {
  return (items ?? []).flatMap(({value,label}) => value ? [{value, label:label?.trim() || '—'}] : [])
}
const queryKeys = new Set(['filters','page','pageSize','format','groupBy','columns','aggregates','sort','metrics'])
export function planOf(json?:string): ReportQuery | undefined {
  try {
    if (!json?.trim()) return
    const plan = JSON.parse(json)
    if (!plan || typeof plan !== 'object' || Array.isArray(plan)) return
    if (Object.keys(plan).some(key => !queryKeys.has(key))) return
    for (const key of ['columns','metrics','groupBy']) {
      if (plan[key] != null && (!Array.isArray(plan[key]) || plan[key].some((k:unknown)=>typeof k!=='string'))) return
    }
    if (plan.aggregates != null && (!Array.isArray(plan.aggregates) || plan.aggregates.some((a:ReportAggregate)=>
      !a || typeof a.function !== 'string' || [a.field,a.alias].some(k=>k!=null && typeof k!=='string')))) return
    if (plan.filters != null && (typeof plan.filters !== 'object' || Array.isArray(plan.filters))) return
    if (plan.sort != null && (typeof plan.sort.key!=='string' || typeof plan.sort.direction!=='string')) return
    return plan
  } catch { return }
}
export function readableKey(key?:string|null): key is string {
  return !!key && (key === 'orgId' || (key !== 'id' && !key.endsWith('Id')))
}

export function label(key:string,fields?:ReportField[]|null) {
  const backend = fields?.find(f=>f.key===key && f.label?.trim() && f.label.trim()!==key)?.label?.trim()
  if (key === 'orgId') return backend && !/ID$/i.test(backend) ? backend : t('common.organization')
  if (key === 'department' && (!backend || backend === t('common.organization') ||
      backend === fields?.find(field => field.key === 'orgId')?.label?.trim())) {
    const text = t('printing.text')
    return t('departments.name') + (isEnglish(localeState.code) ? ' (' + text.toLowerCase() + ')' : '（' + text + '）')
  }
  if (backend) return backend
  if (key==='count' || key==='sourceCount') return t('wave.'+key)
  return t('insights.'+key,{},'—')
}
export function keys(dataset?:DatasetOption) {
  return dataset?.fields?.flatMap(f=>readableKey(f.key) ? [f.key] : []) ?? []
}
export function aggregateKey(a:ReportAggregate) {
  const fn = a.function?.toLowerCase()
  if (!fn || (fn!=='count' && !a.field)) return ''
  return a.alias ?? (fn==='count'?'count':fn+'_'+a.field)
}
export function output(plan:ReportQuery,dataset:DatasetOption) {
  const groups = plan.groupBy ?? []
  const measures = [...(plan.metrics ?? []),...(plan.aggregates ?? []).map(aggregateKey).filter(Boolean)]
  if (!groups.length && !measures.length) return keys(dataset)
  return [...groups,...(measures.length ? measures : ['count'])]
}
function acceptsFilter(dataset:DatasetOption, key:string, value:unknown) {
  const filter = dataset.filters?.find(item => item.key === key)
  return readableKey(key) && !!filter && !!String(value ?? '').trim()
    && (filter.options == null || filter.options.some(option => option.value === String(value)))
}

// 只在编辑或切换数据集时取可用交集。查询时显式清空的条件仍须提交给服务端。
export function planForDataset(plan?:ReportQuery, dataset?:DatasetOption): ReportQuery | undefined {
  if (!plan || !dataset) return
  const available = keys(dataset)
  const groupBy = plan.groupBy?.filter(key => available.includes(key))
  const metrics = plan.metrics?.filter(key => dataset.metrics?.includes(key))
  const aggregates = plan.aggregates?.filter(item => item.function?.toLowerCase() === 'count'
    ? !item.field || item.field === '*' || available.includes(item.field)
    : dataset.fields?.some(field => field.numeric && readableKey(field.key) && field.key === item.field))
  const filters = Object.fromEntries(Object.entries(plan.filters ?? {})
    .filter(([key,value]) => acceptsFilter(dataset,key,value)))
  const next: ReportQuery = {}
  if (groupBy?.length) next.groupBy = groupBy
  if (metrics?.length) next.metrics = metrics
  if (aggregates?.length) next.aggregates = aggregates
  if (Object.keys(filters).length) next.filters = filters
  const names = output(next,dataset)
  const columns = plan.columns?.filter(key => names.includes(key))
  if (columns?.length) next.columns = columns
  if (plan.sort?.key && names.includes(plan.sort.key)) next.sort = plan.sort
  return Object.keys(next).length ? next : undefined
}

export function validPlan(plan:ReportQuery,dataset:DatasetOption,limits?:ReportLimits) {
  const groups = plan.groupBy ?? []
  const available = keys(dataset)
  const result = output(plan,dataset)
  const columns = plan.columns ?? result
  return !!(groups.length || plan.columns?.length || plan.metrics?.length || plan.aggregates?.length || plan.sort || Object.keys(plan.filters ?? {}).length)
    && Object.entries(plan.filters ?? {}).every(([key,value]) => acceptsFilter(dataset,key,value))
    && (limits?.maxDimensions == null || groups.length<=limits.maxDimensions)
    && groups.every(k=>available.includes(k))
    && (plan.metrics ?? []).every(k=>dataset.metrics?.includes(k))
    && (plan.aggregates ?? []).every(a=>{
      const fn = a.function?.toLowerCase()
      const key = aggregateKey(a)
      return readableKey(key) && /^[A-Za-z][A-Za-z0-9_]{0,63}$/.test(key) && (!available.includes(key) || a.field===key)
        && (fn==='count' ? (!a.field || a.field==='*' || available.includes(a.field))
          : ['sum','avg','min','max'].includes(fn ?? '') && dataset.fields?.some(f=>f.numeric && readableKey(f.key) && f.key===a.field))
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
