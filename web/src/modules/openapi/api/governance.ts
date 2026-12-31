import type { AppInput, OpenEndpoint, OpenGrant, EndpointPolicy } from '../../../types/v1.generated'
import { request } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'

export const apps = '/open-api/apps'
export type Endpoint = OpenEndpoint & { code:string }
function endpointLabel(item: Endpoint) {
  if (item.code === 'orgs.read') return { ...item, description: t('openapi.organizations') }
  if (item.code === 'users.read') return { ...item, description: t('openapi.accounts') }
  return item
}
export function endpointsFor(items:OpenEndpoint[], platform:boolean, allRealms = false) {
  return items.filter((item):item is Endpoint => !!item.code &&
    (item.realm === (platform ? 'SYSTEM' : 'TENANT') || (platform && allRealms && item.realm === 'TENANT'))).map(endpointLabel)
}
export async function directory(platform:boolean, allRealms = false) {
  const rows = await request<OpenEndpoint[]>('/open-api/endpoints', platform ? {query:{allRealms:true}} : {})
  return endpointsFor(rows,platform,allRealms)
}
export function policyLabel(policy?:EndpointPolicy) {
  if (!policy) return t('wave.unknownPolicy')
  if (!policy.enabled) return t('openapi.disabled')
  return t(policy.maintenance ? 'wave.maintenance' : 'openapi.enabled')
}
export function targetField(item:Endpoint): 'tenantIds' | 'orgIds' | undefined {
  if (item.realm === 'TENANT' && item.supportsDepartments) return 'orgIds'
  if (item.realm === 'SYSTEM' && item.supportsTenants) return 'tenantIds'
}
export function grantError(input:Pick<AppInput,'allowedScopes'|'grants'>, options:Endpoint[]) {
  const allowed = new Map(options.map(item => [item.code,item]))
  if (input.allowedScopes?.some(code => !allowed.has(code))) return t('wave.badScopes')
  for (const grant of input.grants || []) {
    if (!grant.code || !input.allowedScopes?.includes(grant.code)) return t('wave.badScopes')
    const field = targetField(allowed.get(grant.code)!)
    if (!field || (field === 'tenantIds' ? grant.orgIds : grant.tenantIds)) return t('wave.badScopes')
    const ids = grant[field]
    if (!ids?.length || ids.length > 500 || ids.some(id => !/^[1-9]\d{0,18}$/.test(id) || BigInt(id) > 9223372036854775807n)) {
      return t('wave.badTargets')
    }
  }
  return ''
}
export function widensScope(previous:OpenGrant[], input:Pick<AppInput,'allowedScopes'|'grants'>) {
  return previous.some(old => old.code && input.allowedScopes?.includes(old.code) &&
    !input.grants?.some(current => current.code === old.code))
}
export function utc(value:Date | string | undefined | null) {
  return value instanceof Date ? value.toISOString() : value || null
}
