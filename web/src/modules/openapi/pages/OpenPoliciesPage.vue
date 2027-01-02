<script setup lang="ts">
import { RollbackIcon } from 'tdesign-icons-vue-next'
import { settingSource, useOverrides } from '../../configuration/composables/useOverrides'
import CodeSegments from '../../../components/CodeSegments.vue'
import { Button as TButton, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import SysDict from '../../../components/SysDict.vue'
import { RefreshIcon as Refresh, SettingIcon as Setting } from 'tdesign-icons-vue-next'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { computed, ref, shallowRef } from 'vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import ClearableInput from '../../../components/ClearableInput.vue'
import DynamicFormDialog, { type FormField } from '../../../components/DynamicFormDialog.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import PageHeader from '../../../components/PageHeader.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { EndpointPolicy, EndpointUpdate, OpenDefaults, OpenDefaultsInput, OpenEndpoint } from '../../../types/v1.generated'
import { request, type Row } from '../../../utils/apiClient'
import { onPageVisit, useSnapshot } from '../../collaboration/composables/useActivity'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { localizedLabels, t } from '../../configuration/composables/messageStore'
import { endpointsFor, policyLabel } from '../api/governance'

const props = defineProps<{ catalog?:boolean }>()
const session = useSessionStore()
const platform = computed(() => session.isSystem)
const manage = computed(() => session.allowed('settings.manage') && !props.catalog)
const view = computed(() => session.allowed('openapi.view'))
const directory = useSnapshot<OpenEndpoint[]>('/open-api/endpoints')
const policies = useSnapshot<EndpointPolicy[]>('/open-api/settings')
const { busy, perform, toggleStatus } = useRecordAction()
const { canReset, restore } = useOverrides(busy)
const loading = computed(() => directory.loading.value || policies.loading.value)
const keyword = ref('')
const realm = ref('')
const rows = computed(() => {
  const entries = view.value && !directory.error.value ? endpointsFor(directory.data.value ?? [],platform.value,true) : []
  const all = new Map(entries.map(e => [e.code,e]))
  if (manage.value) {
    for (const policy of policies.data.value ?? []) {
      if (!policy.code) continue
      const endpoint = all.get(policy.code)
      // Only a platform operator without directory access can manage policies by code alone.
      if (!endpoint && !(platform.value && !view.value)) continue
      all.set(policy.code,{ ...endpoint, code:policy.code, policy })
    }
  }
  const term = keyword.value.toLowerCase().trim()
  return [...all.values()].filter(e => (!realm.value || realm.value === e.realm) &&
    [e.code,e.path,e.description,e.method,e.permission].some(v => v?.toLowerCase().includes(term)))
})
async function refresh() {
  await Promise.all([
    view.value && directory.load(platform.value ? {allRealms:true} : undefined),
    manage.value && policies.load(),
  ])
}
onPageVisit(refresh)
async function toggle(policy: EndpointPolicy, enabled: boolean) {
  if (!manage.value || !policy.code || typeof policy.maintenance !== 'boolean') return
  const { code, maintenance, rateLimitPerMin, recordMode, version } = policy
  const body: EndpointUpdate = { enabled, maintenance, rateLimitPerMin:rateLimitPerMin ?? null, recordMode, version }
  await toggleStatus(code, enabled,
    () => request('/open-api/settings/' + encodeURIComponent(code), { method:'PUT', body }), refresh)
}
const code = ref('')
const policyName = computed(() => directory.data.value?.find(item => item.code === code.value)?.description?.trim())
const draft = ref<Row>()
const defaults = ref<OpenDefaults>()
function showDefaults(settings: OpenDefaults) {
  defaults.value = settings
  error.value = undefined
  const { rateLimitPerMin, keyLifetimeDays, idempotencyMinutes, retryLimit, batchLimit, version } = settings
  draft.value = { rateLimitPerMin, keyLifetimeDays, idempotencyMinutes, retryLimit, batchLimit, version } satisfies Partial<OpenDefaultsInput>
}
const error = shallowRef<Error>()
const recordModes = localizedLabels({ SUMMARY:'wave.summaryMode', METADATA:'wave.metadataMode' })
const payloads = localizedLabels({
  READ:'openapi.query', WRITE:'openapi.write', UPLOAD:'common.upload', BINARY:'common.download',
  ISSUE:'space.initialPassword',
})
const fields = computed<FormField[]>(() => code.value ? [
  { key:'enabled', label:t('openapi.allowExternal'),kind:'switch' },
  { key:'maintenance', label:t('wave.maintenance'),kind:'switch' },
  { key:'rateLimitPerMin',label:t('openapi.extraQuota'),kind:'integer',min:1,precision:0,help:t('openapi.quotaHint') },
  { key:'recordMode',label:t('openapi.logMode'),kind:'select',required:true,
    options:session.dicts.open_record_mode?.map(({value,label}) => ({value,label})) },
] : [
  {key:'rateLimitPerMin',label:t('openapi.requestRate'),kind:'integer',min:1,required:true},
  {key:'keyLifetimeDays',label:t('wave.lifetime'),kind:'integer',min:1,max:3650,required:true},
  {key:'idempotencyMinutes',label:t('wave.window'),kind:'integer',min:1,max:10080,required:true},
  {key:'retryLimit',label:t('wave.retryLimit'),kind:'integer',min:0,max:10,required:true},
  {key:'batchLimit',label:t('wave.batchLimit'),kind:'integer',min:1,max:100,required:true},
])
function edit(policy?:EndpointPolicy) {
  if (!manage.value) return
  error.value = undefined
  code.value = policy?.code || ''
  if (policy) {
    const { enabled,maintenance,rateLimitPerMin,recordMode,version } = policy
    draft.value = {enabled,maintenance,rateLimitPerMin,recordMode,version} satisfies Partial<EndpointUpdate>
    return
  }
  void perform(async () => {
    showDefaults(await request<OpenDefaults>('/open-api/defaults'))
  })
}
function resetDefaults() {
  return restore<OpenDefaults>('open-api/defaults', defaults.value, result => {
    showDefaults(result)
    return refresh()
  })
}
function save() {
  if (!manage.value || !draft.value) return
  const path = code.value ? '/open-api/settings/' + encodeURIComponent(code.value) : '/open-api/defaults'
  if (code.value && (typeof draft.value.enabled !== 'boolean' || typeof draft.value.maintenance !== 'boolean')) {
    error.value = new Error(t('parameters.selectValid'))
    return
  }
  const body = { ...draft.value }
  if (code.value && body.rateLimitPerMin == null) body.rateLimitPerMin = null
  void perform(async () => {
    try {
      await request(path,{method:'PUT',body})
      draft.value = undefined
      MessagePlugin.success(t('openapi.saved'))
      if (code.value) refresh()
    } catch (e) { error.value = e as Error }
  })
}
const { visible, pagination } = useLocalPagination(() => rows.value, [keyword, realm])
</script>
<template>
  <PageHeader v-if="!catalog" :title="t('openapi.settings.title')">
    <template #actions>
      <t-button theme="primary" v-if="manage" :disabled="busy" @click="edit()"><template #icon><Setting /></template>{{ t('wave.apiDefaults') }}</t-button>
      <t-button theme="default" variant="outline" :loading="loading" @click="refresh"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    </template>
  </PageHeader>
  <p class="muted mb-3">{{ t('wave.idempotent') }}</p>
  <ListQueryError :error="policies.error.value || directory.error.value" retryable @retry="refresh" />
  <div class="toolbar">
    <ClearableInput v-model="keyword" :placeholder="t('openapi.searchEndpoint')" :aria-label="t('openapi.searchEndpoint')" />
    <SysDict mode="select" code="access_realm" v-if="platform && view" v-model="realm" clearable :placeholder="t('openapi.allRealms')" :aria-label="t('openapi.realm')" />
    <t-tag variant="light-outline" theme="primary">{{ t('openapi.itemCount',{count:rows.length}) }}</t-tag>
  </div>
  <section class="panel">
    <AdaptiveTable :data="visible" row-key="code" :data-card-below="view ? 1040 : 780" :empty-text="t(loading ? 'common.loading' : 'common.noRecords')">
      <RecordColumn col-key="code" :title="t('openapi.endpointCode')" width="260" :ellipsis="false">
        <template #default="{row}"><b class="wrap-anywhere">{{ row.code }}</b><small v-if="row.description">{{ row.description }}</small>
          <small v-if="row.policy && !session.isSystem">{{ settingSource(row.policy) }}</small></template>
      </RecordColumn>
      <RecordColumn v-if="view" :title="t('openapi.methodPath')" :ellipsis="false">
        <template #default="{row}">
          <span class="whitespace-normal">{{ row.method }} <CodeSegments :value="row.path" /></span>
          <small>
            <template v-if="row.realm">{{ t('space.'+row.realm,{},'—') }} · </template>
            {{ t('wave.payload') }} <span>{{ payloads[row.payload] ?? '—' }}</span>
          </small>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('openapi.openStatus')" width="156">
        <template #default="{row}">
          <RowStatusSwitch v-if="manage && row.policy" :value="row.policy.enabled" :name="row.code" :writable="manage"
            :disabled="busy || loading || !!policies.error.value || !row.policy.code || typeof row.policy.maintenance !== 'boolean'"
            :toggle="next => toggle(row.policy, next)" />
          <t-tag variant="light-outline" v-if="!manage || !row.policy || row.policy.maintenance" :theme="row.policy?.maintenance ? 'warning' : row.policy?.enabled ? 'success' : 'default'">
            {{ manage && row.policy?.maintenance ? t('wave.maintenance') : policyLabel(row.policy) }}
          </t-tag>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('openapi.extraQuota')" width="152"><template #default="{row}">{{ row.policy?.rateLimitPerMin ?? '—' }}</template></RecordColumn>
      <RecordColumn :title="t('openapi.logMode')" width="152">
        <template #default="{row}">{{ session.dicts.open_record_mode?.find(item=>item.value === row.policy?.recordMode)?.label?.trim() || recordModes[row.policy?.recordMode] || '—' }}</template>
      </RecordColumn>
      <RecordColumn v-if="manage" fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')" width="78">
        <template #default="{row}">
          <TableActionIcon v-if="!session.isSystem" action="restore" :label="t('workspace.reset')" :disabled="loading || !!policies.error.value || !canReset('open-api/settings',row.policy)" @click="restore('open-api/settings',row.policy,refresh)" />
          <TableActionIcon action="edit" :label="t('common.edit')" :disabled="busy || loading || !row.policy || !!policies.error.value" @click="edit(row.policy)" /></template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <DynamicFormDialog v-if="draft" :key="String(defaults?.isOverridden)" v-model="draft" open :title="code ? t('wave.policy') + ' · ' + (policyName || code) : t('wave.apiDefaults')"
    :fields="fields" :pending="busy" :error="error" :confirm-label="t('common.save')" @submit="save" @close="draft = undefined">
    <template #before-fields>
      <div v-if="!code && defaults && !session.isSystem" class="full-line inline-actions">
        {{ settingSource(defaults) }}
        <t-button theme="default" variant="outline" :disabled="!canReset('open-api/defaults',defaults)" @click="resetDefaults">
          <template #icon><RollbackIcon /></template>{{ t('workspace.reset') }}
        </t-button>
      </div>
      <p v-if="code && policyName" class="full-line muted wrap-anywhere">{{ t('openapi.endpointCode') }} · {{ code }}</p>
    </template>
  </DynamicFormDialog>
</template>
<style scoped>small { display:block; color:var(--muted); white-space:normal; overflow-wrap:anywhere }</style>
