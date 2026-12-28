<script setup lang="ts">
import { Check, Delete, Plus, Promotion, Refresh } from '@element-plus/icons-vue'
import { computed, ref, shallowRef, watch } from 'vue'
import { ElButton, ElMessage, ElOption, ElTag } from 'element-plus'
import { parseFields, type BuilderField } from '../formSchema'
import type { FormInput, FormSchema } from '../../../types/v1.generated'
import { t } from '../../localization/messages'
import { initialStatus, useSessionStore } from '../../identity/stores/sessionStore'
import { onPageVisit } from '../../collaboration/activity'
import { request, collectPaginatedItems, type Row } from '../../../utils/apiClient'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { useRecordAction } from '../../../hooks/useRecordAction'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import DynamicFormDialog, { type FormField } from '../../../components/DynamicFormDialog.vue'

const props = defineProps<{ fields: BuilderField[]; dirty:boolean; invalid:boolean }>()
const emit = defineEmits<{ busy:[value:boolean]; load:[value:BuilderField[]]; saved:[json:string] }>()
const session = useSessionStore()
const manage = computed(() => session.allowed('ops.manage'))
const { perform, busy } = useRecordAction()
watch(busy, value => emit('busy',value))
const schemas = shallowRef<Row[]>([])
const current = shallowRef<Row>()
const form = ref<Row>({})
const editing = ref(false)
const failure = shallowRef<Error>()
const path = '/form-schemas'
const fieldsMeta = computed<FormField[]>(() => [
  { key:'name', label:t('common.name'), required:true, max:100 },
  { key:'code', label:t('common.code'), required:true, max:64 },
  { key:'status', label:t('common.status'), kind:'select', required:true,
    options:session.dicts.common_status?.map(o => ({ label:o.label, value:Number(o.value) })) },
])
async function reload() {
  schemas.value = await collectPaginatedItems<FormSchema>((page,pageSize) => request(path, { query:{ page,pageSize } }), undefined, session.pagination.maxSize)
}
onPageVisit(() => perform(reload))
function select(id?: string) {
  void perform(async () => {
    if (!await confirmFormClose(props.dirty,false)) return
    const item = id ? await request(path + '/' + id) : undefined
    const next = item ? parseFields(item.schemaJson) : []
    current.value = item
    emit('load',next)
  })
}
function edit() {
  failure.value = undefined
  form.value = current.value ? { name:current.value.name, code:current.value.code, status:current.value.status } : { status:initialStatus(session.dicts.common_status) }
  editing.value = true
}
function save() {
  if (props.invalid || !manage.value) return
  void perform(async () => {
    const item = current.value
    const schemaJson = JSON.stringify(props.fields)
    failure.value = undefined
    try {
      current.value = await request(item ? path + '/' + item.id : path, {
        method:item ? 'PUT' : 'POST', body:{ ...form.value, status:form.value.status, schemaJson, version:item?.version } satisfies FormInput,
      })
      emit('saved',schemaJson)
      editing.value = false
    } catch (e) { failure.value = e as Error; return }
    await reload()
  })
}
function change(publish: boolean) {
  const item = current.value
  if (!item || props.dirty || !manage.value) return
  void perform(async () => {
    const url = path + '/' + item.id
    if (publish) {
      const result = await request(url + '/publish', { method:'POST' })
      current.value = result
      ElMessage.success(t('printing.publishedVersion', { version:result.publishedVersion }))
    } else {
      await request(url, { method:'DELETE' })
      current.value = undefined
      emit('load',[])
    }
    await reload()
  }, t(publish ? 'schemas.publish' : 'common.confirmDelete', { name:item.name }))
}
</script>
<template>
  <div class="toolbar">
    <AdaptiveSelect :model-value="current?.id" filterable :disabled="busy" :placeholder="t('schemas.select')" :aria-label="t('schemas.select')" @change="select">
      <el-option v-for="item in schemas" :key="item.id" :label="item.name + ' · ' + item.code" :value="item.id" />
    </AdaptiveSelect>
    <el-tag v-if="current">{{ current.publishedVersion ? t('printing.publishedVersion',{ version:current.publishedVersion }) : t('printing.unpublished') }}</el-tag>
    <el-tag v-if="dirty" type="warning">{{ t('workspace.unsaved') }}</el-tag>
    <el-button :icon="Refresh" :disabled="busy" @click="perform(reload)">{{ t('common.refresh') }}</el-button>
    <template v-if="manage">
      <el-button :icon="Plus" :disabled="busy" @click="select()">{{ t('common.add') }}</el-button>
      <el-button :icon="Check" type="primary" :disabled="busy || invalid" @click="edit">{{ t('printing.draft') }}</el-button>
      <el-button :icon="Promotion" :disabled="busy || !current || dirty || invalid" @click="change(true)">{{ t('common.publish') }}</el-button>
      <el-button :icon="Delete" type="danger" plain :disabled="busy || !current || dirty" @click="change(false)">{{ t('common.delete') }}</el-button>
    </template>
  </div>
  <DynamicFormDialog v-if="editing" v-model="form" open :title="t('printing.draft')" :fields="fieldsMeta" :pending="busy"
    :error="failure" :confirm-label="t('common.save')" @close="editing = false" @submit="save" />
</template>
