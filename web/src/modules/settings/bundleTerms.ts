import type { LanguageBundle } from '../../types/v1.generated'
import { englishFallbacks } from '../localization/englishFallbacks'
import { defaultTexts } from '../localization/localeTexts'
import { isEnglish, textOverride } from '../localization/messages'

export type BundleLanguage = { code: string; name: string; active?: boolean; isDefault?: boolean | null }
export type TermStatus = 'builtin' | 'custom' | 'missing'
export type Term = {
  key: string
  customKey: boolean
  cells: { code: string; value: string; status?: TermStatus }[]
  statuses: TermStatus[]
}

const own = (map: Record<string, string>, key: string) => Object.hasOwn(map, key) ? map[key] : ''

export function isBuiltInKey(key: string) {
  return Object.hasOwn(defaultTexts,key) || Object.hasOwn(englishFallbacks,key)
}

export function builtInText(code: string, key: string) {
  return code.toLowerCase() === 'zh-cn' ? own(defaultTexts,key) : isEnglish(code) ? own(englishFallbacks,key) : ''
}

export function effectiveText(code: string, key: string, texts?: Record<string,string> | null) {
  return (texts && textOverride(code, key, own(texts,key).trim())) || builtInText(code,key)
}

export function bundleTerms(languages: BundleLanguage[], drafts: ReadonlyMap<string, LanguageBundle>) {
  const counts: Record<TermStatus, number> = { builtin: 0, custom: 0, missing: 0 }
  const terms: Term[] = []
  const keys = new Set<string>()
  for (const { code } of languages) {
    for (const key of Object.keys(drafts.get(code)?.texts ?? {})) keys.add(key)
  }
  for (const key of Object.keys(defaultTexts)) keys.add(key)
  for (const key of keys) {
    const cells = languages.map(({code}) => {
      const snapshot = drafts.get(code)
      if (!snapshot) return { code, value: '', status: undefined }
      const original = builtInText(code,key)
      const value = effectiveText(code,key,snapshot.texts)
      const status: TermStatus = !value ? 'missing' : value === original ? 'builtin' : 'custom'
      return { code, value, status }
    })
    // 部分翻译的自定义词条同时属于两个筛选维度。
    const statuses: TermStatus[] = []
    if (cells.every(cell => cell.status === 'builtin')) statuses.push('builtin')
    if (cells.some(cell => cell.status === 'custom')) statuses.push('custom')
    if (cells.some(cell => cell.status === 'missing')) statuses.push('missing')
    for (const status of statuses) counts[status]++
    terms.push({ key, customKey: !isBuiltInKey(key), cells, statuses })
  }
  return { terms, counts }
}

export function matchesTerm(term: Term, status: TermStatus | 'all', search: string) {
  return (status === 'all' || term.statuses.includes(status)) &&
    (!search || term.key.toLowerCase().includes(search) ||
      term.cells.some(cell => cell.value.toLowerCase().includes(search)))
}

// 草稿每次保存、发布都会递增版本，发布版本仅在发布时递增，不能直接比较版本号。
export function hasChanges(draft: LanguageBundle, published: LanguageBundle) {
  const left = draft.texts ?? {}
  const right = published.texts ?? {}
  return Object.keys(left).length !== Object.keys(right).length ||
    Object.keys(left).some(key => !Object.hasOwn(right,key) || left[key] !== right[key])
}
