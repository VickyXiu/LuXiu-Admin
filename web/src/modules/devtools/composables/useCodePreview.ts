import { computed } from 'vue'
import { dictionaryChoices } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import type { CodeFile, CodegenInput, ColumnInput, ColumnMetadata, TableMetadata } from '../../../types/v1.generated'

type Present<T> = { [K in keyof T]-?: NonNullable<T[K]> }
export type PreviewFile = Present<CodeFile>
export type SourceTable = Present<Omit<TableMetadata,'columns'>> & { columns:Present<ColumnMetadata>[] }
export type Column = Present<ColumnInput>
// 导入与快速预览仅支持单表。树表与子表的关联配置由已导入的模板编辑器维护。
export function useTemplateCategories() {
  const session = useSessionStore()
  const categories = computed(() => dictionaryChoices(session.dicts.codegen_template_category))
  const standalone = computed(() => categories.value.filter(item => item.value === 'CRUD'))
  return { categories, standalone }
}
export const identifier = /^[a-zA-Z_][a-zA-Z0-9_]{0,99}$/
export function pascal(name:string) {
  return name.replace(/(?:^|_+)([A-Za-z])/g, (_, first:string) => first.toUpperCase())
}
export function draftColumns(table:SourceTable, controlType:string, queryType:string): Column[] {
  return table.columns.map(c => ({
    columnName:c.columnName, propertyName:pascal(c.columnName), controlType, queryType,
    inList:true, inForm:!c.isPrimaryKey && c.columnName !== 'tenant_id',
  }))
}
export function validConfig(entity:string, moduleName:string, columns:Column[]) {
  const names = new Set([entity.toLowerCase()])
  return identifier.test(entity) && /^[a-zA-Z][a-zA-Z0-9_-]{0,63}$/.test(moduleName) && columns.length > 0 &&
    columns.every(c => {
      const key = c.propertyName.toLowerCase()
      if (!identifier.test(c.propertyName) || names.has(key) || !c.controlType || !c.queryType) return false
      names.add(key)
      return true
    })
}

export function reservedColumn(name:string) {
  return /^(id|tenant_id|is_deleted|version|(created|updated)_(at|by(_type|_name)?))$/i.test(name)
}
export function foreignKeys(table:TableMetadata) {
  return table.columns?.filter(column => column.columnName && !reservedColumn(column.columnName) && !column.isPrimaryKey &&
    /^(bigint|integer|int8)$/i.test(column.dataType || '')).map(column => column.columnName!) ?? []
}
export function templateInput(input:CodegenInput) {
  const tree = input.templateCategory === 'TREE'
  const child = input.templateCategory === 'SUB'
  return {
    ...input,
    treeCodeColumn:tree ? input.treeCodeColumn : null,
    treeParentCodeColumn:tree ? input.treeParentCodeColumn : null,
    treeNameColumn:tree ? input.treeNameColumn : null,
    subTableName:child ? input.subTableName : null,
    subTableFkName:child ? input.subTableFkName : null,
  }
}
