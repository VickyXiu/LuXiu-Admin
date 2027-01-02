<script setup lang="ts">
import TableEmpty from '../../../components/TableEmpty.vue'
import { Button as TButton, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import { DownloadIcon as Download, UploadIcon as Upload } from 'tdesign-icons-vue-next'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { ref, shallowRef } from 'vue'
import PagedRecords from '../../../components/PagedRecords.vue'
import DynamicFormDialog from '../../../components/DynamicFormDialog.vue'
import { request, saveBlob } from '../../../utils/apiClient'
import type { GeneratorDetail, GeneratorTable, TableMetadata } from '../../../types/v1.generated'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { t } from '../../configuration/composables/messageStore'
import CodePreviewDialog from './CodePreviewDialog.vue'
import GeneratorEditor from './GeneratorEditor.vue'
import { useTemplateCategories, type PreviewFile } from '../composables/useCodePreview'

const { categories, standalone } = useTemplateCategories()
const path = '/devtools/codegen/tables'
const labels = { tableName:'devtools.codegen.table', config:'devtools.codegen.templateCategory', entity:'schemas.entity', module:'schemas.module', updatedAt:'audit.updatedAt' }
const list = ref<InstanceType<typeof PagedRecords>>()
const { perform, busy } = useRecordAction()
const available = shallowRef<TableMetadata[]>()
const choice = ref({ tableName:'',moduleName:'',templateCategory:'' })
const detail = shallowRef<GeneratorDetail>()
const preview = shallowRef<{ row:GeneratorTable; files:PreviewFile[] }>()
function openImport() {
  void perform(async () => {
    choice.value = { tableName:'',moduleName:'',templateCategory:'' }
    available.value = await request<TableMetadata[]>('/devtools/codegen/db-tables')
  })
}
function add() {
  if (!standalone.value.some(item => item.value === choice.value.templateCategory)) return
  if (!available.value?.some(item => item.tableName === choice.value.tableName)) return
  void perform(async () => {
    await request(path + '/import', { method:'POST', body:{ ...choice.value } })
    available.value = undefined
    MessagePlugin.success(t('devtools.codegen.imported',{ count:1 }))
    await list.value?.load(1)
  })
}
function act(row:GeneratorTable, kind:'sync'|'delete'|'download'|'preview'|'edit') {
  const url = path + '/' + row.id
  const prompt = kind === 'sync' || kind === 'delete' ? t('devtools.codegen.' + kind + 'Confirm',{ name:row.tableName }) : undefined
  void perform(async () => {
    if (kind === 'edit') detail.value = await request<GeneratorDetail>(url)
    else if (kind === 'download') saveBlob(await request<Blob>(url + '/download',{ blob:true }), row.tableName + '.zip')
    else if (kind === 'preview') {
      const result = await request<{files:PreviewFile[]}>(url + '/preview')
      preview.value = { row, files:result.files }
    } else {
      if (kind === 'sync') await request(url + '/sync',{ method:'POST',query:{version:row.version} })
      else await request(url,{ method:'DELETE' })
      MessagePlugin.success(t(kind === 'sync' ? 'devtools.codegen.synced' : 'devtools.codegen.deleted'))
      await list.value?.load()
    }
  }, prompt)
}
</script>
<template>
  <PagedRecords ref="list" :path="path" title="devtools.codegen.title" :labels="labels" :actions-width="120">
    <template #tabs><slot name="tabs" /></template>
    <template #toolbar-actions><t-button theme="primary" :loading="busy" @click="openImport"><template #icon><Upload /></template>{{ t('devtools.codegen.import') }}</t-button></template>
    <template #config="{row}"><t-tag variant="light-outline" theme="primary">{{ categories.find(item=>item.value === row.config.templateCategory)?.label || '—' }}</t-tag></template>
    <template #entity="{row}">{{ row.config.entityName }}</template>
    <template #module="{row}">{{ row.config.moduleName }}</template>
    <template #actions="{row}">
      <TableActionIcon :action="kind" :label="t('devtools.codegen.' + kind)" v-for="kind in (['edit','sync','preview','download','delete'] as const)" :key="kind"
        :disabled="busy" @click="act(row,kind)" />
    </template>
  </PagedRecords>
  <DynamicFormDialog v-if="available" v-model="choice" open :title="t('devtools.codegen.import')" :pending="busy"
    :fields="[{key:'tableName', label:t('devtools.codegen.table'), kind:'select', required:true, placeholder:t('devtools.codegen.search'),
      options:available.map(row => ({value:row.tableName, label:[row.tableName,row.tableComment].filter(Boolean).join(' · ')}))},
      {key:'moduleName',label:t('schemas.module'),required:true,max:64},
      {key:'templateCategory',label:t('devtools.codegen.templateCategory'),kind:'select',required:true,
       options:standalone}]"
    @close="available = undefined" @submit="add">
    <template #before-fields><TableEmpty v-if="!available.length" /></template>
  </DynamicFormDialog>
  <GeneratorEditor v-if="detail" :detail="detail" @close="detail = undefined" @saved="detail = undefined; list?.load()" />
  <CodePreviewDialog v-if="preview" :title="t('devtools.codegen.preview')" :files="preview.files" @close="preview = undefined">
    <template #actions><t-button theme="default" variant="outline" :loading="busy" @click="act(preview.row,'download')"><template #icon><Download /></template>{{ t('devtools.codegen.download') }}</t-button></template>
  </CodePreviewDialog>
</template>
