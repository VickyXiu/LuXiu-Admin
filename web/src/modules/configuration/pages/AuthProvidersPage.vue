<script setup lang="ts">
import { Button as TButton, Input as TInput, InputNumber as TInputNumber, Textarea as TTextarea, Option as TOption, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import { oidcConfig, oidcEndpoints, oidcFields, oidcFieldsFor, oidcRequired, parseKeySet } from '../model/oidcConfig'
import { vNativeField } from '../../../components/nativeField'
import { CheckIcon as Check, CloseIcon as Close, AddIcon as Plus, FileImportIcon } from 'tdesign-icons-vue-next'
import { computed, ref, useId } from 'vue'
import BinaryChoice from '../../../components/BinaryChoice.vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { PageDialog } from '../../../components/PageOverlays'
import { usePageGuard } from '../../../hooks/workspaceState'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request } from '../../../utils/apiClient'
import { onPageVisit, useSnapshot } from '../../collaboration/composables/useActivity'
import { initialChoice, useSessionStore } from '../../tenancy/composables/sessionStore'
import { dictionaryChoices, t } from '../composables/messageStore'
import type { AuthProvider, ProviderInput, ProviderCheck } from '../../../types/v1.generated'

const session = useSessionStore()
const write = computed(()=>session.allowed('settings.manage'))
const path = '/auth-providers'
const {busy,perform,toggleStatus} = useRecordAction()
const {data,load,error,loading} = useSnapshot<AuthProvider[]>(path)
const draft = ref<Partial<ProviderInput>>()
const id = ref<string>()
const config = ref<Record<string,string | number | boolean | undefined>>({})
const oidc = computed(()=>draft.value?.providerType==='OIDC')
const offline = computed(()=>oidc.value && !!String(config.value.jwks ?? '').trim())
const fileInput = ref<HTMLInputElement>()
const invalidFormat = ref('')
const types = computed(() => dictionaryChoices(session.dicts.auth_provider_type))
const fields = computed(()=>!draft.value?.providerType ? [] : oidc.value ? oidcFieldsFor(offline.value)
  : draft.value.providerType==='LDAP'
  ? ['host','port','useSsl','baseDn','bindDn','userFilter','accountAttr','nameAttr','emailAttr']
  : ['clientId','authorizeUrl','tokenUrl','userInfoUrl','redirectUri','scope','corpId','agentId'])
const formId = useId()
const form = ref<HTMLFormElement>()
const invalid = ref('')
const requiredConfig = computed(() => !draft.value?.providerType ? [] : oidc.value
  ? [...oidcRequired, ...(offline.value ? oidcEndpoints : [])]
  : draft.value.providerType === 'LDAP'
  ? ['host','useSsl','baseDn','userFilter']
  : ['authorizeUrl','tokenUrl','userInfoUrl','redirectUri',...(draft.value?.providerType === 'WECOM' ? ['corpId','agentId'] : ['clientId'])])
const storedSecret = ref(false)
const needsSecret = computed(() => !!draft.value?.providerType && !storedSecret.value && (draft.value?.providerType !== 'LDAP' || !!config.value.bindDn))
function configError(key:string, message:string) {
  invalid.value=key
  invalidFormat.value=message
  const field=form.value?.querySelector<HTMLElement>('[data-field="'+key+'"]')
  field?.querySelector<HTMLElement>('input:not([type=file]),textarea')?.focus({preventScroll:true})
  field?.scrollIntoView?.({block:'center'})
}
async function importKeys() {
  const file=fileInput.value?.files?.[0]
  if (!file || !write.value || busy.value) return
  fileInput.value!.value=''
  const current=config.value
  try {
    const jwks=file.size<=64000 && parseKeySet(await file.text())
    if (current!==config.value || !oidc.value) return
    if (!jwks) throw new Error()
    config.value.jwks=JSON.stringify(jwks)
    invalid.value=''
  } catch {
    if (current===config.value && oidc.value) configError('jwks', t('error.FIELD_FORMAT_INVALID',{field:t('authx.jwks')}))
  }
}
function validate() {
  invalidFormat.value=''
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
  // 认证源配置由服务端原样保存，按 ProviderConfig 的大小写不敏感规则读取当前类型的字段。
  const parsed = JSON.parse(row?.configJson || '{}') as Record<string,unknown>
  const values = new Map(Object.entries(parsed).map(([key, value]) => [key.toLowerCase(), value]))
  config.value = Object.fromEntries((oidc.value ? oidcFields : fields.value).map(key => {
    const value=values.get(key.toLowerCase())
    if (key==='jwks' && value!=null) return [key, JSON.stringify(value)]
    return [key, typeof value==='string' || typeof value==='boolean' || typeof value==='number' ? value : undefined]
  }))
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
  const result = oidc.value ? oidcConfig(config.value) : {
    configJson:JSON.stringify(Object.fromEntries(fields.value.filter(k=>config.value[k]!=null && config.value[k]!=='').map(k=>[k,config.value[k]]))),
  }
  if ('invalid' in result) {
    const field = t('authx.'+result.invalid)
    return configError(result.invalid, result.tooLong ? t('error.FIELD_TOO_LONG',{field:t('authx.sources'),max:4000})
      : t('error.FIELD_FORMAT_INVALID',{field}) + (result.invalid==='scope' ? ' (openid)' : ''))
  }
  const {configJson} = result
  void perform(async()=>{
    if (draft.value) {
      await request(id.value ? path+'/'+id.value : path,{method:id.value?'PUT':'POST',body:{...draft.value,configJson}})
      draft.value=undefined
      await load()
    }
    MessagePlugin.success(t('common.saved'))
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
    MessagePlugin[result.ok ? 'success' : 'error'](result.message || t('client.failed'))
  })
}
const { visible, pagination } = useLocalPagination(() => data.value)
</script>
<template>
  <header class="page-heading">
    <h1>{{ t('authx.title') }}</h1>
    <div v-if="write" class="heading-actions"><t-button theme="primary" :disabled="busy" @click="open()"><template #icon><Plus /></template>{{ t('common.add') }}</t-button></div>
  </header>
  <section class="panel">
    <ListQueryError :error="error" retryable @retry="load()" />
    <AdaptiveTable :data="visible" row-key="id" data-card-below="780" :loading="loading">
      <RecordColumn col-key="name" :title="t('common.name')" min-width="145" />
      <RecordColumn col-key="code" :title="t('common.code')" min-width="130" />
      <RecordColumn :title="t('authx.type')" min-width="172"><template #default="{row}"><t-tag variant="light-outline" theme="primary">{{ types.find(item => item.value === row.providerType)?.label ?? '—' }}</t-tag></template></RecordColumn>
      <RecordColumn :title="t('common.status')" width="128">
        <template #default="{row}">
          <RowStatusSwitch :value="row.enabled" :name="row.name" :writable="write" :disabled="busy || loading || !row.id"
            :text="t(row.enabled?'authx.on':'authx.off')" :toggle="next => toggle(row,next)" />
        </template>
      </RecordColumn>
      <RecordColumn col-key="sortNo" :title="t('common.sortOrder')" width="82" />
      <RecordColumn fixed="right" class-name="operation-column" :title="t('common.actions')" :width="write?158:80">
        <template #default="{row}">
          <TableActionIcon :action="write?'edit':'detail'" :label="t(write?'common.edit':'authx.sources')" :disabled="busy" @click="open(row)" />
          <TableActionIcon v-if="write" action="test" :label="t('authx.test')" :disabled="busy" @click="probe(row)" />
          <TableActionIcon v-if="write" action="delete" :label="t('common.delete')" :disabled="busy" @click="remove(row)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <PageDialog v-if="draft" :model-value="true" :title="t('authx.sources')" align-center width="min(720px,94vw)" :before-close="close">
    <form v-if="draft" ref="form" :id="formId" class="form-grid" novalidate @input="invalid=''" @submit.prevent="save">
      <label data-field="name">
        <span>{{ t('common.name') }}<span class="required" aria-hidden="true"> *</span></span>
        <t-input v-native-field :model-value="draft.name ?? undefined" @update:model-value="draft.name = String($event)" required :disabled="!write || busy" />
        <Transition name="form-feedback">
          <small v-if="invalid==='name'" role="alert">{{ t('form.required',{label:t('common.name')}) }}</small>
        </Transition>
      </label>
      <label data-field="code">
        <span>{{ t('common.code') }}<span class="required" aria-hidden="true"> *</span></span>
        <t-input v-native-field :model-value="draft.code ?? undefined" @update:model-value="draft.code = String($event)" required :disabled="!write || busy" />
        <Transition name="form-feedback">
          <small v-if="invalid==='code'" role="alert">{{ t('form.required',{label:t('common.code')}) }}</small>
        </Transition>
      </label>
      <label data-field="providerType"><span>{{ t('authx.type') }}<span class="required" aria-hidden="true"> *</span></span><AdaptiveSelect v-model="draft.providerType" :disabled="!write || busy" @change="changeProvider"><t-option v-for="kind in types" :key="kind.value" v-bind="kind" /></AdaptiveSelect>
        <Transition name="form-feedback">
          <small v-if="invalid==='providerType'" role="alert">{{ t('form.required',{label:t('authx.type')}) }}</small>
        </Transition>
      </label>
      <label data-field="sortNo"><span>{{ t('common.sortOrder') }}<span class="required" aria-hidden="true"> *</span></span>
        <t-input-number v-native-field v-model="draft.sortNo" :min="0" :decimal-places="0" :disabled="!write || busy" />
        <Transition name="form-feedback">
          <small v-if="invalid==='sortNo'" role="alert">{{ t('form.required',{label:t('common.sortOrder')}) }}</small>
        </Transition>
      </label>
      <input v-if="oidc" ref="fileInput" hidden type="file" accept=".json,application/json" @change="importKeys" />
      <TransitionGroup name="field-row">
        <component v-for="key in fields" :key="key" :is="key === 'useSsl' || key === 'jwks' ? 'div' : 'label'" class="field-label" :class="{'full-line':key==='jwks'}" :data-field="key">
          <span>{{ t('authx.'+key) }}<span v-if="requiredConfig.includes(key)" class="required" aria-hidden="true"> *</span></span>
          <BinaryChoice v-if="key==='useSsl'" v-model="config[key]" code="yes_no" :aria-label="t('authx.'+key)" :disabled="!write || busy" />
          <t-input-number v-native-field v-else-if="key==='port'" :model-value="Number(config[key]) || undefined" @update:model-value="config[key]=$event" :min="1" :max="65535" :disabled="!write || busy" />
          <template v-else-if="key==='jwks'">
            <t-textarea :model-value="String(config.jwks ?? '')" :aria-label="t('authx.jwks')" :disabled="!write || busy"
              @update:model-value="config.jwks=$event" :autosize="{minRows:2,maxRows:5}" />
            <div class="inline-actions">
              <t-button variant="outline" :disabled="!write || busy" @click="fileInput?.click()">
                <template #icon><FileImportIcon /></template>{{ t('files.local') }}
              </t-button>
            </div>
          </template>
          <t-input v-native-field v-else :required="requiredConfig.includes(key)" :model-value="String(config[key] ?? '')" @update:model-value="config[key]=$event" :disabled="!write || busy" :placeholder="key==='userFilter'?'(uid={account})':key==='redirectUri'?'https://example.com/oauth/callback':oidc && key==='scope'?'openid':''" />
          <Transition name="form-feedback">
            <small v-if="invalid===key" role="alert">{{ invalidFormat || t('form.required',{label:t('authx.'+key)}) }}</small>
          </Transition>
        </component>
      </TransitionGroup>
      <label class="full-line" data-field="secret"><span>{{ t('authx.secret') }}<span v-if="needsSecret" class="required" aria-hidden="true"> *</span></span><t-input v-native-field :required="needsSecret" :model-value="draft.secret ?? undefined" @update:model-value="draft.secret = String($event)" type="password" autocomplete="new-password" :disabled="!write || busy" :placeholder="id?t('authx.keep'):''" />
        <Transition name="form-feedback">
          <small v-if="invalid==='secret'" role="alert">{{ t('form.required',{label:t('authx.secret')}) }}</small>
        </Transition>
      </label>
      <div class="field-label" data-field="enabled">
        <span>{{ t('common.status') }}<span class="required" aria-hidden="true"> *</span></span>
        <BinaryChoice v-model="draft.enabled" code="common_status" :aria-label="t('common.status')" :disabled="!write || busy" />
        <Transition name="form-feedback">
          <small v-if="invalid==='enabled'" role="alert">{{ t('form.required',{label:t('common.status')}) }}</small>
        </Transition>
      </div>
    </form>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="busy" @click="close"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" v-if="write" type="submit" :form="formId" :loading="busy"><template #icon><Check /></template>{{ t('common.save') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.form-grid small[role="alert"] { color:var(--bad) }
</style>
