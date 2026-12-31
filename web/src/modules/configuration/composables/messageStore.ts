/** 纯界面文案层，也供运行配置和 API 客户端使用，不依赖网络请求。 */
import { reactive, shallowRef, watch } from 'vue'
import { createI18n } from 'vue-i18n'
import { offlineLocale } from '../../../config/runtimeLimits'
import { defaultTexts } from '../model/localeTexts'
import { englishFallbacks } from '../model/englishFallbacks'

export const isEnglish = (code: string) => /^en(?:-|$)/i.test(code)
export const isChineseLocale = () => /^zh(?:-|$)/i.test(localeState.code)

// 语言包使用扁平键。邮箱、提及和分隔线是普通文本，不是链接消息或复数语法。
const literal = (value:string) => value.replaceAll('@', "{'@'}").replaceAll('|', "{'|'}")
export const i18n = createI18n({
  legacy:false, globalInjection:false, locale:offlineLocale, fallbackLocale:false,
  missingWarn:false, fallbackWarn:false, warnHtmlMessage:false,
  messageResolver(messages, key) {
    const value = messages && typeof messages === 'object' && Object.hasOwn(messages, key) ? (messages as Record<string, string>)[key] : undefined
    return typeof value === 'string' ? literal(value) : null
  },
})
const composer = i18n.global
const published = shallowRef<Record<string,string>>({})
export const localeState = reactive({ code:composer.locale, direction:'ltr', texts:published })

// 切换企业或刷新同一语种时替换整份覆盖层，移除上次发布后已撤回的键。
watch([composer.locale, published], ([code, texts], [previous]) => {
  if (previous && code !== previous) composer.setLocaleMessage(previous, {})
  composer.setLocaleMessage(code, { ...(isEnglish(code) ? englishFallbacks : defaultTexts), ...texts })
}, { immediate:true, flush:'sync' })

/** Vue I18n 负责命名插值。未提供的参数仍显示为占位符，供表单提示和译文预览使用。 */
export function t(key:string, parameters:Record<string,unknown> = {}, fallback?:string):string {
  const named = new Proxy(parameters, {
    get(values, name) {
      if (typeof name !== 'string') return Reflect.get(values, name)
      return Object.hasOwn(values,name) && values[name] != null ? values[name] : '{' + name + '}'
    },
  })
  return composer.t(key, {}, { named, default:literal(fallback ?? key) })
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
