/** 状态 --> 一次读取服务端已合并的公开资源，未发布的界面键由本地文案兜底。 */
import { getLocaleMeta, getLocaleResource, type LocaleResource } from '../api/localization.api'
import { normalizeMeta, publicMeta, readOptionalLimits } from '../../../config/runtimeLimits'
import { englishFallbacks } from '../model/englishFallbacks'
import { isEnglish, localeState } from './messageStore'

export { localeState, t, localizedLabels, listSeparator } from './messageStore'
export let defaultLocale = publicMeta.value.defaultLocale
let resourceRequest = 0
let metadataRequest: Promise<void> | undefined

/** 在路由和首屏渲染期间并行读取公开配置。只为本次启动共享在途请求。 */
export function initializeLocaleMeta() {
  return metadataRequest ??= readOptionalLimits(getLocaleMeta).then(data => {
    const meta = normalizeMeta(data)
    defaultLocale = meta.defaultLocale
    publicMeta.value = meta
  }).finally(() => { metadataRequest = undefined })
}

/** 只有确实需要默认语种作参照的操作才等待在途元数据，不重复发请求。 */
export async function resolveDefaultLocale() {
  if (metadataRequest) await metadataRequest
  return defaultLocale
}

/** 平台和公开入口优先恢复浏览器偏好，迟到的默认值不能覆盖用户刚选的语种。 */
export async function activateBrowserLocale(available?: string[]) {
  const current = ++resourceRequest
  if (metadataRequest) await metadataRequest
  if (current !== resourceRequest) return
  const code = browserLocale()
  return activateLocale(available?.length && !available.includes(code) ? defaultLocale : code)
}

/** 服务端已合并回退链。仅对英文缺译的已登记键使用本地译文，其他业务文案照常展示。 */
function bundleTexts(code: string, resource: LocaleResource) {
  if (!isEnglish(code)) return resource.texts
  const texts = { ...resource.texts }
  for (const key of new Set(resource.fallbackKeys)) {
    if (Object.hasOwn(englishFallbacks, key)) delete texts[key]
  }
  return texts
}

/** 切换文案、文档语言和方向；晚完成的旧请求不会覆盖新的语言。 */
export async function activateLocale(code: string, remember = false) {
  const requestId = ++resourceRequest
  let texts: Record<string, string> = {}
  let direction = code === defaultLocale ? publicMeta.value.defaultLocaleDirection : 'ltr'
  try {
    const resource = await getLocaleResource(code)
    texts = bundleTexts(code, resource)
    direction = resource.direction.toLowerCase() === 'rtl' ? 'rtl' : 'ltr'
  } catch {
    // 同语种刷新失败仍用上次成功的版本。中英文均有完整内置资源，其他语种才需尝试默认包。
    if (requestId !== resourceRequest || (code === localeState.code && Object.keys(localeState.texts).length)) return
    if (code !== defaultLocale && !isEnglish(code)) {
      try { texts = (await getLocaleResource(defaultLocale)).texts } catch { /* 使用内置默认文案。 */ }
    }
  }
  if (requestId !== resourceRequest) return
  installLocale(code, direction, texts, remember)
}

/** 公开入口与会话切换共用同一份 Vue I18n 目录和文档语言设置。 */
export function installLocale(code:string, direction:string, texts:Record<string,string> = {}, remember = false) {
  localeState.code = code
  localeState.texts = texts
  localeState.direction = direction.toLowerCase() === 'rtl' ? 'rtl' : 'ltr'
  if (typeof document !== 'undefined') {
    document.documentElement.lang = code
    document.documentElement.dir = localeState.direction
  }
  if (remember) {
    try { window.localStorage.setItem('luxiu:locale', code) } catch { /* 本次语言已生效。 */ }
  }
}

/** 登录前使用本浏览器选过的语言，未选择时使用系统默认语种。 */
export function browserLocale() {
  try { return window.localStorage.getItem('luxiu:locale') || defaultLocale } catch { return defaultLocale }
}
