import { shallowRef } from 'vue'
import { request } from '../../utils/apiClient'
import { browserLocale } from './locale'
import { localeState, t } from './messages'
import type { ActiveLanguage, LanguageBundle, PreferredLanguage } from '../../types/v1.generated'

export type Language = Pick<ActiveLanguage,'publishedVersion'|'isDefault'> & { [K in 'code' | 'name' | 'direction']-?: NonNullable<ActiveLanguage[K]> }
const builtInLanguages: Language[] = [
  { code: 'zh-CN', name: t('space.chinese'), direction: 'LTR' },
  { code: 'en-US', name: 'English', direction: 'LTR' },
]
export const activeLanguages = shallowRef(builtInLanguages)

export function applyLanguage(code: unknown) {
  const language = activeLanguages.value.find(item => item.code === code)
  if (!language) return
  localeState.code = language.code
  localeState.direction = language.direction === 'RTL' ? 'rtl' : 'ltr'
  localeState.texts = {}
  document.documentElement.lang = language.code
  document.documentElement.dir = localeState.direction
  try { localStorage.setItem('luxiu:locale', language.code) } catch { /* memory only */ }
}

let revision = 0
export function invalidateLanguages() {
  ++revision
  activeLanguages.value = builtInLanguages
}

function query(tenantId?: string, tenantCode?: string) {
  return { host:location.hostname, ...(tenantCode ? {tenantCode} : {tenantId:tenantId || undefined}) }
}
export function fetchActiveLanguages(tenantId?: string, tenantCode?: string, signal?: AbortSignal) {
  return request<Language[]>('/languages/active', { signal, query:query(tenantId,tenantCode) })
}

export async function refreshLanguageOptions(signal?: AbortSignal, tenantId?: string, tenantCode?: string) {
  const token = ++revision
  const rows = await fetchActiveLanguages(tenantId,tenantCode,signal)
  if (signal?.aborted || token !== revision || !Array.isArray(rows) || !rows.length) return
  activeLanguages.value = rows
  return rows
}

export async function selectLanguage(code: unknown, tenantId?: string, signal?: AbortSignal, tenantCode?: string) {
  const row = activeLanguages.value.find(item => item.code === code)
  if (!row) return
  const token = ++revision
  applyLanguage(row.code)
  if (!row.publishedVersion) return
  try {
    const bundle = await request<LanguageBundle>('/languages/' + encodeURIComponent(row.code) + '/bundle', {
      signal, query:query(tenantId,tenantCode),
    })
    if (!signal?.aborted && token === revision && bundle?.code === code && bundle.texts) localeState.texts = bundle.texts
  } catch { /* 已有本地词库，资源服务不可用不阻断登录。 */ }
}

export async function loadLanguages(signal?: AbortSignal, tenantId?: string, personal = false, tenantCode?: string) {
  const pending = refreshLanguageOptions(signal, tenantId, tenantCode)
  const token = revision
  const [rows, preference] = await Promise.all([pending, personal
    ? request<PreferredLanguage>('/account/language', { signal }).catch(() => null) : null])
  if (token !== revision || signal?.aborted || !rows) return
  const selected = rows.find(item => item.code === preference?.code) ?? rows.find(item => item.code === browserLocale())
    ?? rows.find(item => item.isDefault) ?? rows[0]
  await selectLanguage(selected.code, tenantId, signal, tenantCode)
}
