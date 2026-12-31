import { match } from 'pinyin-pro'

/** 原文优先。仅对包含汉字的标签扩展连续全拼、首字母和混合检索。 */
export function matchesPinyin(text: string, query: string, mode: 'prefix' | 'keyword' = 'prefix'): boolean {
  const term = query.trim().toLowerCase()
  if (!term || text.toLowerCase().includes(term)) return true
  if (!/\p{Script=Han}/u.test(text) || !/[a-zü]/.test(term)) return false
  const options = { continuous: true, insensitive: true, v: true }
  // 技术树的隐藏说明常含大量相同字。按连续首字母或完整音节查找，避免 zh 匹配“日志”的“志”。
  if (mode === 'keyword') {
    return match(text, term, { ...options, precision: 'first', lastPrecision: 'first' }) !== null
      || match(text, term, { ...options, precision: 'every', lastPrecision: 'every' }) !== null
  }
  return match(text, term, { ...options, precision: 'start' }) !== null
}
