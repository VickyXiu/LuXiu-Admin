<script setup lang="ts">
import { Alert as TAlert, Button as TButton, Input as TInput, Option as TOption } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { BrowseIcon as View } from 'tdesign-icons-vue-next'
import { computed, ref, shallowRef } from 'vue'
import PageHeader from '../../../components/PageHeader.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import GeneratorColumns from './GeneratorColumns.vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'

import CodePreviewDialog from './CodePreviewDialog.vue'
import { useTemplateCategories, draftColumns, pascal, validConfig, type Column, type PreviewFile, type SourceTable } from '../composables/useCodePreview'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { useSnapshot } from '../../collaboration/composables/useActivity'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request } from '../../../utils/apiClient'
import type { CodegenInput } from '../../../types/v1.generated'

const session = useSessionStore()
const manage = computed(() => session.allowed('ops.manage'))
const { data, loading, error, load } = useSnapshot<SourceTable[]>('/devtools/tables')
const { busy, perform } = useRecordAction()
const table = shallowRef<SourceTable>()
const entity = ref('')
const moduleName = ref('')
const { standalone } = useTemplateCategories()
const templateCategory = ref('')
const columns = ref<Column[]>([])
const files = shallowRef<PreviewFile[]>()
const valid = computed(() => standalone.value.some(item=>item.value === templateCategory.value) && validConfig(entity.value, moduleName.value, columns.value))
function choice(code:string) {
  const items = session.dicts[code]?.filter(x => Number(x.status) !== 2) ?? []
  return String(items.find(x => x.isDefault === true)?.value ?? '')
}
function choose(name:string) {
  const item = data.value?.find(x => x.tableName === name)
  if (!item) return
  table.value = item
  entity.value = pascal(name)
  moduleName.value = ''
  templateCategory.value = ''
  columns.value = draftColumns(item,choice('codegen_control_type'),choice('codegen_query_type'))
}
function preview() {
  if (!table.value || !valid.value || !manage.value) return
  const body: CodegenInput = { templateCategory:templateCategory.value, tableName:table.value.tableName, entityName:entity.value, moduleName:moduleName.value, columns:columns.value }
  void perform(async () => {
    const result = await request<{ files:PreviewFile[] }>('/devtools/codegen/preview', { method:'POST', body })
    files.value = result.files
  })
}
void load()
</script>
<template>
  <PageHeader :title="t('devtools.codegen.title')">
    <template v-if="$slots.tabs" #tabs><slot name="tabs" /></template>
  </PageHeader>
  <ListQueryError :error="error" retryable @retry="load()" />
  <div class="toolbar">
    <AdaptiveSelect filterable :loading="loading" :disabled="busy" :model-value="table?.tableName"
      :aria-label="t('devtools.codegen.table')" :placeholder="t('devtools.codegen.table')" @change="choose">
      <t-option v-for="item in data" :key="item.tableName" :value="item.tableName" :label="[item.tableName,item.tableComment].filter(Boolean).join(' · ')" />
    </AdaptiveSelect>
    <template v-if="table">
      <AdaptiveSelect v-model="templateCategory" :options="standalone" :disabled="busy || !manage" :placeholder="t('devtools.codegen.templateCategory')" :aria-label="t('devtools.codegen.templateCategory')" />
      <label>{{ t('schemas.entity') }}<t-input v-native-field v-model="entity" :disabled="busy || !manage" :maxlength="100" /></label>
      <label>{{ t('schemas.module') }}<t-input v-native-field v-model="moduleName" :disabled="busy || !manage" :maxlength="64" /></label>
    </template>
    <div v-if="manage" class="inline-actions toolbar-actions ms-auto">
      <t-button theme="primary" :disabled="!valid" :loading="busy" @click="preview"><template #icon><View /></template>{{ t('devtools.codegen.preview') }}</t-button>
    </div>
  </div>
  <section class="panel">
    <p v-if="!table" class="hint">{{ t(loading ? 'common.loading' : 'schemas.guide') }}</p>
    <template v-else>
      <Transition name="form-feedback">
        <t-alert v-if="!valid && manage" theme="warning" :title="t('schemas.invalid')" />
      </Transition>
      <GeneratorColumns :metadata="table.columns" :columns="columns" :manage="manage" :busy="busy" />
    </template>
  </section>
  <CodePreviewDialog v-if="files" :title="t('devtools.codegen.preview')" :files="files" @close="files = undefined" />
</template>
<style scoped>
label { display:flex; gap:8px; align-items:center; white-space:nowrap; min-width:0 }
.hint { padding:20px; text-align:center; color:var(--muted) }
</style>
