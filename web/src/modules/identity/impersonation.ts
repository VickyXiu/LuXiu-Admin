import type { BusinessOperations as Api } from '../../types/businessApi.generated'
import { request } from '../../utils/apiClient'

export type Impersonation = Api['startImpersonation']['response']

export function startImpersonation(tenantId: Api['startImpersonation']['path']['tenantId']) {
  return request<Impersonation>('/tenants/' + encodeURIComponent(tenantId) + '/impersonate', { method: 'POST' })
}

export function exitImpersonation() {
  return request<Api['exitImpersonation']['response']>('/auth/exit-impersonation', { method: 'POST' })
}

// Personal destinations don't require a permission code and must also be excluded from the static fallback.
export function personalPath(path: string) {
  return /^\/t\/(account|messages|inbox)(?:[/?#]|$)/i.test(path)
}
