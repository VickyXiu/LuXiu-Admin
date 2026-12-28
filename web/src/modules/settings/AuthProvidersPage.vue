<script setup lang="ts">
import { Check, Close, Plus } from '@element-plus/icons-vue'
import { computed, ref, useId } from 'vue'
import { ElButton, ElInput, ElInputNumber, ElOption, ElMessage, ElTableColumn, ElTag, ElLoadingDirective as vLoading } from 'element-plus'
import BinaryChoice from '../../components/BinaryChoice.vue'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ListPagination from '../../components/ListPagination.vue'
import RowStatusSwitch from '../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { PageDialog } from '../../components/PageOverlays'
import { usePageGuard } from '../../hooks/workspaceState'
import { confirmFormClose } from '../../hooks/useUnsavedForm'
import { useRecordAction } from '../../hooks/useRecordAction'
import { request } from '../../utils/apiClient'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import { initialChoice, useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import type { AuthProvider, ProviderInput, ProviderCheck } from '../../types/v1.generated'

const session = useSessionStore()
const write = computed(()=>session.allowed('settings.manage'))
const path = '/auth-providers'
const {busy,perform,toggleStatus} = useRecordAction()
const {data,load,error,loading} = useSnapshot<AuthProvider[]>(path)
const draft = ref<Partial<ProviderInput>>()
const id = ref<string>()
const config = ref<Record<string,string | number | boolean | undefined>>({})
const types = ['LDAP','WECOM','DINGTALK','FEISHU','OIDC']
const fields = computed(()=>!draft.value?.providerType ? [] : draft.value.providerType==='LDAP'
  ? ['host','port','useSsl','baseDn','bindDn','userFilter','accountAttr','nameAttr','emailAttr']
  : ['clientId','authorizeUrl','tokenUrl','userInfoUrl','redirectUri','scope','corpId','agentId'])
const formId = useId()
const form = ref<HTMLFormElement>()
const invalid = ref('')
const requiredConfig = computed(() => !draft.value?.providerType ? [] : draft.value.providerType === 'LDAP'
  ? ['host','useSsl','baseDn','userFilter']
  : ['authorizeUrl','tokenUrl','userInfoUrl','redirectUri',...(draft.value?.providerType === 'WECOM' ? ['corpId','agentId'] : ['clientId'])])
const storedSecret = ref(false)
const needsSecret = computed(() => !!draft.value?.providerType && !storedSecret.value && (draft.value?.providerType !== 'LDAP' || !!config.value.bindDn))
function validate() {
  invalid.value = !draft.value?.providerType ? 'providerType'
    : !Number.isInteger(draft.value.sortNo) ? 'sortNo'
    : draft.value.providerType === 'LDAP' && typeof config.value.useSsl !== 'boolean' ? 'useSsl'
    : typeof draft.value.enabled !== 'boolean' ? 'enabled' : ''
  if (invalid.value) {
    form.value?.querySelector<HTMLElement>('[data-field="'+invalid.value+'"]')?.scrollIntoView?.({block:'center'})
    return false
  }
  const input = Array.from(form.value?.querySelectorAll<HTMLInputElement>('input[required]') ?? [])
    .find(el => !el.value.trim())
  invalid.value = input?.closest('label')?.dataset.field ?? ''
  if (!input) return true
  input.focus({preventScroll:true})
  input.closest('label')?.scrollIntoView?.({block:'center'})
  return false
}
let original = ''
const snapshot = ()=>JSON.stringify([draft.value,config.value])
const dirty = ()=>!!draft.value && snapshot()!==original
usePageGuard(dirty,()=>busy.value)
onPageVisit(()=>void load())
function open(row?:AuthProvider) {
  invalid.value=''
  storedSecret.value=!!row?.hasSecret
  id.value=row?.id
  const {providerType,name,code,enabled,sortNo,version,icon,remark}=row ?? {}
  draft.value={providerType,name,code,enabled:row ? enabled : initialChoice(session.dicts.common_status,true,false),sortNo,version,icon,remark,secret:''}
  const parsed=JSON.parse(row?.configJson || '{}')
  config.value=Object.fromEntries(fields.value.map(k=>[k,parsed[k] ?? parsed[k[0]!.toUpperCase()+k.slice(1)]]))
  original=snapshot()
}
function changeProvider(type: string) {
  if (!draft.value) return
  config.value = type === 'LDAP' ? { useSsl:initialChoice(session.dicts.yes_no,true,false) } : {}
  draft.value.secret = ''
  storedSecret.value = false
  invalid.value = ''
}
async function close() {
  if (await confirmFormClose(dirty(),busy.value)) draft.value=undefined
}
function save() {
  if (!write.value || !draft.value || !validate()) return
  void perform(async()=>{
    if (draft.value) {
      const configJson=JSON.stringify(Object.fromEntries(fields.value.filter(k=>config.value[k]!=null && config.value[k]!=='').map(k=>[k,config.value[k]])))
      await request(id.value ? path+'/'+id.value : path,{method:id.value?'PUT':'POST',body:{...draft.value,configJson}})
      draft.value=undefined
      await load()
    }
    ElMessage.success(t('common.saved'))
  })
}
async function toggle(row: AuthProvider, enabled: boolean) {
  if (!write.value || !row.id) return
  const {providerType,name,code,sortNo,version,icon,remark,configJson} = row
  await toggleStatus(name!, enabled, () => request(path+'/'+row.id, { method:'PUT',
    body:{providerType,name,code,sortNo,version,icon,remark,configJson,secret:'',enabled} }), load)
}
function remove(row:AuthProvider) {
  void perform(async()=>{
    await request(path+'/'+row.id,{method:'DELETE',query:{version:row.version}})
    await load()
  },t('common.deleteNamed',{name:row.name ?? ''}))
}
function probe(row:AuthProvider) {
  void perform(async()=>{
    const result=await request<ProviderCheck>(path+'/'+row.id+'/test',{method:'POST'})
    ElMessage({type:result.ok?'success':'error',message:result.message || t('client.failed')})
  })
}
const { visible, pagination } = useLocalPagination(() => data.value)
</script>
<template>
  <header class="page-heading">
    <h1>{{ t('authx.title') }}</h1>
    <div v-if="write" class="heading-actions"><el-button :icon="Plus" type="primary" :disabled="busy" @click="open()">{{ t('common.add') }}</el-button></div>
  </header>
  <section class="panel">
    <ListQueryError :error="error" retryable @retry="load()" />
    <AdaptiveTable :data="visible" row-key="id" data-card-below="780" v-loading="loading">
      <el-table-column prop="name" :label="t('common.name')" min-width="145" />
      <el-table-column prop="code" :label="t('common.code')" min-width="130" />
      <el-table-column :label="t('authx.type')" min-width="145"><template #default="{row}"><el-tag>{{ t('authx.'+row.providerType) }}</el-tag></template></el-table-column>
      <el-table-column :label="t('common.status')" width="110">
        <template #default="{row}">
          <RowStatusSwitch :value="row.enabled" :name="row.name" :writable="write" :disabled="busy || loading || !row.id"
            :text="t(row.enabled?'authx.on':'authx.off')" :toggle="next => toggle(row,next)" />
        </template>
      </el-table-column>
      <el-table-column prop="sortNo" :label="t('common.sortOrder')" width="82" />
      <el-table-column fixed="right" class-name="operation-column" :label="t('common.actions')" :width="write?158:80">
        <template #default="{row}">
          <TableActionIcon :action="write?'edit':'detail'" :label="t(write?'common.edit':'authx.sources')" :disabled="busy" @click="open(row)" />
          <TableActionIcon v-if="write" action="test" :label="t('authx.test')" :disabled="busy" @click="probe(row)" />
          <TableActionIcon v-if="write" action="delete" :label="t('common.delete')" :disabled="busy" @click="remove(row)" />
        </template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <PageDialog v-if="draft" :model-value="true" :title="t('authx.sources')" align-center width="min(720px,94vw)" :before-close="close">
    <form v-if="draft" ref="form" :id="formId" class="form-grid" novalidate @input="invalid=''" @submit.prevent="save">
      <label data-field="name">
        <span class="required">{{ t('common.name') }}</span>
        <el-input v-model="draft.name" required :disabled="!write || busy" />
        <Transition name="form-feedback">
          <small v-if="invalid==='name'" role="alert">{{ t('form.required',{label:t('common.name')}) }}</small>
        </Transition>
      </label>
      <label data-field="code">
        <span class="required">{{ t('common.code') }}</span>
        <el-input v-model="draft.code" required :disabled="!write || busy" />
        <Transition name="form-feedback">
          <small v-if="invalid==='code'" role="alert">{{ t('form.required',{label:t('common.code')}) }}</small>
        </Transition>
      </label>
      <label data-field="providerType"><span class="required">{{ t('authx.type') }}</span><AdaptiveSelect v-model="draft.providerType" :disabled="!write || busy" @change="changeProvider"><el-option v-for="kind in types" :key="kind" :label="t('authx.'+kind)" :value="kind" /></AdaptiveSelect>
        <Transition name="form-feedback">
          <small v-if="invalid==='providerType'" role="alert">{{ t('form.required',{label:t('authx.type')}) }}</small>
        </Transition>
      </label>
      <label data-field="sortNo"><span class="required">{{ t('common.sortOrder') }}</span>
        <el-input-number v-model="draft.sortNo" :min="0" :precision="0" :disabled="!write || busy" />
        <Transition name="form-feedback">
          <small v-if="invalid==='sortNo'" role="alert">{{ t('form.required',{label:t('common.sortOrder')}) }}</small>
        </Transition>
      </label>
      <TransitionGroup name="field-row">
        <component v-for="key in fields" :key="key" :is="key === 'useSsl' ? 'div' : 'label'" class="field-label" :data-field="key">
          <span :class="{required:requiredConfig.includes(key)}">{{ t('authx.'+key) }}</span>
          <Transition name="form-feedback">
            <small v-if="invalid===key" role="alert">{{ t('form.required',{label:t('authx.'+key)}) }}</small>
          </Transition>
          <BinaryChoice v-if="key==='useSsl'" v-model="config[key]" code="yes_no" :aria-label="t('authx.'+key)" :disabled="!write || busy" />
          <el-input-number v-else-if="key==='port'" :model-value="Number(config[key]) || undefined" @update:model-value="config[key]=$event" :min="1" :max="65535" :disabled="!write || busy" />
          <el-input v-else :required="requiredConfig.includes(key)" :model-value="String(config[key] ?? '')" @update:model-value="config[key]=$event" :disabled="!write || busy" :placeholder="key==='userFilter'?'(uid={account})':key==='redirectUri'?'https://example.com/oauth/callback':''" />
        </component>
      </TransitionGroup>
      <label class="full-line" data-field="secret"><span :class="{required:needsSecret}">{{ t('authx.secret') }}</span><el-input :required="needsSecret" v-model="draft.secret" type="password" autocomplete="new-password" :disabled="!write || busy" :placeholder="id?t('authx.keep'):''" />
        <Transition name="form-feedback">
          <small v-if="invalid==='secret'" role="alert">{{ t('form.required',{label:t('authx.secret')}) }}</small>
        </Transition>
      </label>
      <div class="field-label" data-field="enabled">
        <span class="required">{{ t('common.status') }}</span>
        <BinaryChoice v-model="draft.enabled" code="common_status" :aria-label="t('common.status')" :disabled="!write || busy" />
        <Transition name="form-feedback">
          <small v-if="invalid==='enabled'" role="alert">{{ t('form.required',{label:t('common.status')}) }}</small>
        </Transition>
      </div>
    </form>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="close">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Check" v-if="write" type="primary" native-type="submit" :form="formId" :loading="busy">{{ t('common.save') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.required::before { content:'*'; color:var(--bad); margin-inline-end:4px }
.form-grid small[role="alert"] { color:var(--bad) }
</style>
