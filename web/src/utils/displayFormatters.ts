/** 展示工具 --> 统一各列表、审计详情和文件配额的时间及容量单位。 */
import { defaultTexts } from '../modules/configuration/model/localeTexts'
import { localeState, t } from '../modules/configuration/composables/localeStore'
import dayjs from 'dayjs'
import 'dayjs/locale/zh-cn'
import 'dayjs/locale/en'
import relativeTime from 'dayjs/plugin/relativeTime'

dayjs.extend(relativeTime)

export function relationName(id: string | null | undefined, ...candidates: (string | null | undefined)[]) {
  return candidates.map(text => typeof text === 'string' ? text.trim() : '')
    .find(text => text && text !== id && !/(?:^|\D)\d{15,}(?:\D|$)/.test(text))
}

export function localDate(value: string | number | Date) {
  return dayjs(value).locale(localeState.code.toLowerCase().startsWith('zh') ? 'zh-cn' : 'en')
}

export function relativeDate(value?: string) {
  if (!value) return '—'
  const date = localDate(value)
  return date.isValid() ? date.fromNow() : value
}

/**
 * 将后端时间格式化为浏览器所在时区和当前语言的日期和时分秒。空值显示占位，无法解析的时间保留原文本。
 *
 * @param value 后端返回的时间字符串
 * @returns 适合列表和详情展示的时间文本
 */
export function dateTime(value?: string) {
  if (!value) return '—'
  const date = localDate(value)
  if (!date.isValid()) return value
  if (localeState.code === 'zh-CN') return date.format('YYYY/MM/DD HH:mm:ss')
  if (localeState.code === 'en-US') return date.format('MM/DD/YYYY, HH:mm:ss')
  return new Intl.DateTimeFormat(localeState.code, {
    year: 'numeric', month: '2-digit', day: '2-digit',
    hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23',
  }).format(date.valueOf())
}

/**
 * 将配额或文件的字节数按 1024 进位转换为 KiB、MiB、GiB 或 TiB。
 *
 * @param raw 字节数或接口返回的十进制数字字符串
 * @returns 带容量单位的展示文本
 */
export function fileSize(raw: string | number) {
  const value = Number(raw)
  if (value >= 1024 ** 4) return (value / 1024 ** 4).toFixed(2) + ' TiB'
  if (value >= 1024 ** 3) return (value / 1024 ** 3).toFixed(2) + ' GiB'
  if (value >= 1024 ** 2) return (value / 1024 ** 2).toFixed(2) + ' MiB'
  if (value >= 1024) return (value / 1024).toFixed(1) + ' KiB'
  return value + ' B'
}

/** 仅翻译已登记的枚举，业务扩展值和服务端返回的文案原样显示。 */
export function statusLabel(status: string) {
  const key = 'status.' + status
  return Object.hasOwn(defaultTexts, key) ? t(key) : status
}

/** 紧凑日期用于工作台摘要。完整时分秒保留在对应 time 元素的标题中。 */
export function shortDate(value?: string, options: Intl.DateTimeFormatOptions = { dateStyle: 'medium' }) {
  if (!value) return '—'
  const date = localDate(value).valueOf()
  if (Number.isNaN(date)) return value
  const formatter = new Intl.DateTimeFormat(localeState.code, options)
  if (options.day && Object.keys(options).length === 1) {
    return formatter.formatToParts(date).find(part => part.type === 'day')?.value ?? formatter.format(date)
  }
  return formatter.format(date)
}
