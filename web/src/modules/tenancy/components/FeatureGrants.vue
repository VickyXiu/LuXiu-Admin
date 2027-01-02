<script setup lang="ts">
import { Alert as TAlert, Button as TButton, Input as TInput, Option as TOption, TabPanel as TTabPanel, Tabs as TTabs, MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { vNativeField } from '../../../components/nativeField'
import { CheckIcon as Check, CloseIcon as Close, RefreshIcon as Refresh, RefreshIcon as RefreshRight, MinusCircleIcon as Remove } from 'tdesign-icons-vue-next'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { menuTitle } from '../../../layout/contextMenu'
import { computed, onMounted, ref } from 'vue'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveSelect, { matchesNamedOption } from '../../../components/AdaptiveSelect'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { usePageGuard } from '../../../hooks/workspaceState'
import { dateTime, relationName } from '../../../utils/displayFormatters'
import { ApiError, displayError, collectPaginatedItems, request } from '../../../utils/apiClient'
import { useSessionStore, type Menu } from '../composables/sessionStore'
import { listSeparator, t } from '../../configuration/composables/messageStore'
import MenuChoices from '../../configuration/components/MenuChoices.vue'
import type { TenantPackage, TenantFeatureGrant, GrantImpact, FeatureInput, TenantFeatureGrantHistory } from '../../../types/v1.generated'
import { flatten } from '../../organization/model/resources'

const props = defineProps<{ id:string; name:string }>()
const emit = defineEmits<{ close:[]; saved:[] }>()
const path = '/tenants/' + props.id + '/feature-grants'
const session = useSessionStore()
const tab = ref('grants')
const manage = session.allowed('system.tenants.manage')
const { busy, perform } = useRecordAction()
const { rows, page, size, total, error, retry, load, changeSize } = usePaginatedQuery<TenantFeatureGrantHistory>(() => path + '/history', () => ({}))
const packages = ref<TenantPackage[]>([])
const menus = ref<Menu[]>([])
const names = computed(() => new Map(flatten(menus.value).map(item => [item.id, menuTitle(item)])))
const original = ref<TenantFeatureGrant>()
type GrantDraft = { packageId:string|null; grantedMenuIds:string[]; remark:string; reason:string }
const draft = ref<GrantDraft>()
const failure = ref('')
const baseline = ref('')
function snapshot({ packageId, grantedMenuIds, remark, reason }:GrantDraft) {
  return JSON.stringify([packageId, [...new Set(grantedMenuIds)].sort(), remark, reason])
}
const dirty = () => !!draft.value && snapshot(draft.value) !== baseline.value
usePageGuard(dirty, () => busy.value)
async function close() {
  if (await confirmFormClose(dirty(), busy.value)) emit('close')
}
function reset(grant:TenantFeatureGrant) {
  stale.value = false
  original.value = grant
  draft.value = { packageId:grant.packageId ?? null, grantedMenuIds:[...(grant.grantedMenuIds ?? [])],
    remark:grant.remark ?? '', reason:'' }
  baseline.value = snapshot(draft.value)
}
async function init() {
  failure.value = ''
  try {
    const [grant, tree, list] = await Promise.all([
      request<TenantFeatureGrant>(path), request<Menu[]>('/tenant-packages/grantable-menus'),
      collectPaginatedItems<TenantPackage>((page,pageSize) => request('/tenant-packages', { query:{ page,pageSize } }), undefined, session.pagination.maxSize),
    ])
    menus.value = tree
    packages.value = list
    reset(grant)
  } catch (e) { failure.value = displayError(e as Error) || t('client.failed') }
}
function apply(id?:string) {
  if (!draft.value || !manage) return
  const item = packages.value.find(row => row.id === id)
  draft.value.packageId = item?.id ?? null
  if (item) draft.value.grantedMenuIds = [...(item.menuIds ?? [])]
}
const packageName = (id?:string|null) => id ? relationName(id, packages.value.find(row => row.id === id)?.name) || '—' : t('platform.packages.none')
function diff(after:string[], before:string[]) {
  const old = new Set(before)
  return after.filter(id => !old.has(id)).map(id => names.value.get(id) || '—').join(listSeparator()) || '—'
}
const stale = ref(false)
const history = ref<TenantFeatureGrantHistory>()
function viewHistory(id:string) {
  void perform(async () => { history.value = await request(path + '/history/' + id) })
}
function save() {
  if (!manage || !dirty() || stale.value) return
  const body = { ...draft.value!, grantedMenuIds:[...draft.value!.grantedMenuIds], version:original.value?.version } satisfies FeatureInput
  void perform(async () => {
    try {
      const impact = await request<GrantImpact>(path + '/preview', { method:'POST', body })
      if (!Array.isArray(impact.removedMenuIds) || impact.version == null) throw new Error(t('client.failed'))
      if (impact.version !== body.version) { stale.value = true; return }
      const previousPackage = original.value?.packageId ?? null
      const message = [t('platform.confirmGrants'),
        previousPackage !== body.packageId && t('platform.packages.switch', {
          before:packageName(previousPackage), after:packageName(body.packageId) }),
        t('platform.granted') + ' · ' + diff(impact.addedMenuIds ?? [],[]),
        t('platform.revoked') + ' · ' + diff(impact.removedMenuIds,[]),
        t('wave.impact',{roles:impact.affectedRoles,users:impact.affectedUsers})].filter(Boolean).join(' / ')
      try { await confirmAction(message,t('form.confirm'),t('form.confirm')) } catch { return }
      reset(await request<TenantFeatureGrant>(path, { method:'PUT', body:{ ...body,
        packageVersion:impact.packageVersion, confirmedRemovedMenuIds:impact.removedMenuIds } }))
      MessagePlugin.success(t('platform.grantsSaved'))
      emit('saved')
      await load(1)
    } catch (e) {
      if (e instanceof ApiError && e.status === 409) stale.value = true
      else throw e
    }
  })
}
onMounted(() => { void init(); void load() })
</script>
<template>
  <PageDialog :preparing="!draft && !failure" :model-value="true" :title="[t('platform.featureGrants.title'), name?.trim() || '—'].join(' · ')"
    width="min(1040px, 94vw)" align-center :before-close="close">
    <t-tabs v-model="tab" class="grant-tabs">
      <t-tab-panel value="grants" :label="t('space.menuIds')" :destroy-on-hide="false">
        <ListQueryError :error="failure" retryable @retry="init" />
        <section v-if="draft" class="panel grants">
          <div class="heading-actions">
            <strong>{{ t('platform.packages.bound') }} · {{ packageName(original?.packageId) }}</strong>
            <template v-if="manage">
              <AdaptiveSelect :model-value="packages.some(item => item.id === draft?.packageId) ? draft.packageId : undefined" clearable filterable :disabled="busy"
                :title="draft.packageId ? packageName(draft.packageId) : undefined" :filter="matchesNamedOption"
                :placeholder="t('platform.packages.choose')" :aria-label="t('platform.packages.choose')" @change="apply">
                <t-option v-for="item in packages" :key="item.id" :value="item.id!" :disabled="item.status !== 1"
                  :label="relationName(item.id, item.name) || '—'" :data-code="item.code">
                  {{ relationName(item.id, item.name) || '—' }}<span v-if="item.code" class="option-code"> · {{ item.code }}</span>
                </t-option>
              </AdaptiveSelect>
              <t-button theme="default" variant="outline" :disabled="busy || !packages.some(item => item.id === draft?.packageId && item.status === 1)" @click="apply(draft.packageId!)"><template #icon><Check /></template>{{ t('platform.packages.apply') }}</t-button>
              <t-button theme="default" variant="outline" :disabled="busy || !draft.packageId" @click="apply()"><template #icon><Remove /></template>{{ t('platform.packages.unlink') }}</t-button>
            </template>
          </div>
          <Transition name="form-feedback">
            <t-alert v-if="manage" theme="info" :title="t('platform.packages.rules')" />
          </Transition>
          <small>{{ t('platform.commonHint') }}</small>
          <MenuChoices v-model="draft.grantedMenuIds" :menus="menus" :disabled="!manage || busy" />
          <div class="form-grid">
            <label>{{ t('platform.remark') }}<t-input v-native-field v-model="draft.remark" :disabled="!manage || busy" /></label>
            <label v-if="manage">{{ t('common.reason') }}<t-input v-native-field v-model="draft.reason" :disabled="busy" /></label>
          </div>
          <Transition name="form-feedback">
            <t-alert v-if="stale" :title="t('wave.stale')" theme="warning">
              <t-button theme="default" variant="outline" :disabled="busy" @click="perform(init,t('wave.reload'))"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
            </t-alert>
          </Transition>
        </section>
      </t-tab-panel>
      <t-tab-panel value="history" :label="t('platform.grantHistory.title')" lazy destroy-on-hide>
        <section class="grant-history">
          <ListQueryError :error="error" retryable @retry="retry" />
          <AdaptiveTable :data="rows" data-card-below="780">
            <RecordColumn :title="t('monitor.createdAt')" min-width="158"><template #default="{row}">{{ dateTime(row.createdAt) }}</template></RecordColumn>
            <RecordColumn col-key="operatorName" :title="t('audit.actor')">
              <template #default="{row}">{{ row.operatorName?.trim() || '—' }}</template>
            </RecordColumn>
            <RecordColumn :title="t('platform.packages.title')"><template #default="{row}">{{ packageName(row.packageId) }}</template></RecordColumn>
            <RecordColumn :title="t('platform.granted')"><template #default="{row}">{{ diff(row.afterMenuIds,row.beforeMenuIds) }}</template></RecordColumn>
            <RecordColumn :title="t('platform.revoked')"><template #default="{row}">{{ diff(row.beforeMenuIds,row.afterMenuIds) }}</template></RecordColumn>
            <RecordColumn col-key="reason" :title="t('common.reason')">
              <template #default="{row}">{{ row.reason?.trim() || '—' }}</template>
            </RecordColumn>
            <RecordColumn fixed="right" class-name="operation-column" width="78" :ellipsis="false" :title="t('common.detail')"><template #default="{row}">
              <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="viewHistory(row.id)" />
            </template></RecordColumn>
          </AdaptiveTable>
          <PageDialog v-if="history" :model-value="true" :title="t('platform.grantHistory.title')" width="min(640px,94vw)" @close="history = undefined">
            <p>{{ [history.operatorName?.trim() || '—', dateTime(history.createdAt)].filter(Boolean).join(' · ') }}</p>
            <p>{{ [packageName(history.packageId), history.reason?.trim()].filter(Boolean).join(' · ') }}</p>
            <h3>{{ t('wave.before') }}</h3><p>{{ diff(history.beforeMenuIds ?? [],[]) }}</p>
            <h3>{{ t('wave.after') }}</h3><p>{{ diff(history.afterMenuIds ?? [],[]) }}</p>
            <template #footer><t-button theme="default" variant="outline" @click="history = undefined"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
          </PageDialog>
          <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
        </section>
      </t-tab-panel>
    </t-tabs>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="busy" @click="close"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <template v-if="tab === 'grants' && manage && draft">
        <t-button theme="default" variant="outline" :disabled="busy || !dirty()" @click="reset(original!)"><template #icon><RefreshRight /></template>{{ t('common.reset') }}</t-button>
        <t-button theme="primary" :loading="busy" :disabled="!dirty() || stale" @click="save"><template #icon><Check /></template>{{ t('common.save') }}</t-button>
      </template>
    </template>
  </PageDialog>
</template>
<style scoped>
.grant-tabs.t-tabs { overflow:visible }
.grant-tabs :deep(.t-tabs__header) { position:sticky; top:calc(-1 * var(--panel-inset)); z-index:var(--layer-dialog-sticky); background:var(--panel) }
.grant-tabs :deep(.t-tabs__content) { overflow:visible }
.grants { padding:var(--panel-inset); display:grid; grid-template-columns:minmax(0,1fr); gap:12px }
.grants .t-select__wrap { width:min(280px,100%) }
</style>
