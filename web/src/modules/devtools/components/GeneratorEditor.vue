<script setup lang="ts">
import { Alert as TAlert, Button as TButton, MessagePlugin } from 'tdesign-vue-next'
import { RefreshIcon as RefreshRight } from 'tdesign-icons-vue-next'
import { computed, ref, shallowRef, toRaw, watch } from 'vue'
import DynamicFormDialog, { type FormField } from '../../../components/DynamicFormDialog.vue'
import { collectPaginatedItems, request, displayError, type PageResponse } from '../../../utils/apiClient'
import type { CodegenInput, GeneratorDetail, GeneratorTable } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { useRecordAction } from '../../../hooks/useRecordAction'
import GeneratorColumns from './GeneratorColumns.vue'
import { useTemplateCategories, foreignKeys, reservedColumn, templateInput, validConfig, type Column } from '../composables/useCodePreview'

const props = defineProps<{ detail:GeneratorDetail }>()
const emit = defineEmits<{ close:[]; saved:[] }>()
const { busy, perform } = useRecordAction()
const { categories } = useTemplateCategories()
const session = useSessionStore()
const path = '/devtools/codegen/tables'
const table = props.detail.table!
const physical = props.detail.metadata?.columns ?? []
const draft = ref<CodegenInput>({ ...structuredClone(toRaw(table.config!)), version:table.version })
const columns = computed(() => (draft.value.columns || []) as Column[])
const names = computed(() => columns.value.map(c => c.columnName))
const drift = computed(() => physical.length !== names.value.length || physical.some(c => !names.value.includes(c.columnName!)))
const valid = computed(() => validConfig(draft.value.entityName || '',draft.value.moduleName || '',columns.value))
const childTables = shallowRef<GeneratorTable[]>()
const keys = ref<string[]>([])
const loading = ref(false)
const error = ref('')
let revision = 0
async function loadChildren() {
  const current = ++revision
  keys.value = []
  error.value = ''
  loading.value = draft.value.templateCategory === 'SUB'
  if (!loading.value) return
  try {
    if (!childTables.value) {
      const all = await collectPaginatedItems<GeneratorTable>((page,pageSize) =>
        request<PageResponse<GeneratorTable>>(path,{ query:{page,pageSize} }),undefined,session.pagination.maxSize)
      if (revision !== current) return
      childTables.value = all.filter(item => item.tableName !== table.tableName &&
        item.config?.columns?.some(c => c.columnName === 'id') &&
        item.config.columns.some(c => c.columnName === 'tenant_id') === names.value.includes('tenant_id'))
    }
    const child = childTables.value.find(item => item.tableName === draft.value.subTableName)
    if (!child) return
    const other = await request<GeneratorDetail>(path + '/' + child.id)
    if (revision === current && other.metadata) {
      keys.value = foreignKeys(other.metadata).filter(key => other.table?.config?.columns?.some(c => c.columnName === key))
    }
  } catch (e) {
    if (revision === current) error.value = displayError(e as Error)
  } finally {
    if (revision === current) loading.value = false
  }
}
watch(() => draft.value.subTableName, () => { draft.value.subTableFkName = null })
watch([() => draft.value.templateCategory, () => draft.value.subTableName],loadChildren,{ immediate:true })
function select(key:string, values:string[]):FormField {
  const label = t('devtools.codegen.' + key)
  return { key, label, kind:'select', required:true, loading:loading.value,
    options:values.map(value => ({ value, label:value })),
    validate:value => {
      if (!values.includes(String(value))) return t('devtools.codegen.invalidSelection',{label})
      return key === 'treeParentCodeColumn' && value === draft.value.treeCodeColumn ? t('devtools.codegen.distinctParent') : ''
    } }
}
const fields = computed<FormField[]>(() => {
  const result:FormField[] = [
    { key:'entityName',label:t('schemas.entity'),required:true,max:100 },
    { key:'moduleName',label:t('schemas.module'),required:true,max:64 },
    { key:'templateCategory', label:t('devtools.codegen.templateCategory'), kind:'select', required:true, options:categories.value,
      validate:value => categories.value.some(item => item.value === value) ? '' : t('parameters.selectValid') },
  ]
  if (draft.value.templateCategory === 'TREE') {
    result.push(select('treeCodeColumn',names.value),select('treeParentCodeColumn',names.value.filter(name => !reservedColumn(name))),
      select('treeNameColumn',names.value))
  } else if (draft.value.templateCategory === 'SUB') {
    result.push(select('subTableName',childTables.value?.map(row => row.tableName!) || []),select('subTableFkName',keys.value))
  }
  return result
})
function save() {
  if (loading.value || error.value || drift.value || !valid.value) return
  void perform(async () => {
    await request(path + '/' + table.id,{ method:'PUT',body:templateInput(draft.value) })
    MessagePlugin.success(t('devtools.codegen.saved'))
    emit('saved')
  })
}
</script>
<template>
  <DynamicFormDialog v-model="draft" open :fields="fields" :columns="2" width="1080px" :pending="busy"
    :title="t('devtools.codegen.edit') + ' · ' + table.tableName" :confirm-label="t('common.save')" @submit="save" @close="emit('close')">
    <template #after-fields>
      <div class="full-line grid min-w-0 grid-cols-1 gap-3">
        <p v-if="draft.templateCategory === 'SUB'">{{ t('wave.childHint') }}
          <strong v-if="childTables && !childTables.length">{{ t('devtools.codegen.importSubTable') }}</strong>
        </p>
        <Transition name="form-feedback">
          <p v-if="error" role="alert">{{ error }} <t-button theme="default" variant="outline" @click="loadChildren"><template #icon><RefreshRight /></template>{{ t('common.retry') }}</t-button></p>
        </Transition>
        <Transition name="form-feedback">
          <t-alert v-if="drift || !valid" theme="warning" :message="t(drift ? 'wave.syncFirst' : 'schemas.invalid')" />
        </Transition>
        <p>{{ t('wave.reserved') }}</p>
        <GeneratorColumns :metadata="physical" :columns="columns" :busy="busy" manage saved />
      </div>
    </template>
  </DynamicFormDialog>
</template>
