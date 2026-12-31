import { match } from 'pinyin-pro'

/** 原文优先。仅对包含汉字的标签扩展连续全拼、首字母和混合检索。 */
export function matchesPinyin(text: string, query: string): boolean {
  const term = query.trim().toLowerCase()
  if (!term || text.toLowerCase().includes(term)) return true
  return /\p{Script=Han}/u.test(text) && /[a-zü]/.test(term)
    && match(text, term, { precision: 'start', continuous: true, insensitive: true, v: true }) !== null
}
