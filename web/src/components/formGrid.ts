/** 缺省宽度只影响排版，载入及导出时不向字段补写 span。 */
export const formColumns = 24

export function validSpan(value: unknown): value is number {
  return typeof value === 'number' && Number.isSafeInteger(value) && value >= 1 && value <= formColumns
}

export function fieldColumn(field: { span?: number }) {
  return { gridColumn: 'span ' + (field.span ?? formColumns) }
}
