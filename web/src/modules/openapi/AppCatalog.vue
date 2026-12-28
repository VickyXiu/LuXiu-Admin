<script setup lang="ts">
import RowStatusSwitch from '../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { computed, inject, ref, shallowRef } from 'vue'
import { routeLocationKey } from 'vue-router'
import { ElAlert, ElButton, ElMessage, ElOption, ElTag } from 'element-plus'
import { Check, Close, CopyDocument, Plus, Setting, Tickets } from '@element-plus/icons-vue'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import DynamicFormDialog, { type FormField } from '../../components/DynamicFormDialog.vue'
import { PageDialog } from '../../components/PageOverlays'
import PagedRecords from '../../components/PagedRecords.vue'
import { readStatusDetail, useRecordAction } from '../../hooks/useRecordAction'
import { usePageGuard } from '../../hooks/workspaceState'
import { request, type Row } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import type { AppInput, OpenApiApp, OpenGrant } from '../../types/v1.generated'
import { t } from '../localization/messages'
import { initialStatus, useSessionStore } from '../identity/stores/sessionStore'
import { apps, directory, grantError, policyLabel, utc, widensScope, type Endpoint } from './governance'
import AppKeys from './AppKeys.vue'
import EndpointGrants from './EndpointGrants.vue'
import OpenPolicies from './OpenPolicies.vue'

const labels = { name:'openapi.appName', appKey:'integrations.key', allowedScopes:'integrations.scopes',
  rateLimitPerMin:'openapi.requestRate', status:'common.status', expireTime:'space.expireTime', hasSecret:'integrations.secret' }
const session = useSessionStore()
const manage = computed(() => session.allowed('openapi.manage'))
const { busy, perform, toggleStatus } = useRecordAction()
const list = ref<InstanceType<typeof PagedRecords>>()
const catalog = ref(false)
const editing = ref(false)
const readonly = ref(false)
const endpoints = shallowRef<Endpoint[]>([])
const form = ref<Row>({})
const original = shallowRef<OpenGrant[]>([])
const failure = shallowRef<Error>()
const keyPanel = shallowRef<{app:OpenApiApp; rotate:boolean}>()
const issued = shallowRef<{ appKey:string; appSecret:string; keyId?:string }>()
usePageGuard(() => false, () => !!issued.value, () => !!issued.value)
const statusOptions = computed(() => session.dicts.common_status?.map(o => ({ label:o.label, value:Number(o.value) })))
const fields = computed<FormField[]>(() => [
  { key:'name', label:t('openapi.appName'), required:true, max:100 },
  { key:'rateLimitPerMin', label:t('openapi.requestRate'), kind:'integer', min:1, precision:0, required:true },
  { key:'status', label:t('common.status'), kind:'select', required:true, options:statusOptions.value },
  { key:'expireTime', label:t('space.expireTime'), kind:'datetime', clearable:true },
])
const expired = (row:OpenApiApp) => !!row.expireTime && Date.parse(row.expireTime) <= Date.now()
function open(id?:string, view = false) {
  if (!view && !manage.value) return
  void perform(async () => {
    endpoints.value = await directory(!!session.tenant?.isPlatform)
    const app:OpenApiApp = id ? await request<OpenApiApp>(apps + '/' + id) : { status:initialStatus(session.dicts.common_status) }
    failure.value = undefined
    readonly.value = view
    original.value = app.grants || []
    form.value = { ...app, allowedScopes:app.allowedScopes || [], grants:structuredClone(original.value) }
    editing.value = true
  })
}
const linkedId = inject(routeLocationKey, null)?.query.detail
if (typeof linkedId === 'string' && /^\d+$/.test(linkedId)) open(linkedId,true)
function save() {
  if (!manage.value || readonly.value) return
  const { id, version, name, status, allowedScopes, rateLimitPerMin, expireTime, grants } = form.value
  const body:AppInput = { version, name, status, allowedScopes, rateLimitPerMin,
    expireTime:utc(expireTime), grants:grants.filter((g:OpenGrant) => allowedScopes.includes(g.code)) }
  const error = grantError(body,endpoints.value)
  if (error) { failure.value = new Error(error); return }
  void perform(async () => {
    failure.value = undefined
    try {
      const item = await request<OpenApiApp>(apps + (id ? '/' + id : ''), { method:id ? 'PUT' : 'POST', body })
      editing.value = false
      if (!id && item.appKey && item.appSecret) issued.value = { appKey:item.appKey, appSecret:item.appSecret, keyId:item.defaultKeyId ?? undefined }
      else ElMessage.success(t('common.saved'))
      await list.value?.load(id ? undefined : 1)
    } catch (e) { failure.value = e as Error }
  }, widensScope(original.value,body) ? t('wave.grantWarning') : undefined)
}
async function toggle(row: Row, enabled: boolean) {
  if (!manage.value || !row.id) return
  const url = apps + '/' + row.id
  await toggleStatus(row.name, enabled, async () => {
    const { name, allowedScopes, rateLimitPerMin, expireTime, grants } = await readStatusDetail(url, row)
    const body: AppInput = { name, allowedScopes, rateLimitPerMin, expireTime, grants, status:enabled ? 1 : 2, version:row.version }
    await request(url, { method:'PUT', body })
  }, async () => list.value?.load())
}
function remove(row:Row) {
  if (!manage.value) return
  void perform(async () => {
    await request(apps + '/' + row.id, { method:'DELETE' })
    await list.value?.load()
  },t('common.confirmDelete',{ name:row.name }))
}
function showSecret(appSecret:string,keyId?:string) {
  issued.value = { appKey:keyPanel.value!.app.appKey!, appSecret, keyId }
}
async function copy() {
  if (!issued.value) return
  try {
    await navigator.clipboard.writeText(issued.value.appSecret)
    ElMessage.success(t('common.copied'))
  } catch { ElMessage.warning(t('openapi.copyManually')) }
}
</script>
<template>
  <PagedRecords ref="list" title="openapi.apps.title" :path="apps" :labels="labels" :actions-width="manage ? 120 : 90" :widths="{ appKey:152, allowedScopes:166 }">
    <template #header>
      <el-button :icon="Setting" v-if="session.allowed('settings.manage')" @click="$router.push('/open-api/settings')">{{ t('openapi.settings.title') }}</el-button>
      <el-button :icon="Tickets" :disabled="busy" @click="catalog = true">{{ t('integrations.catalog') }}</el-button>
      <el-button v-if="manage" type="primary" :disabled="busy" :icon="Plus" @click="open()">{{ t('openapi.newApp') }}</el-button>
    </template>
    <template #filters="{filters}">
      <AdaptiveSelect v-model="filters.status" clearable :placeholder="t('openapi.appState')" :aria-label="t('openapi.appState')">
        <el-option v-for="item in statusOptions" :key="item.value" v-bind="item" />
      </AdaptiveSelect>
    </template>
    <template #status="{row,loading}">
      <RowStatusSwitch :value="row.status" :name="row.name" :writable="manage" :disabled="busy || loading || !row.id"
        :toggle="next => toggle(row,next)" />
    </template>
    <template #allowedScopes="{ row }">{{ row.allowedScopes?.join(', ') || '—' }}</template>
    <template #expireTime="{row}">
      {{ dateTime(row.expireTime) }} <el-tag v-if="expired(row)" type="danger">{{ t('status.EXPIRED') }}</el-tag>
    </template>
    <template #hasSecret="{ row }"><el-tag :type="row.requiresRotation ? 'warning' : 'primary'">{{ t(row.requiresRotation ? 'wave.rotationNeeded' : row.hasSecret ? 'parameters.configured' : 'parameters.unconfigured') }}</el-tag></template>
    <template #actions="{ row }">
      <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="open(row.id,true)" />
      <TableActionIcon action="keys" :label="t('wave.keys')" :disabled="busy" @click="keyPanel = {app:row,rotate:false}" />
      <template v-if="manage">
        <TableActionIcon action="edit" :label="t('common.edit')" :disabled="busy" @click="open(row.id)" />
        <TableActionIcon action="rotate" :label="t('integrations.rotate')" :disabled="busy" @click="keyPanel = {app:row,rotate:true}" />
        <TableActionIcon action="delete" :label="t('common.delete')" :disabled="busy" @click="remove(row)" />
      </template>
    </template>
  </PagedRecords>
  <DynamicFormDialog v-if="editing" open v-model="form" :title="t(readonly ? 'openapi.appDetail.title' : form.id ? 'openapi.editApp' : 'openapi.newApp')"
    :columns="2" width="min(860px,96vw)" :fields="fields" :readonly="readonly" :pending="busy" :error="failure"
    :confirm-label="t('common.save')" @submit="save" @close="editing = false">
    <template #before-fields>
      <div v-if="form.id" class="full-line identity">
        <strong>{{ form.appKey }}</strong> · {{ t('openapi.appId') }} {{ form.id }} · {{ t('common.version') }} {{ form.version }}
        <p>{{ t('wave.primaryKeyId') }} · {{ form.defaultKeyId || '—' }} · {{ form.appSecretMasked || '—' }}
          <el-tag v-if="form.requiresRotation" type="warning">{{ t('wave.rotationNeeded') }}</el-tag>
        </p>
        <p>{{ t('common.createdAt') }} · {{ dateTime(form.createdAt) }} {{ form.createdByName }} · {{ t('audit.updatedAt') }} · {{ dateTime(form.updatedAt) }} {{ form.updatedByName }}</p>
      </div>
    </template>
    <template #after-fields>
      <div class="full-line">
        <b>{{ t('openapi.grant') }} · {{ form.allowedScopes.length }} / {{ endpoints.length }}</b>
        <template v-if="!readonly">
          <p class="muted">{{ t('wave.unavailableEndpoint') }}</p>
          <AdaptiveSelect v-model="form.allowedScopes" multiple filterable collapse-tags collapse-tags-tooltip :disabled="busy"
            :aria-label="t('integrations.scopes')" :placeholder="t('openapi.searchCode')">
            <el-option v-for="item in endpoints" :key="item.code" :value="item.code"
              :disabled="(!item.policy?.enabled || item.policy.maintenance) && !form.allowedScopes.includes(item.code)"
              :label="[item.code,item.description,item.method,item.path,policyLabel(item.policy)].join(' · ')" />
          </AdaptiveSelect>
        </template>
      </div>
      <EndpointGrants v-model="form.grants" :scopes="form.allowedScopes" :endpoints="endpoints" :readonly="readonly" :pending="busy" />
    </template>
  </DynamicFormDialog>
  <PageDialog v-if="catalog" :model-value="true" width="min(1100px,96vw)" :title="t('integrations.catalog')" @close="catalog = false">
    <OpenPolicies catalog />
    <template #footer><el-button :icon="Close" @click="catalog = false">{{ t('common.close') }}</el-button></template>
  </PageDialog>
  <AppKeys v-if="keyPanel" :app="keyPanel.app" :rotate="keyPanel.rotate" @close="keyPanel = undefined" @issued="showSecret" @changed="list?.load()" />
  <PageDialog v-if="issued" :model-value="true" width="min(540px,94vw)" :title="t('integrations.secret')" :show-close="false"
    :close-on-click-modal="false" :close-on-press-escape="false">
    <el-alert type="warning" :closable="false" :title="t('integrations.once')" />
    <p>{{ t('integrations.key') }} · {{ issued.appKey }}</p>
    <p v-if="issued.keyId">{{ t('wave.keyId') }} · {{ issued.keyId }}</p>
    <code>{{ issued.appSecret }}</code>
    <template #footer>
      <el-button :icon="CopyDocument" @click="copy">{{ t('common.copy') }}</el-button>
      <el-button :icon="Check" type="primary" @click="issued = undefined">{{ t('common.done') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.identity { overflow-wrap:anywhere }
code { display:block; overflow-wrap:anywhere; user-select:all; padding:12px; background:var(--hover); border-radius:6px }
</style>
