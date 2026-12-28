<script setup lang="ts">
import { Refresh, Setting } from '@element-plus/icons-vue'
import RowStatusSwitch from '../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { computed, ref, shallowRef } from 'vue'
import { ElButton, ElMessage, ElOption, ElTableColumn, ElTag } from 'element-plus'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ListPagination from '../../components/ListPagination.vue'
import ClearableInput from '../../components/ClearableInput.vue'
import DynamicFormDialog, { type FormField } from '../../components/DynamicFormDialog.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import PageHeader from '../../components/PageHeader.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import type { EndpointPolicy, EndpointUpdate, OpenDefaults, OpenDefaultsInput, OpenEndpoint } from '../../types/v1.generated'
import { request, type Row } from '../../utils/apiClient'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import { useSessionStore } from '../identity/stores/sessionStore'
import { localizedLabels, t } from '../localization/messages'
import { endpointsFor, policyLabel } from './governance'

const props = defineProps<{ catalog?:boolean }>()
const session = useSessionStore()
const platform = computed(() => !!session.tenant?.isPlatform)
const manage = computed(() => session.allowed('settings.manage') && !props.catalog)
const view = computed(() => session.allowed('openapi.view'))
const directory = useSnapshot<OpenEndpoint[]>('/open-api/endpoints')
const policies = useSnapshot<EndpointPolicy[]>('/open-api/settings')
const { busy, perform, toggleStatus } = useRecordAction()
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
const draft = ref<Row>()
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
    options:Object.entries(recordModes).map(([value,label]) => ({value,label})) },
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
    const { rateLimitPerMin,keyLifetimeDays,idempotencyMinutes,retryLimit,batchLimit,version } =
      await request<OpenDefaults>('/open-api/defaults')
    draft.value = {rateLimitPerMin,keyLifetimeDays,idempotencyMinutes,retryLimit,batchLimit,version} satisfies Partial<OpenDefaultsInput>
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
      ElMessage.success(t('openapi.saved'))
      if (code.value) refresh()
    } catch (e) { error.value = e as Error }
  })
}
const { visible, pagination } = useLocalPagination(() => rows.value, [keyword, realm])
</script>
<template>
  <PageHeader v-if="!catalog" :title="t('openapi.settings.title')">
    <template #actions>
      <el-button :icon="Setting" v-if="manage" type="primary" :disabled="busy" @click="edit()">{{ t('wave.apiDefaults') }}</el-button>
      <el-button :icon="Refresh" :loading="loading" @click="refresh">{{ t('common.refresh') }}</el-button>
    </template>
  </PageHeader>
  <div class="toolbar">
    <ClearableInput v-model="keyword" :placeholder="t('openapi.searchEndpoint')" :aria-label="t('openapi.searchEndpoint')" />
    <AdaptiveSelect v-if="platform && view" v-model="realm" clearable :placeholder="t('openapi.allRealms')" :aria-label="t('openapi.realm')">
      <el-option v-for="item in ['PLATFORM','TENANT']" :key="item" :value="item" :label="t('space.'+item)" />
    </AdaptiveSelect>
    <el-tag>{{ t('openapi.itemCount',{count:rows.length}) }}</el-tag>
  </div>
  <ListQueryError :error="policies.error.value || directory.error.value" retryable @retry="refresh" />
  <p class="muted">{{ t('wave.idempotent') }}</p>
  <section class="panel">
    <AdaptiveTable :data="visible" row-key="code" data-card-below="780" :empty-text="t(loading ? 'common.loading' : 'common.noRecords')">
      <el-table-column prop="code" :label="t('openapi.endpointCode')" min-width="210">
        <template #default="{row}"><b>{{ row.code }}</b><small>{{ row.description }}</small></template>
      </el-table-column>
      <el-table-column v-if="view" :label="t('openapi.methodPath')" min-width="235">
        <template #default="{row}">
          {{ row.method }} {{ row.path }}
          <small>
            <template v-if="row.realm">{{ t('space.'+row.realm) }} · </template>
            {{ t('wave.payload') }} <span :title="row.payload">{{ payloads[row.payload] ?? '—' }}</span>
            <template v-if="row.permission"> · {{ row.permission }}</template>
          </small>
        </template>
      </el-table-column>
      <el-table-column :label="t('openapi.openStatus')" min-width="166">
        <template #default="{row}">
          <RowStatusSwitch v-if="manage && row.policy" :value="row.policy.enabled" :name="row.code" :writable="manage"
            :disabled="busy || loading || !!policies.error.value || !row.policy.code || typeof row.policy.maintenance !== 'boolean'"
            :toggle="next => toggle(row.policy, next)" />
          <el-tag v-if="!manage || !row.policy || row.policy.maintenance" :type="row.policy?.maintenance ? 'warning' : row.policy?.enabled ? 'success' : 'info'">
            {{ manage && row.policy?.maintenance ? t('wave.maintenance') : policyLabel(row.policy) }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column :label="t('openapi.extraQuota')" min-width="132"><template #default="{row}">{{ row.policy?.rateLimitPerMin ?? '—' }}</template></el-table-column>
      <el-table-column :label="t('openapi.logMode')" min-width="172">
        <template #default="{row}">{{ recordModes[row.policy?.recordMode] ?? '—' }}</template>
      </el-table-column>
      <el-table-column v-if="manage" fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')" width="78">
        <template #default="{row}"><TableActionIcon action="edit" :label="t('common.edit')" :disabled="busy || loading || !row.policy || !!policies.error.value" @click="edit(row.policy)" /></template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <DynamicFormDialog v-if="draft" v-model="draft" open :title="code ? t('wave.policy') + ' · ' + code : t('wave.apiDefaults')"
    :fields="fields" :pending="busy" :error="error" :confirm-label="t('common.save')" @submit="save" @close="draft = undefined" />
</template>
<style scoped>small { display:block; color:var(--muted); white-space:normal; overflow-wrap:anywhere }</style>
