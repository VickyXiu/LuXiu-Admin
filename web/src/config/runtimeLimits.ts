/** 仅公开元数据跨页面共享。企业专属上限由各业务页面按当前权限读取。 */
import { shallowRef } from 'vue'
import type { BusinessOperations } from '../types/businessApi.generated'

type LocaleMeta = BusinessOperations['localeMeta']['response']
export const offlineLocale = 'zh-CN'
/** 未提供业务上限时不推测阈值，交给对应服务校验。 */
export function positiveLimit(value?: number) {
  return value !== undefined && Number.isSafeInteger(value) && value > 0 ? value : undefined
}

/** 兼容旧服务和部分字段缺失。分页未下发时由部署配置提供。 */
export function normalizeMeta(meta?: LocaleMeta) {
  const code = typeof meta?.defaultLocale === 'string' ? meta.defaultLocale.trim() : undefined
  let defaultLocale = offlineLocale
  if (code) {
    try {
      Intl.getCanonicalLocales(code)
      defaultLocale = code
    } catch { /* 浏览器无法格式化的语种不能传给日期或数字组件。 */ }
  }
  return {
    defaultLocale,
    defaultLocaleName: code === defaultLocale && typeof meta?.defaultLocaleName === 'string' ? meta.defaultLocaleName.trim() : undefined,
    defaultLocaleDirection: code === defaultLocale && typeof meta?.defaultLocaleDirection === 'string' && meta.defaultLocaleDirection.toUpperCase() === 'RTL' ? 'rtl' : 'ltr',
    maxInterfaceTextLength: positiveLimit(meta?.maxInterfaceTextLength),
    maxNoticeTranslationLength: positiveLimit(meta?.maxNoticeTranslationLength),
    maxNoticeTitleLength: positiveLimit(meta?.maxNoticeTitleLength),
    maxDictionaryLabelLength: positiveLimit(meta?.maxDictionaryLabelLength),
    paginationDefaultSize: meta?.paginationDefaultSize,
    paginationMaxSize: meta?.paginationMaxSize,
  }
}

export const publicMeta = shallowRef(normalizeMeta())

export interface PaginationLimits {
  defaultSize: number
  maxSize: number
  sizes: number[]
}

/** 旧页签保留合法的自选容量。过大的旧容量收敛到新上限。 */
export function fitPageSize(size: number, limits: PaginationLimits) {
  const value = positiveLimit(size) ?? limits.defaultSize
  return value > limits.maxSize ? limits.maxSize : value
}

/** 报表可设置独立上限。容量候选沿用部署配置，过滤越界项并补齐服务端默认值和上限。 */
export function mergePagination(base: PaginationLimits, preferred?: number, maximum?: number): PaginationLimits {
  const maxSize = positiveLimit(maximum) ?? base.maxSize
  const defaultSize = Math.min(positiveLimit(preferred) ?? base.defaultSize, maxSize)
  const sizes = new Set(base.sizes.filter(size => size <= maxSize))
  sizes.add(defaultSize)
  if (maximum === maxSize) sizes.add(maxSize)
  return { defaultSize, maxSize, sizes: [...sizes].sort((a, b) => a - b) }
}

/** 可选限额接口不可用时仍保留原业务流程，最终约束由提交接口执行。 */
export async function readOptionalLimits<T>(read: (signal: AbortSignal) => Promise<T>): Promise<T | undefined> {
  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), __LUXIU_CONFIG_LOAD_TIMEOUT_MS__)
  try { return await read(controller.signal) }
  catch { return undefined }
  finally { clearTimeout(timer) }
}
