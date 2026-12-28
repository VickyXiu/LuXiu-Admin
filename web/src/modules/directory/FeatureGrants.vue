<script setup lang="ts">
import { Check, Close, Refresh, RefreshRight, Remove } from '@element-plus/icons-vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { menuTitle } from '../../layout/contextMenu'
import { computed, onMounted, ref } from 'vue'
import { confirmFormClose } from '../../hooks/useUnsavedForm'
import { PageDialog } from '../../components/PageOverlays'
import { ElMessageBox, ElAlert, ElButton, ElInput, ElMessage, ElOption, ElTableColumn } from 'element-plus'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import AdaptiveTable from '../../components/AdaptiveTable'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { usePageGuard } from '../../hooks/workspaceState'
import { dateTime } from '../../utils/displayFormatters'
import { ApiError, displayError, collectPaginatedItems, request } from '../../utils/apiClient'
import { useSessionStore, type Menu } from '../identity/stores/sessionStore'
import { listSeparator, t } from '../localization/messages'
import MenuChoices from './MenuChoices.vue'
import type { TenantPackage, TenantFeatureGrant, GrantImpact, FeatureInput, TenantFeatureGrantHistory } from '../../types/v1.generated'
import { flatten } from './resources'

const props = defineProps<{ id:string; name:string }>()
const emit = defineEmits<{ close:[]; saved:[] }>()
const path = '/tenants/' + props.id + '/feature-grants'
const session = useSessionStore()
const manage = session.allowed('platform.tenants.manage')
const { busy, perform } = useRecordAction()
const { rows, page, size, total, error, retry, load, changeSize } = usePaginatedQuery<TenantFeatureGrantHistory>(null, () => path + '/history', () => ({}))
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
  } catch (e) { failure.value = displayError(e as Error) }
}
function apply(id?:string) {
  if (!draft.value || !manage) return
  const item = packages.value.find(row => row.id === id)
  draft.value.packageId = item?.id ?? null
  if (item) draft.value.grantedMenuIds = [...(item.menuIds ?? [])]
}
const packageName = (id?:string|null) => packages.value.find(row => row.id === id)?.name ?? id ?? t('platform.packages.none')
function diff(after:string[], before:string[]) {
  const old = new Set(before)
  return after.filter(id => !old.has(id)).map(id => names.value.get(id) || id).join(listSeparator()) || '—'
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
      try { await ElMessageBox.confirm(message,t('form.confirm'),{type:'warning'}) } catch { return }
      reset(await request<TenantFeatureGrant>(path, { method:'PUT', body:{ ...body,
        packageVersion:impact.packageVersion, confirmedRemovedMenuIds:impact.removedMenuIds } }))
      ElMessage.success(t('platform.grantsSaved'))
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
  <PageDialog :model-value="true" :title="[t('platform.featureGrants.title'), name].filter(Boolean).join(' · ')"
    width="min(1040px, 94vw)" align-center append-to-body :before-close="close">
    <ListQueryError :error="failure" retryable @retry="init" />
    <section v-if="draft" class="panel grants">
      <div class="heading-actions">
        <strong>{{ t('platform.packages.bound') }} · {{ packageName(original?.packageId) }}</strong>
        <template v-if="manage">
          <AdaptiveSelect :model-value="draft.packageId || undefined" clearable filterable :disabled="busy"
            :placeholder="t('platform.packages.choose')" :aria-label="t('platform.packages.choose')" @change="apply">
            <el-option v-for="item in packages" :key="item.id" :value="item.id!" :disabled="item.status !== 1" :label="[item.name, item.code].filter(Boolean).join(' · ')" />
          </AdaptiveSelect>
          <el-button :icon="Check" :disabled="busy || !packages.some(item => item.id === draft?.packageId && item.status === 1)" @click="apply(draft.packageId!)">{{ t('platform.packages.apply') }}</el-button>
          <el-button :icon="Remove" :disabled="busy || !draft.packageId" @click="apply()">{{ t('platform.packages.unlink') }}</el-button>
        </template>
      </div>
      <Transition name="form-feedback">
        <el-alert v-if="manage" type="info" :closable="false" :title="t('platform.packages.rules')" />
      </Transition>
      <small>{{ t('platform.commonHint') }}</small>
      <MenuChoices v-model="draft.grantedMenuIds" :menus="menus" :disabled="!manage || busy" />
      <div class="form-grid">
        <label>{{ t('platform.remark') }}<el-input v-model="draft.remark" :disabled="!manage || busy" /></label>
        <label v-if="manage">{{ t('common.reason') }}<el-input v-model="draft.reason" :disabled="busy" /></label>
      </div>
      <Transition name="form-feedback">
        <el-alert v-if="stale" :title="t('wave.stale')" type="warning" :closable="false">
          <el-button :icon="Refresh" :disabled="busy" @click="perform(init,t('wave.reload'))">{{ t('common.refresh') }}</el-button>
        </el-alert>
      </Transition>
    </section>
    <section class="panel">
      <h2>{{ t('platform.grantHistory.title') }}</h2>
      <ListQueryError :error="error" retryable @retry="retry" />
      <AdaptiveTable :data="rows" data-card-below="780">
        <el-table-column :label="t('monitor.createdAt')" min-width="158"><template #default="{row}">{{ dateTime(row.createdAt) }}</template></el-table-column>
        <el-table-column prop="operatorName" :label="t('audit.actor')" />
        <el-table-column :label="t('platform.packages.title')"><template #default="{row}">{{ packageName(row.packageId) }}</template></el-table-column>
        <el-table-column :label="t('platform.granted')"><template #default="{row}">{{ diff(row.afterMenuIds,row.beforeMenuIds) }}</template></el-table-column>
        <el-table-column :label="t('platform.revoked')"><template #default="{row}">{{ diff(row.beforeMenuIds,row.afterMenuIds) }}</template></el-table-column>
        <el-table-column prop="reason" :label="t('common.reason')">
          <template #default="{row}">{{ row.reason?.trim() || '—' }}</template>
        </el-table-column>
        <el-table-column fixed="right" class-name="operation-column" width="78" :show-overflow-tooltip="false" :label="t('common.detail')"><template #default="{row}">
          <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="viewHistory(row.id)" />
        </template></el-table-column>
      </AdaptiveTable>
      <PageDialog v-if="history" append-to-body :model-value="true" :title="t('platform.grantHistory.title')" width="min(640px,94vw)" @close="history = undefined">
        <p>{{ [history.operatorName || history.operatorId, dateTime(history.createdAt)].filter(Boolean).join(' · ') }}</p>
        <p>{{ [packageName(history.packageId), history.reason?.trim()].filter(Boolean).join(' · ') }}</p>
        <h3>{{ t('wave.before') }}</h3><p>{{ diff(history.beforeMenuIds ?? [],[]) }}</p>
        <h3>{{ t('wave.after') }}</h3><p>{{ diff(history.afterMenuIds ?? [],[]) }}</p>
        <template #footer><el-button :icon="Close" @click="history = undefined">{{ t('common.close') }}</el-button></template>
      </PageDialog>
      <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    </section>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="close">{{ t('common.close') }}</el-button>
      <template v-if="manage && draft">
        <el-button :icon="RefreshRight" :disabled="busy || !dirty()" @click="reset(original!)">{{ t('common.reset') }}</el-button>
        <el-button :icon="Check" type="primary" :loading="busy" :disabled="!dirty() || stale" @click="save">{{ t('common.save') }}</el-button>
      </template>
    </template>
  </PageDialog>
</template>
<style scoped>
.panel > h2 { padding:12px var(--panel-inset); font-size:16px }
.grants { padding:var(--panel-inset); display:grid; grid-template-columns:minmax(0,1fr); gap:10px; margin-bottom:12px }
.panel > .pager { padding-inline:var(--panel-inset) }
.grants .el-select { width:min(280px,100%) }
</style>
