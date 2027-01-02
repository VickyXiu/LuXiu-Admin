<script setup lang="ts">
import { Button as TButton, Tag as TTag } from 'tdesign-vue-next'
import { computed, defineAsyncComponent, ref } from 'vue'
import { AddIcon as Plus, UploadIcon as Upload } from 'tdesign-icons-vue-next'
import PagedRecords from '../../../components/PagedRecords.vue'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import SysDict from '../../../components/SysDict.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request, saveBlob, type Row } from '../../../utils/apiClient'
import type { OaActionInput, OaDefinition, OaDefinitionInput, OaStatusInput } from '../../../types/v1.generated'
import { portableDefinition } from '../model/transfer'
import TransferDialog from '../components/TransferDialog.vue'
import Deliveries from '../components/Deliveries.vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'

const Designer = defineAsyncComponent(() => import('../components/Designer.vue'))
const Versions = defineAsyncComponent(() => import('../components/Versions.vue'))
const path = '/oa/definitions'
const session = useSessionStore()
const manage = computed(() => session.allowed('oa.definition.manage'))
const publish = computed(() => session.allowed('oa.definition.publish'))
const { busy, confirmUpdate, toggleStatus, perform } = useRecordAction()
const transfer = ref<{source?:OaDefinition}>()
const deliveries = ref<OaDefinition>()
function download(row:Row) {
  if (!manage.value || busy.value) return
  return perform(async ()=>{
    const data = await request<OaDefinitionInput>(path+'/'+row.id+'/export')
    saveBlob(new Blob([JSON.stringify(portableDefinition(data),null,2)],{type:'application/json'}), data.code+'.json')
  })
}
const labels = {name:'oa.name',code:'oa.processCode',category:'oa.category',status:'common.status',publishedVersion:'oa.publishedVersion',
  updatedAt:'common.time',remark:'oa.remark'}
const list = ref<InstanceType<typeof PagedRecords>>()
const editor = ref<{id?:string; readonly?:boolean; version?:number}>()
const history = ref<Row>()
const reload = async () => list.value?.load()
function toggle(row:Row, next:boolean) {
  return toggleStatus(row.name, next, () => request(path+'/'+row.id+'/status',{
    method:'PUT',body:{version:row.version,status:next?1:2} satisfies OaStatusInput,
  }), reload)
}
function release(row:Row) {
  return confirmUpdate(t('oa.confirmAction',{title:row.name,action:t('oa.publish')}), () =>
    request(path+'/'+row.id+'/publish',{method:'POST',body:{version:row.version} satisfies OaActionInput}), reload)
}
function remove(row:Row) {
  return confirmUpdate(t('common.deleteNamed',{name:row.name}), () =>
    request(path+'/'+row.id,{method:'DELETE',query:{version:row.version}}), reload)
}
</script>
<template>
  <PagedRecords ref="list" title="menu.oa.definitions" :path="path" :labels="labels"
    :actions-width="128" :widths="{name:175,code:128,category:100,publishedVersion:152}">
    <template #header>
      <t-button theme="primary" v-if="manage" :disabled="busy" @click="editor={}"><template #icon><Plus /></template>{{ t('oa.new') }}</t-button>
      <t-button theme="default" variant="outline" v-if="manage" :disabled="busy" @click="transfer={}"><template #icon><Upload /></template>{{ t('oa.import') }}</t-button>
    </template>
    <template #filters="{filters}">
      <SysDict mode="select" code="oa_process_category" v-model="filters.category" clearable
        :placeholder="t('oa.category')" :aria-label="t('oa.category')" />
      <SysDict mode="select" code="common_status" v-model="filters.status" clearable numeric
        :placeholder="t('common.status')" :aria-label="t('common.status')" />
    </template>
    <template #category="{row}"><SysDict code="oa_process_category" :model-value="row.category" /></template>
    <template #publishedVersion="{row}">
      <t-tag variant="light-outline" :theme="row.publishedVersion ? 'success' : 'default'">{{ row.publishedVersion || t('oa.unpublished') }}</t-tag>
    </template>
    <template #status="{row}">
      <RowStatusSwitch :value="row.status" :name="row.name" :writable="manage" :disabled="busy"
        :toggle="next=>toggle(row,next)" />
    </template>
    <template #actions="{row}">
      <TableActionIcon action="detail" :label="t('common.detail')" @click="editor={id:row.id,readonly:true}" />
      <TableActionIcon v-if="manage" action="edit" :label="t('oa.designer')" :disabled="busy" @click="editor={id:row.id}" />
      <TableActionIcon v-if="publish" action="publish" :label="t('common.publish')" :disabled="busy" @click="release(row)" />
      <TableActionIcon action="history" :label="t('oa.versionHistory')" @click="history=row" />
      <TableActionIcon v-if="manage" action="clone" :label="t('oa.clone')" :disabled="busy" @click="transfer={source:row}" />
      <TableActionIcon v-if="manage" action="download" :label="t('oa.export')" :disabled="busy" @click="download(row)" />
      <TableActionIcon v-if="manage || session.allowed('oa.monitor')" action="receipts" :label="t('oa.deliveries')" @click="deliveries=row" />
      <TableActionIcon v-if="manage" action="delete" :label="t('common.delete')" :disabled="busy" @click="remove(row)" />
    </template>
  </PagedRecords>
  <Versions v-if="history" :definition="history" @close="history=undefined" @view="editor={ id:history!.id, readonly:true, version:$event }" />
  <Designer v-if="editor" v-bind="editor" @close="editor=undefined" @saved="editor=undefined; reload()" />
  <TransferDialog v-if="transfer" :source="transfer.source" @close="transfer=undefined" @saved="transfer=undefined; reload()" />
  <Deliveries v-if="deliveries?.id" :definition-id="deliveries.id" :name="deliveries.name" @close="deliveries=undefined" />
</template>
