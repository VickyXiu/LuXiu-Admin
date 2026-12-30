/** 纯界面文案层，也供运行配置和 API 客户端使用，不依赖网络请求。 */
import { reactive } from 'vue'
import { offlineLocale } from '../../config/runtimeLimits'
import { defaultTexts } from './localeTexts'
import { englishFallbacks } from './englishFallbacks'

export const localeState = reactive({ code: offlineLocale, direction: 'ltr', texts: {} as Record<string, string> })
export const isEnglish = (code: string) => /^en(?:-|$)/i.test(code)
export const isChineseLocale = () => /^zh(?:-|$)/i.test(localeState.code)

/** 已发布的资源优先，本地目录同时覆盖离线和资源尚未发布的情况。 */
export function t(key: string, parameters: Record<string, unknown> = {}, fallback?: string) {
  const local = isEnglish(localeState.code) ? englishFallbacks[key] : undefined
  const text = localeState.texts[key] ?? local ?? defaultTexts[key] ?? fallback ?? key
  return text.replace(/\{([\w.-]+)\}/g, (_, name: string) => parameters[name] == null ? `{${name}}` : String(parameters[name]))
}

/** 以当前工作区字典为准。只显示可用且有名称的选项，不合成缺失的业务项。 */
export function dictionaryChoices(items?: readonly { value:string | number; label:string; status?:string | number }[]) {
  return (items ?? []).filter(item => Number(item.status) !== 2 && item.label?.trim())
    .map(item => ({ value: String(item.value), label: item.label.trim() }))
}

/** 保留接口的布尔类型，忽略字典中的非法取值。 */
export function booleanOptions(items?: readonly { value:string | number; label:string; status?:string | number }[]) {
  return (items ?? []).flatMap(({value,label,status}) => value === 'true' || value === 'false'
    ? [{value:value === 'true', label, disabled:Number(status) === 2}] : [])
}

/** common_status 和 yes_no 的字典值是 1/2，筛选接口可能接收布尔值或字符串。 */
export function binaryOptions<T extends boolean | string>(
  items: readonly { value: number | string; label: string }[] | undefined, positive: T, negative: T,
) {
  return (items ?? []).flatMap(({value, label}) => {
    if (Number(value) === 1) return [{ value:positive, label }]
    if (Number(value) === 2) return [{ value:negative, label }]
    return []
  })
}

/** 枚举的业务值和顺序固定，标签在读取时解析，避免模块初始化早于语言加载。 */
export function localizedLabels(keys: Record<string, string>): Readonly<Record<string, string>> {
  const labels = Object.create(null)
  for (const [code, key] of Object.entries(keys)) {
    Object.defineProperty(labels, code, { enumerable: true, get: () => t(key) })
  }
  return labels
}

export function listSeparator(grouped = false) {
  if (isChineseLocale()) return grouped ? '；' : '、'
  return grouped ? '; ' : ', '
}
