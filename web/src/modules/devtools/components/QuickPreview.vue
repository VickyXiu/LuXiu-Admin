<script setup lang="ts">
import { View } from '@element-plus/icons-vue'
import { computed, ref, shallowRef } from 'vue'
import { ElAlert, ElButton, ElInput, ElOption } from 'element-plus'
import PageHeader from '../../../components/PageHeader.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import GeneratorColumns from '../components/GeneratorColumns.vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'

import CodePreviewDialog from '../components/CodePreviewDialog.vue'
import { draftColumns, pascal, validConfig, type Column, type PreviewFile, type SourceTable } from '../preview'
import { useSessionStore } from '../../identity/stores/sessionStore'
import { t } from '../../localization/messages'
import { useSnapshot } from '../../collaboration/activity'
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
const templateCategory = ref('')
const columns = ref<Column[]>([])
const files = shallowRef<PreviewFile[]>()
const valid = computed(() => !!templateCategory.value && validConfig(entity.value, moduleName.value, columns.value))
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
    <template #actions>
      <el-button :icon="View" v-if="manage" type="primary" :disabled="!valid" :loading="busy" @click="preview">{{ t('devtools.codegen.preview') }}</el-button>
    </template>
  </PageHeader>
  <ListQueryError :error="error" retryable @retry="load()" />
  <div class="toolbar">
    <AdaptiveSelect filterable :loading="loading" :disabled="busy" :model-value="table?.tableName"
      :aria-label="t('devtools.codegen.table')" :placeholder="t('devtools.codegen.table')" @change="choose">
      <el-option v-for="item in data" :key="item.tableName" :value="item.tableName" :label="[item.tableName,item.tableComment].filter(Boolean).join(' · ')" />
    </AdaptiveSelect>
    <template v-if="table">
      <AdaptiveSelect v-model="templateCategory" :disabled="busy || !manage" :placeholder="t('devtools.codegen.templateCategory')" :aria-label="t('devtools.codegen.templateCategory')">
        <el-option value="CRUD" :label="t('devtools.codegen.CRUD')" />
      </AdaptiveSelect>
      <label>{{ t('schemas.entity') }}<el-input v-model="entity" :disabled="busy || !manage" maxlength="100" /></label>
      <label>{{ t('schemas.module') }}<el-input v-model="moduleName" :disabled="busy || !manage" maxlength="64" /></label>
    </template>
  </div>
  <section class="panel">
    <p v-if="!table" class="hint">{{ t(loading ? 'common.loading' : 'schemas.guide') }}</p>
    <template v-else>
      <Transition name="form-feedback">
        <el-alert v-if="!valid && manage" type="warning" :closable="false" :title="t('schemas.invalid')" />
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
