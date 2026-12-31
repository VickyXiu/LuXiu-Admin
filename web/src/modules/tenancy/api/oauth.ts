import type { AuthorizationLink, ProviderChoice } from '../../../types/v1.generated'
import { request } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'

const key = 'luxiu.oauth'
export function oauthChoices(rows:ProviderChoice[] = []) {
  return rows.filter(row=>['WECOM','DINGTALK','FEISHU','OIDC'].includes(row.providerType ?? ''))
}
export async function authorize(providerId:string, tenantCode:string | undefined, bind:boolean, signal?:AbortSignal) {
  const result = await request<AuthorizationLink>('/auth/oauth/'+providerId+'/authorize',{
    method:'POST',body:{tenantCode,bind},anonymous:!bind,signal,
  })
  if (signal?.aborted) return
  if (!result.state || !result.authorizeUrl || !/^https:\/\//i.test(result.authorizeUrl)) throw new Error(t('authx.invalid'))
  sessionStorage.setItem(key,JSON.stringify({providerId,bind,state:result.state}))
  window.location.assign(result.authorizeUrl)
}

export function consume(state:unknown) {
  const value = sessionStorage.getItem(key)
  sessionStorage.removeItem(key)
  if (!value || typeof state!=='string' || !state) return
  try {
    const data = JSON.parse(value)
    if (data?.state===state && typeof data.bind==='boolean' && /^[1-9]\d*$/.test(data.providerId)) {
      return {providerId:String(data.providerId),bind:data.bind as boolean,state}
    }
  } catch { return }
}
