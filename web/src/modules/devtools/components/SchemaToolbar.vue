<script setup lang="ts">
import { Button as TButton, Option as TOption, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import { CheckIcon as Check, DeleteIcon as Delete, AddIcon as Plus, SendIcon as Promotion, RefreshIcon as Refresh } from 'tdesign-icons-vue-next'
import { computed, ref, shallowRef, watch } from 'vue'
import { parseFields, type BuilderField } from '../model/formSchema'
import type { FormInput, FormSchema } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { initialStatus, useSessionStore } from '../../tenancy/composables/sessionStore'
import { onPageVisit } from '../../collaboration/composables/useActivity'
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
const schemaLabel = (item:Row) => item.name + ' · ' + item.code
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
      MessagePlugin.success(t('printing.publishedVersion', { version:result.publishedVersion }))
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
    <AdaptiveSelect class="schema-select" :model-value="current?.id" :title="current && schemaLabel(current)"
      filterable :disabled="busy" :placeholder="t('schemas.select')" :aria-label="t('schemas.select')" @change="select">
      <t-option v-for="item in schemas" :key="item.id" :label="schemaLabel(item)" :value="item.id" />
    </AdaptiveSelect>
    <t-tag variant="light-outline" v-if="current" :theme="current.publishedVersion ? 'success' : 'default'">{{ current.publishedVersion ? t('printing.publishedVersion',{ version:current.publishedVersion }) : t('printing.unpublished') }}</t-tag>
    <t-tag variant="light-outline" v-if="dirty" theme="warning">{{ t('workspace.unsaved') }}</t-tag>
    <t-button theme="default" variant="outline" :disabled="busy" @click="perform(reload)"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    <template v-if="manage">
      <t-button theme="default" variant="outline" :disabled="busy" @click="select()"><template #icon><Plus /></template>{{ t('common.add') }}</t-button>
      <t-button theme="primary" :disabled="busy || invalid" @click="edit"><template #icon><Check /></template>{{ t('printing.draft') }}</t-button>
      <t-button theme="default" variant="outline" :disabled="busy || !current || dirty || invalid" @click="change(true)"><template #icon><Promotion /></template>{{ t('common.publish') }}</t-button>
      <t-button theme="danger" variant="outline" :disabled="busy || !current || dirty" @click="change(false)"><template #icon><Delete /></template>{{ t('common.delete') }}</t-button>
    </template>
  </div>
  <DynamicFormDialog v-if="editing" v-model="form" open :title="t('printing.draft')" :fields="fieldsMeta" :pending="busy"
    :error="failure" :confirm-label="t('common.save')" @close="editing = false" @submit="save" />
</template>
<style scoped>
.toolbar > .schema-select { inline-size: min(100%, 320px); flex: none; }
@media (max-width: 900px) {
  .toolbar > .schema-select { inline-size: 100%; }
}
</style>
