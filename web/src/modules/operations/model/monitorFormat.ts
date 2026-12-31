import { localeState, t } from '../../configuration/composables/localeStore'
import { fileSize } from '../../../utils/displayFormatters'

type Measure = number | null | undefined
export function cacheGroupLabel(code: string, name?: string) {
  return t('monitor.' + code, {}, name?.trim() && name.trim() !== code ? name.trim() : '—')
}
const cacheTypes: Record<string, string> = {
  LOCAL:'operations.cache.local', STRING:'operations.cache.string', LIST:'operations.cache.list',
  SET:'operations.cache.set', SORTEDSET:'operations.cache.sortedSet', HASH:'operations.cache.hash', STREAM:'operations.cache.stream',
}
export function cacheTypeLabel(type?: string | null) {
  return type && Object.hasOwn(cacheTypes, type) ? t(cacheTypes[type]) : type?.trim() || '—'
}
export function numberLabel(value: Measure) {
  return value == null ? '—' : value.toLocaleString(localeState.code)
}
export function milliseconds(value: Measure) {
  return value == null ? '—' : numberLabel(value) + ' ms'
}
export function ratioLabel(value: Measure) {
  return value == null || value < 0 ? '—' : value.toLocaleString(localeState.code, {
    style: 'percent', maximumFractionDigits: 2,
  })
}
export function bytes(value: Measure) {
  return value == null || value < 0 ? '—' : fileSize(value)
}
export function ttl(value: Measure) {
  if (value === -1) return t('common.permanent')
  if (value === -2) return t('operations.cache.expired')
  if (value != null && value >= 0 && value < 60) return t('operations.seconds', { count: value })
  return elapsed(value)
}
export function elapsed(value: Measure) {
  if (value == null || value < 0) return '—'
  const days = Math.floor(value / 86400)
  const clock = [Math.floor(value / 3600) % 24, Math.floor(value / 60) % 60, Math.floor(value % 60)]
    .map(v => String(v).padStart(2, '0')).join(':')
  return days ? t('operations.monitor.days', { days, clock }) : clock
}
