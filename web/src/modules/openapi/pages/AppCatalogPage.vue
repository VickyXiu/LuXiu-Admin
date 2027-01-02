<script setup lang="ts">
import { useClipboard } from '@vueuse/core'
import { Alert as TAlert, Button as TButton, Option as TOption, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { computed, inject, ref, shallowRef } from 'vue'
import { routeLocationKey } from 'vue-router'
import { CheckIcon as Check, CloseIcon as Close, FileCopyIcon as CopyDocument, AddIcon as Plus, SettingIcon as Setting, TicketIcon as Tickets } from 'tdesign-icons-vue-next'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import DynamicFormDialog, { type FormField } from '../../../components/DynamicFormDialog.vue'
import { PageDialog } from '../../../components/PageOverlays'
import PagedRecords from '../../../components/PagedRecords.vue'
import { readStatusDetail, useRecordAction } from '../../../hooks/useRecordAction'
import { usePageGuard } from '../../../hooks/workspaceState'
import { request, type Row } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import type { AppInput, OpenApiApp, OpenGrant } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { initialStatus, useSessionStore } from '../../tenancy/composables/sessionStore'
import { apps, directory, grantError, policyLabel, utc, widensScope, type Endpoint } from '../api/governance'
import AppKeys from '../components/AppKeys.vue'
import EndpointGrants from '../components/EndpointGrants.vue'
import OpenPolicies from './OpenPoliciesPage.vue'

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
const issued = shallowRef<{ appKey:string; appSecret:string }>()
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
    endpoints.value = await directory(session.isSystem)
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
      if (!id && item.appKey && item.appSecret) issued.value = { appKey:item.appKey, appSecret:item.appSecret }
      else MessagePlugin.success(t('common.saved'))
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
function showSecret(appSecret:string) {
  issued.value = { appKey:keyPanel.value!.app.appKey!, appSecret }
}
const { copy:copyText } = useClipboard({ legacy:true })
async function copy() {
  if (!issued.value) return
  try {
    await copyText(issued.value.appSecret)
    MessagePlugin.success(t('common.copied'))
  } catch { MessagePlugin.warning(t('openapi.copyManually')) }
}
</script>
<template>
  <PagedRecords ref="list" title="openapi.apps.title" :path="apps" :labels="labels" :actions-width="manage ? 120 : 90" :widths="{ appKey:152, allowedScopes:166, hasSecret:168 }" :wrap-columns="['expireTime','hasSecret']">
    <template #header>
      <t-button theme="default" variant="outline" v-if="session.allowed('settings.manage')" @click="$router.push('/open-api/settings')"><template #icon><Setting /></template>{{ t('openapi.settings.title') }}</t-button>
      <t-button theme="default" variant="outline" :disabled="busy" @click="catalog = true"><template #icon><Tickets /></template>{{ t('integrations.catalog') }}</t-button>
      <t-button theme="primary" v-if="manage" :disabled="busy" @click="open()"><template #icon><Plus /></template>{{ t('openapi.newApp') }}</t-button>
    </template>
    <template #filters="{filters}">
      <AdaptiveSelect v-model="filters.status" clearable :placeholder="t('openapi.appState')" :aria-label="t('openapi.appState')">
        <t-option v-for="item in statusOptions" :key="item.value" v-bind="item" />
      </AdaptiveSelect>
    </template>
    <template #status="{row,loading}">
      <RowStatusSwitch :value="row.status" :name="row.name" :writable="manage" :disabled="busy || loading || !row.id"
        :toggle="next => toggle(row,next)" />
    </template>
    <template #allowedScopes="{ row }">{{ t('openapi.itemCount', {count: row.allowedScopes?.length ?? 0}) }}</template>
    <template #expireTime="{row}">
      <div class="tag-line"><span>{{ dateTime(row.expireTime) }}</span>
        <t-tag variant="light-outline" v-if="expired(row)" theme="danger">{{ t('status.EXPIRED') }}</t-tag>
      </div>
    </template>
    <template #hasSecret="{ row }"><t-tag class="wrap-tag" variant="light-outline" :theme="row.requiresRotation ? 'warning' : row.hasSecret ? 'success' : 'default'">{{ t(row.requiresRotation ? 'wave.rotationNeeded' : row.hasSecret ? 'parameters.configured' : 'parameters.unconfigured') }}</t-tag></template>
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
      <div v-if="form.id" class="full-line identity grid gap-2">
        <p><strong>{{ form.appKey }}</strong> · {{ t('common.version') }} {{ form.version }}</p>
        <p class="tag-line"><span>{{ t('wave.primaryKey') }} · {{ form.appSecretMasked || '—' }}</span>
          <t-tag variant="light-outline" v-if="form.requiresRotation" theme="warning">{{ t('wave.rotationNeeded') }}</t-tag>
        </p>
        <p>{{ t('common.createdAt') }} · {{ dateTime(form.createdAt) }} {{ form.createdByName }} · {{ t('audit.updatedAt') }} · {{ dateTime(form.updatedAt) }} {{ form.updatedByName }}</p>
      </div>
    </template>
    <template #after-fields>
      <div class="full-line grid min-w-0 grid-cols-1 gap-3">
        <b>{{ t('openapi.grant') }} · {{ form.allowedScopes.length }} / {{ endpoints.length }}</b>
        <template v-if="!readonly">
          <p class="muted">{{ t('wave.unavailableEndpoint') }}</p>
          <AdaptiveSelect v-model="form.allowedScopes" multiple filterable collapse-tags collapse-tags-tooltip :disabled="busy"
            :aria-label="t('integrations.scopes')" :placeholder="t('openapi.searchEndpoint')">
            <t-option v-for="item in endpoints" :key="item.code" :value="item.code"
              :disabled="(!item.policy?.enabled || item.policy.maintenance) && !form.allowedScopes.includes(item.code)"
              :label="[item.description,item.method,item.path,policyLabel(item.policy)].filter(Boolean).join(' · ')" />
          </AdaptiveSelect>
        </template>
      </div>
      <EndpointGrants v-model="form.grants" :scopes="form.allowedScopes" :endpoints="endpoints" :readonly="readonly" :pending="busy" />
    </template>
  </DynamicFormDialog>
  <PageDialog v-if="catalog" :model-value="true" width="min(1100px,96vw)" :title="t('integrations.catalog')" @close="catalog = false">
    <OpenPolicies catalog />
    <template #footer><t-button theme="default" variant="outline" @click="catalog = false"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
  <AppKeys v-if="keyPanel" :app="keyPanel.app" :rotate="keyPanel.rotate" @close="keyPanel = undefined" @issued="showSecret" @changed="list?.load()" />
  <PageDialog v-if="issued" :model-value="true" width="min(540px,94vw)" :title="t('integrations.secret')" :show-close="false"
    :close-on-click-modal="false" :close-on-press-escape="false">
    <div class="grid min-w-0 grid-cols-1 gap-3 wrap-anywhere">
      <t-alert theme="warning" :message="t('integrations.once')" />
      <p>{{ t('integrations.key') }} · {{ issued.appKey }}</p>
      <code>{{ issued.appSecret }}</code>
    </div>
    <template #footer>
      <t-button theme="default" variant="outline" @click="copy"><template #icon><CopyDocument /></template>{{ t('common.copy') }}</t-button>
      <t-button theme="primary" @click="issued = undefined"><template #icon><Check /></template>{{ t('common.done') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.identity { overflow-wrap:anywhere }
code { display:block; overflow-wrap:anywhere; user-select:all; padding:12px; background:var(--hover); border-radius:6px }
</style>
