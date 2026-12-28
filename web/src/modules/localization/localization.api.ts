/** 接口 --> 平台语言目录、已发布界面资源和租户内容译文。 */
import { request, requestPublicLocale } from '../../utils/apiClient'
import type { BusinessOperations } from '../../types/businessApi.generated'

/** 语言目录和文案使用生成字段，方向与无回退语言的空值由语言服务约束。 */
type LanguageResponse = Required<BusinessOperations['publishedLanguages']['response'][number]>
type LanguageDirection = 'LTR' | 'RTL' | 'ltr' | 'rtl'
export type LocaleOption = Omit<LanguageResponse, 'direction' | 'fallbackCode'> & { direction: LanguageDirection; fallbackCode?: string | null }
type BundleResponse = Required<BusinessOperations['getLocaleResource']['response']>
export type LocaleResource = Omit<BundleResponse, 'direction' | 'fallbackCode' | 'fallbackKeys'> & {
  direction: LanguageDirection
  fallbackCode?: string | null
  /** 合并后来自回退语种的键。旧版语言包没有此字段。 */
  fallbackKeys?: BundleResponse['fallbackKeys']
}
type SettingsResponse = Required<BusinessOperations['tenantLanguageOptions']['response']>
export type TenantLanguages = Omit<SettingsResponse, 'languages'> & { languages?: LocaleOption[] }
type LocalePreference = BusinessOperations['getLocalePreference']['response'] & { locale?: string | null }

/** 公共语言目录只提供已启用的语种，供登录页和个人偏好选择。 */
export const listPublishedLanguages = () => requestPublicLocale<LocaleOption[]>('languages')
export const getLocaleMeta = (signal?: AbortSignal) =>
  requestPublicLocale<BusinessOperations['localeMeta']['response']>('meta', signal)
/** 从平台读取所选语种的公开界面文案，供运行时按键翻译。 */
export const getLocaleResource = (code: string) => requestPublicLocale<LocaleResource>(code)
/** 语言目录管理需要平台身份域。 */
export const listPlatformLanguages = () => request<LocaleOption[]>('/languages')
/** 新增语言时提交语言标识，编辑时使用路径中的原语言标识。 */
export const savePlatformLanguage = (entry: LocaleOption, existing: boolean) => request<LocaleOption>(existing ? `/languages/${encodeURIComponent(entry.code)}` : '/languages',
  { method: existing ? 'PUT' : 'POST', body: entry })
/** 读取待维护的语言资源，包括尚未发布的翻译。 */
export const listPlatformTexts = (code: string) => request<BusinessOperations['platformTexts']['response']>(`/languages/${encodeURIComponent(code)}/texts`)
/** 修改一个已有键的译文，由平台记录本次修改及资源版本。 */
export const savePlatformText = (code: string, key: string, text: string) => request(`/languages/${encodeURIComponent(code)}/texts/${encodeURIComponent(key)}`, { method: 'PUT', body: { text } })
/** 发布当前界面文案，由公共资源路由提供新版本。 */
export const publishPlatformTexts = (code: string) => request<LocaleResource>(`/languages/${encodeURIComponent(code)}/publish`, { method: 'POST' })
/** 读取当前租户启用语种和默认语种，选项接口用于普通账号。 */
export const getTenantLanguages = (manage = false) => request<TenantLanguages>(manage ? '/languages' : '/languages/options')
/** 按租户当前获得的平台语言范围保存企业默认语种。 */
export const saveTenantLanguages = ({ defaultLocale, enabledLocales }: TenantLanguages) => request<TenantLanguages>('/languages', { method: 'PUT', body: { defaultLocale, enabledLocales } })
/** 读取当前人员已保存的语言偏好。 */
export const getLocalePreference = () => request<LocalePreference>('/languages/preference')
/** 保存当前人员语言偏好，服务器校验该租户已启用此语言。 */
export const saveLocalePreference = (locale: string) => request('/languages/preference', { method: 'PUT', body: { locale } })

export type ContentKind = 'notices' | 'dictionary-items'
/** 缺少某字段译文时服务端可返回空值，读写时仍使用同一组生成字段。 */
export type ContentText = { [Key in keyof BusinessOperations['getContentText']['response']]?: BusinessOperations['getContentText']['response'][Key] | null }

/** 以业务记录标识查询指定语言，后端复核原记录的数据权限。 */
export const getContentText = (kind: ContentKind, id: string, code: string) => request<ContentText>(`/translations/${kind}/${encodeURIComponent(id)}/${encodeURIComponent(code)}`)
/** 保存原内容的附属译文，不改变业务编码及基础内容。 */
export const saveContentText = (kind: ContentKind, id: string, code: string, body: ContentText) => request<ContentText>(`/translations/${kind}/${encodeURIComponent(id)}/${encodeURIComponent(code)}`, { method: 'PUT', body })
