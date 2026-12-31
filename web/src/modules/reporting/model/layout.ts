import type { PrintBinding, PrintLimits, PrintSource } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'

// hiprint uses mm for paper and pt for element geometry.
const paperSizes = { A3: [297,420], A4: [210,297], A5: [148,210], LETTER: [215.9,279.4] } as const
export function dimensions(paper: string, orientation: string) {
  if (!Object.hasOwn(paperSizes, paper) || !['LANDSCAPE','PORTRAIT'].includes(orientation)) throw new Error(t('printing.unsupported'))
  const [short, long] = paperSizes[paper as keyof typeof paperSizes]
  return orientation === 'LANDSCAPE' ? { width: long, height: short } : { width: short, height: long }
}
export interface Panel {
  index?: number
  width: number
  height: number
  printElements: { printElementType: { type: string }; options: Record<string, unknown> }[]
}
export interface Layout { panels: Panel[] }
export function emptyLayout(paper:string, orientation:string): Layout {
  return { panels: [{ index:0, ...dimensions(paper, orientation), printElements: [] }] }
}

const unsafeKey = /^on[a-z]|formatter|styler|callback|script|handler|function|renderer|^(html|href|url|events?|tid|__proto__|prototype|constructor|rowsColumnsMerge|groupFieldsFormatter)$/i
const types = new Set(['text','longText','table','image','hline','vline','rect','oval','barcode','qrcode'])
export function readLayout(json: string, limits?: PrintLimits): Layout {
  const invalid = () => { throw new Error(t('printing.unsupported')) }
  if (json.length > 1_000_000) invalid()
  const layout: Layout = JSON.parse(json, (key, value) => {
    if (unsafeKey.test(key)) invalid()
    if ((key === 'field' || key === 'src') && value != null && typeof value !== 'string') invalid()
    if (typeof value === 'string') {
      if (key !== 'src' && key !== 'type' && limits?.maxTextLength != null && value.length > limits.maxTextLength) invalid()
      if (key === 'src' && value) {
        if (!/^data:image\/(?:png|jpeg|webp);base64,[a-zA-Z0-9+/=]+$/.test(value)) invalid()
      } else if (/[<>\\]|(?:javascript|vbscript|data|file|blob):|\/\/|url\(|expression\(|@import|=>|function\(/i.test(value.replace(/\s/g,''))) invalid()
      if (key === 'field' && value && value.split('.').some(part => !/^[\p{L}\p{N}_-]+$/u.test(part) || ['__proto__','prototype','constructor'].includes(part))) invalid()
    }
    return value
  })
  if (!Array.isArray(layout?.panels) || !layout.panels.length || layout.panels.length > 100) invalid()
  let count = 0
  for (const [index, p] of layout.panels.entries()) {
    // hiprint's editingPanel and page selector both use zero-based positions.
    p.index = index
    if (!Number.isFinite(p.width) || !Number.isFinite(p.height) || p.width <= 0 || p.height <= 0 ||
      (limits?.maxWidth && p.width > limits.maxWidth) || (limits?.maxHeight && p.height > limits.maxHeight) ||
      !Array.isArray(p.printElements)) invalid()
    count += p.printElements.length
    for (const el of p.printElements) {
      const type = el?.printElementType?.type
      if (!types.has(type) || !el.options || typeof el.options !== 'object' || Array.isArray(el.options)) invalid()
      for (const key of ['left','top','width','height']) {
        if (!(key in el.options)) continue
        const value = el.options[key]
        const max = key === 'left' || key === 'width' ? limits?.maxWidth : limits?.maxHeight
        if (typeof value !== 'number' || !Number.isFinite(value) || value < 0 || (max && value > max * 72 / 25.4)) invalid()
        if (value === 0 && (key === 'width' || key === 'height') && type !== 'hline' && type !== 'vline') invalid()
      }
    }
  }
  if (limits?.maxElements != null && count > limits.maxElements) invalid()
  return layout
}

export function saveLayout(layout: Layout, limits?: PrintLimits) {
  const json = JSON.stringify(layout, (key, value) => {
    // hiprint can emit blank script options even when no formatter was configured.
    if (unsafeKey.test(key) && (value === '' || value == null)) return undefined
    return value
  })
  readLayout(json, limits)
  return json
}

export function bindingKey(value?: PrintBinding) {
  const id = value?.type === 'oa' ? value.definitionId : value?.reportId
  return value?.type ? value.type + (id ? '/' + id : '') : ''
}

export function toolsFor(source?: PrintSource, limits?: PrintLimits) {
  const oa = source?.type === 'oa'
  const supplied = source?.fields?.flatMap(f => f.key ? [{ field:f.key, title:f.label?.trim() || '—' }] : []) ?? []
  // OA 字段由绑定接口按发布版本的可读权限裁剪。明细表中以单条记录为取值上下文。
  const fields = oa ? supplied.filter(f => /^(process|form)\./.test(f.field)) : supplied
  const records = oa ? supplied.find(f => f.field === 'records') : undefined
  const variables = (limits?.systemVariables ?? []).map(field => ({ field, title:field }))
  const columns = oa ? supplied.filter(f => f.field.startsWith('records.')).map(column => ({
    ...column, field:column.field.slice('records.'.length), width:100,
    ...(column.field === 'records.signature' && { tableTextType:'image', tableColumnHeight:36 }),
  })) : fields.map(column => ({ ...column, width: 100 }))
  const tools = [
    ...['text','longText','field','table','hline','vline','rect','barcode','qrcode'].map(id => ({
      title: id === 'table' && records ? records.title : t('printing.' + id), type:id === 'field' ? 'text' : id,
      ...(id === 'table' && { field:oa ? 'records' : 'rows', options:{height:36}, columns:[columns.length ? columns : [{ title:t('printing.field'), width:100 }]], editable:true }),
    })),
    ...fields.map(f => ({ ...f, type:'text' })),
    ...variables.map(f => ({ ...f, type:'text' })),
  ]
  // hiprint's property editor reads text, while its element descriptors use title.
  const choices = [...fields, ...(records ? [records] : []), ...variables].map(({ field, title }) => ({ field, text:title }))
  return { fields:choices, tools:tools.map((tool, i) => ({ ...tool, tid:'luxiu.' + i })) }
}
