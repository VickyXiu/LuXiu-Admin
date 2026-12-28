<script setup lang="ts">
import AccountAvatar from '../../components/AccountAvatar.vue'
import RowStatusSwitch from '../../components/RowStatusSwitch.vue'
import RowDefaultRadio from '../../components/RowDefaultRadio.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { localeState } from '../localization/locale'
import { computed, onMounted, reactive, ref, inject } from 'vue'
import { readStatusDetail } from '../../hooks/useRecordAction'
import { setDictionaryDefault, toggleDictionary } from './dictionaryStatus'
import HistoryDialog from '../collaboration/HistoryDialog.vue'
import EmployeeSessions from './EmployeeSessions.vue'
import EmployeeActions from './EmployeeActions.vue'
import RoleMembers from './RoleMembers.vue'
import RecordExport from '../../components/RecordExport.vue'
import ImportCsvDialog from './ImportCsvDialog.vue'
import FeatureGrants from './FeatureGrants.vue'
import MenuTypeBadge from './MenuTypeBadge.vue'
import RecordDetails from './RecordDetails.vue'
import { routeLocationKey } from 'vue-router'
import { buckets, isBucket } from '../collaboration/model'
import { useActivity } from '../collaboration/activity'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { ElMessage, ElOption } from 'element-plus'
import { ElButton, ElCollapseTransition, ElLoadingDirective as vLoading, ElMessageBox, ElDatePicker, ElTableColumn } from 'element-plus'
import { Check, Close, Lock, Monitor, Plus, RefreshRight, Search, Switch, Upload } from '@element-plus/icons-vue'
import { PageDialog as ElDialog } from '../../components/PageOverlays'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import TableRightToolbar from '../../components/TableRightToolbar.vue'
import RowActions from '../../components/RowActions'
import { expandRows } from './useMenuRows'
import TreeTitle from './TreeTitle.vue'
import AdaptiveTable from '../../components/AdaptiveTable'
import FacetNavigation from '../../components/FacetNavigation.vue'
import TreeExpansionActions from '../../components/TreeExpansionActions.vue'
import { branchKeys, filterBranches, toggleBranch, useTreeExpansion, type FacetNode } from '../../components/facetTree'
import ClearableInput from '../../components/ClearableInput.vue'
import TemporaryPasswordPanel from '../../components/TemporaryPasswordPanel.vue'
import SysDict from '../../components/SysDict.vue'
import { confirmFormClose } from '../../hooks/useUnsavedForm'
import { useTableTools } from '../../hooks/useTableTools'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { usePageGuard, pageStateKey } from '../../hooks/workspaceState'
import { collectPaginatedItems, request, type Row } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import RecordEditor from './RecordEditor.vue'
import ChangeRecord from './ChangeRecord.vue'
import { employeeAvatar, flatten, builtin, dictionaries, isEnumDictionary, labelKey, menuHierarchy, payload, platformTenant, resources, writable, type Resource } from './resources'
import { useRequestError } from '../../hooks/useRequestError'
import { menuTitle } from '../../layout/contextMenu'

const showRequestError = useRequestError()

const props = defineProps<{ resource: Resource; dictionary?: Row }>()
const resource = props.resource
const session = useSessionStore()
const config = resources[resource]
const members = ref<Row>()
const platform = !!session.tenant?.isPlatform
const locksOpen = ref(false)
const sessionsOpen = ref(false)
const canListSessions = computed(() => resource === 'users' && session.allowed('user.sessions') &&
  session.current?.sessionAdmin === 'BOTH')
const assigning = ref<Row>()
const userAction = (code:string) => resource === 'users' && (session.allowed('user.manage') || session.allowed('user.'+code))
const userDetails = ['view','assign','reset_password','unlock'].some(userAction)
const showDeptTree = resource === 'users' && userDetails
const exportable = resource === 'dict-items' ? session.allowed('dict.view') || session.allowed('dict.manage')
  : ['roles','users','positions','tenants','orgs','tenant-packages'].includes(resource) && session.allowed(config.manage.replace(/manage$/, 'view'))
const locked = (row: Row) => row.lockedUntil && Date.parse(row.lockedUntil) > Date.now()
const path = '/' + resource
const cols = [...config.columns.split(' '), 'updatedAt']
const secondary: Record<string, string> = { realName: 'account', orgName: 'posName' }
function columnLabel(key: string) {
  if (key === 'isDefault') return t('dictionary.default')
  if (key === 'posNames') return t('table.positions')
  return secondary[key] ? t(labelKey(key)) + ' / ' + t(labelKey(secondary[key])) : t(labelKey(key))
}
const tools = useTableTools(null, path, Object.fromEntries(cols.slice(1).map(key => [key, labelKey(key)])))
const compactLabels = localeState.code.startsWith('zh')
const fixedWidths: Record<string, number> = {
  updatedAt: resource === 'users' ? 154 : 158, expireTime: 158,
  status: compactLabels ? 74 : 104, gender: compactLabels ? 70 : 104,
  employeeStatus: compactLabels ? 88 : 128, scope: compactLabels ? 74 : 108,
  menuType: compactLabels ? 96 : 144, ownerScope: compactLabels ? 86 : 108,
  sortNo: 60, orderNo: 60, isDefault: compactLabels ? 68 : 86, menuIds: 114,
}
const flexibleWidths: Record<string, number> = {
  name: resource === 'orgs' ? 198 : 135, title: 208, code: resource === 'menus' ? 150 : 110, email: 112, phone: 100, orgType: 74, leaderName: 112,
  realName: 142, jobNum: compactLabels ? 100 : 120, orgName: compactLabels ? 138 : 210, posNames: 100, permissionCode: 210, routePath: 150,
}
const columns = computed(() => [cols[0], ...tools.visibleIds])
const statusCode = resource === 'tenants' ? 'tenant_status' : 'common_status'
const searches = inject(pageStateKey, null)?.searches
const searchKey = props.dictionary ? path + '/' + props.dictionary.id : path
if (searches) searches[searchKey] ??= { filters: {}, size: session.pagination.defaultSize, page: 1 }
const savedSearch = searches?.[searchKey]
const filters = reactive<Row>(savedSearch?.filters ?? {})
const activity = useActivity()
const route = inject(routeLocationKey, null)
if (resource === 'tenants') {
  const bucket = route?.query.expiryBucket
  if (isBucket(bucket) && !Object.hasOwn(filters, 'expiryBucket')) filters.expiryBucket = bucket
}
const tree = resource === 'orgs' || resource === 'menus'
async function readTree(signal: AbortSignal) {
  if (resource === 'orgs') return request<Row[]>('/orgs/tree', { signal })
  const all = await collectPaginatedItems<Row>((page,pageSize) => request('/menus', { signal, query:{ page,pageSize } }),
    undefined, session.pagination.maxSize)
  return menuHierarchy(all)
}
const applied = ref<Row>({ ...filters })
const { rows, total, page, size, load, changeSize, error, retry, retryable, loading, emptyText } =
  usePaginatedQuery(null, () => path, () => ({ ...applied.value, dictTypeId: props.dictionary?.id }), savedSearch,
    tree ? { readTree } : undefined)
const treeSearch = computed(() => applied.value.keyword?.trim().toLowerCase() || '')
const treeQuery = computed(() => [treeSearch.value, applied.value.status, applied.value.orgType].filter(Boolean).join('|'))
const filtered = computed(() => tree && treeQuery.value
  ? filterBranches<Row & { children?: Row[] }>(rows.value, node =>
      (!applied.value.status || node.status === applied.value.status) &&
      (!applied.value.orgType || String(node.orgType) === applied.value.orgType) &&
      [node.name, node.code, node.title, node.permissionCode, node.routePath, menuTitle(node as Row)].some(value => value?.toLowerCase().includes(treeSearch.value)), resource === 'menus' && !applied.value.status)
  : rows.value)
const branches = computed(() => tree ? branchKeys<Row & { children?: Row[] }>(filtered.value, node => node.id) : [])
const { active } = useTreeExpansion(treeQuery, branches)
const visible = computed(() => tree ? expandRows(filtered.value, active.value) : rows.value)
function search() {
  applied.value = { ...filters }
  if (!tree) void load(1)
}
const departments = ref<FacetNode[]>([])
const userOptions = ref<Record<string,Row[]>>({})
const renewal = ref<Row>()
const expiry = ref('')
const editor = ref<{ target?: Row; parentId?: string }>()
const history = ref<Row>()
const grantTenant = ref<Row>()
const detailId = ref('')
const hasDetails = ['tenants','tenant-packages','roles'].includes(resource)
const importing = ref(false)
const credential = ref<Row | null>(null)
const pending = ref(false)
const canWrite = (row?: Row) => writable(session, resource, row, props.dictionary)
const changed = () => !!renewal.value && expiry.value !== renewal.value.expireTime
usePageGuard(changed, () => pending.value)
async function cancelRenewal() {
  if (await confirmFormClose(changed(), pending.value)) renewal.value = undefined
}
async function renew() {
  const row = renewal.value
  if (!row || !expiry.value || pending.value || !canWrite(row) || platformTenant(row)) return
  pending.value = true
  try {
    await request('/tenants/' + row.id + '/expire-time', { method: 'PUT', body: { expireTime: expiry.value, version: row.version } })
    renewal.value = undefined
    await refresh()
  } catch (e) { showRequestError(e) }
  finally { pending.value = false }
}
const title = computed(() => props.dictionary ? props.dictionary.name + ' · ' + props.dictionary.code : t(config.title))
const label = (row: Row) => row.name || row.realName || row.label || row.title
const isRoot = (row: Row) => resource === 'orgs' && (!row.parentId || row.parentId === '0')
const protectedRow = (row: Row) => isRoot(row) || (resource === 'tenants' && platformTenant(row)) ||
  (resource === 'users' && (session.current?.userId === row.id || row.accountType !== 777)) || (resource === 'menus' && builtin(row))

function reset() {
  for (const key in filters) delete filters[key]
  search()
}
async function refresh() {
  if (resource === 'tenants') activity.changed()
  await load()
  try {
    if (resource === 'dict-items' || resource === 'dict-types') await session.reloadDictionaries()
    if (resource === 'menus') await session.refresh()
  } catch (e) { showRequestError(e) }
}
async function saved(row: Row, account?: string) {
  if (tree && row.parentId) active.value.add(row.parentId)
  editor.value = undefined
  if (row.initialPassword || row.delivery === 'EMAIL_PENDING' || row.delivery === 'EMAIL_FAILED') credential.value = { username: account, delivery:row.delivery, temporaryExpiresAt:row.temporaryUntil, tenantCode: resource === 'tenants' ? row.code : session.tenant?.code, temporaryPassword: row.initialPassword }
  await refresh()
}
const selected = ref<Row[]>([])
const move = ref<{org?:Row;ids:string[]}>()
const target = ref('')
const targets = computed(() => (move.value?.org ? flatten(rows.value,move.value.org.id) : flatten(departments.value))
  .filter(item => item.status !== 2))
function beginMove(org?:Row) {
  if (pending.value || !canWrite() || (org && isRoot(org))) return
  target.value = ''
  move.value = { org, ids:selected.value.filter(item => !protectedRow(item)).map(item => item.id) }
}
async function transfer() {
  if (pending.value || !move.value || !targets.value.some(row => row.id === target.value)) return
  const {org,ids} = move.value
  if (!org && !ids.length) return
  pending.value = true
  try {
    await request(org ? '/orgs/' + org.id + '/merge' : '/users/transfer', {method:'POST',
      body:{targetOrgId:target.value,...(org ? {version:org.version} : {userIds:ids})}})
    move.value = undefined
    selected.value = []
    await refresh()
  } catch (e) { showRequestError(e) }
  finally { pending.value = false }
}
const protectedStatus = (row: Row) => !row.id || protectedRow(row) ||
  (resource === 'users' && row.isAdmin) || (resource === 'dict-types' && builtin(row))

async function updateStatus(row: Row, url: string) {
  if (resource === 'dict-items' || resource === 'dict-types') return toggleDictionary(session, row, props.dictionary)
  const status = row.status === 1 ? 2 : 1
  if (resource === 'menus') {
    // 菜单列表的标题可能已翻译，整条更新必须取原始记录并保留列表版本。
    const detail = await readStatusDetail(url, row)
    if (!canWrite(detail) || protectedStatus(detail)) {
      throw new Error(t('workspace.denied'))
    }
    await request(url, { method:'PUT', body:payload('menus', { ...detail, status }, row) })
  } else await request(url + '/status', { method:'PUT', body:{ status, version:row.version } })
}

function canSetDefault(row: Row) {
  return resource === 'dict-items' && !!props.dictionary?.id && !!row.id && row.status === 1 &&
    !pending.value && !loading.value && canWrite(row)
}
async function act(row: Row, action: 'resetAdmin' | 'sync' | 'delete' | 'status' | 'default' | 'reset' | 'unlock') {
  const allowed = action === 'reset' ? userAction('reset_password') : action === 'unlock' ? userAction('unlock') : canWrite(row)
  if (action === 'status' && protectedStatus(row)) return
  if (action === 'default' && (!canSetDefault(row) || row.isDefault)) return
  if (!allowed || protectedRow(row) || (action === 'unlock' && !locked(row)) || pending.value) return
  const epoch = session.epoch
  const prompt = action === 'sync' ? 'wave.syncWarn' : action === 'resetAdmin' ? 'wave.confirmAdmin' : action === 'unlock' ? 'entry.unlockUser' : action === 'delete' ? 'common.confirmDelete' : action === 'reset' ? 'platform.users.reset' : 'space.toggle'
  pending.value = true
  try {
    const removing = action === 'delete' || (action === 'status' && row.status === 1)
    const hint = resource === 'positions' ? 'wave.positionHint' : resource === 'dict-items' ? 'wave.referenced' : ''
    const message = action === 'default' ? t('storage.setDefault') + ' · ' + label(row)
      : t(prompt, { name: label(row), action: t(row.status === 1 ? 'common.disable' : 'common.enable') })
    await ElMessageBox.confirm(removing && hint ? t(hint) + ' ' + message : message,
      t('form.confirm'), { confirmButtonText: t('form.confirm'), cancelButtonText: t('common.cancel'), type: 'warning' })
    if (session.epoch !== epoch) return
    const url = path + '/' + row.id
    if (action === 'resetAdmin') {
      const result = await request(url + '/reset-admin-password', {method:'POST'})
      credential.value = { username: result.account, tenantCode: row.code, temporaryPassword: result.temporaryPassword }
    }
    if (action === 'sync' && session.allowed('platform.tenants.manage')) {
      const result = await request(url + '/sync', {method:'POST',body:{version:row.version}})
      ElMessage.success(t('wave.synced',{count:result.updatedCount}))
    }
    if (action === 'unlock') await request(url + '/unlock', { method:'POST' })
    if (action === 'delete') await request(url, { method: 'DELETE' })
    if (action === 'status' || action === 'default') {
      if (action === 'status') await updateStatus(row, url)
      else {
        if (!props.dictionary) return
        await setDictionaryDefault(session, row, props.dictionary)
      }
      if (session.epoch !== epoch) return
      ElMessage.success(t('common.saved'))
    }
    if (action === 'reset') {
      const result = await request(url + '/reset-password', { method: 'POST', body: {} })
      credential.value = { username: row.account, delivery:result.delivery, temporaryExpiresAt:result.temporaryUntil, tenantCode: session.tenant?.code, temporaryPassword: result.temporaryPassword }
    }
    await refresh()
  } catch (e) { showRequestError(e) }
  finally { pending.value = false }
}
onMounted(async () => {
  const id = route?.query.detail
  if ((hasDetails || userDetails) && typeof id === 'string' && /^\d+$/.test(id)) detailId.value = id
  else if (route?.query.action === 'new' && ['tenants','roles'].includes(resource) && canWrite()) editor.value = {}
  void load()
  if (userDetails) {
    for (const [field,endpoint] of [['posId','positions'],['roleId','roles']]) {
      void request<Row[]>('/' + endpoint + '/options').then(items => { userOptions.value[field] = items })
        .catch(showRequestError)
    }
    if (!showDeptTree) return
    try { departments.value = await request<FacetNode[]>('/orgs/tree') }
    catch (e) { showRequestError(e) }
  }
})
</script>

<template>
  <header class="page-heading" :class="{'accounts-heading':resource==='users'}">
    <h1>{{ title }}<span v-if="isEnumDictionary(dictionary)" class="token enum-badge">{{ t('dictionary.enumReadOnly') }}</span></h1>
    <div class="heading-actions">
      <el-button v-if="canWrite()" type="primary" :icon="Plus" :disabled="pending" @click="editor = {}">
        {{ t(dictionary ? 'dictionary.addItem' : 'common.add') }}
      </el-button>
      <el-button :icon="Lock" v-if="userAction('unlock')" @click="locksOpen=true">{{ t('wave.lockHistory') }}</el-button>
      <el-button :icon="Monitor" v-if="canListSessions" @click="sessionsOpen = true">{{ t('accounts.sessions') }}</el-button>
      <el-button :icon="Switch" v-if="resource === 'users' && canWrite()" :disabled="!selected.length || loading" @click="beginMove()">{{ t('wave.transfer') }}</el-button>
      <el-button :icon="Upload" v-if="canWrite() && (resource === 'users' || resource === 'orgs')" @click="importing = true">{{ t('settings.import') }}</el-button>
      <RecordExport v-if="exportable" :path="'/exports/' + resource" :name="resource" :filters="dictionary ? {...applied,dictTypeId:dictionary.id} : applied" :disabled="loading" />
      <TreeExpansionActions v-if="tree" v-model="active" :branches="branches" :disabled="loading" />
      <TableRightToolbar :tools="tools" :loading="loading" @refresh="load()" />
    </div>
  </header>
  <div :class="{ 'facet-layout': showDeptTree }">
    <FacetNavigation v-if="showDeptTree" :nodes="departments" :title="t('facet.dept')" :placeholder="t('facet.findDepartment')"
      :all="t('facet.allDepartments')" :model-value="filters.orgId || ''" @choose="filters.orgId = $event || undefined; search()" />
    <div class="facet-content">
      <el-collapse-transition>
        <form v-show="tools.showFilters" :aria-hidden="!tools.showFilters" class="toolbar" @submit.prevent="search">
          <ClearableInput v-model="filters.keyword" :prefix-icon="Search" :placeholder="t('space.search')" :aria-label="t('space.search')" />
          <SysDict v-model="filters.status" :code="statusCode" numeric mode="select" clearable
            :aria-label="t('common.status')" :placeholder="t('records.allStatus')" />
          <SysDict v-if="resource === 'orgs'" v-model="filters.orgType" code="org_type" mode="select" clearable
            :aria-label="t('space.orgType')" :placeholder="t('space.orgType')" @change="search" />
          <template v-if="resource === 'users'">
            <AdaptiveSelect v-for="(items,key) in userOptions" :key="key" v-model="filters[key]" filterable clearable
              :aria-label="t(key === 'posId' ? 'space.posId' : 'space.roleId')" :placeholder="t(key === 'posId' ? 'space.posId' : 'space.roleId')">
              <el-option v-for="item in items" :key="item.id" :value="item.id" :label="item.name" />
            </AdaptiveSelect>
            <SysDict v-model="filters.employeeStatus" code="employee_status" mode="select" clearable :aria-label="t('space.employeeStatus')" :placeholder="t('space.employeeStatus')" />
          </template>
          <AdaptiveSelect v-if="resource === 'tenants'" v-model="filters.expiryBucket" clearable
            :aria-label="t('workbench.expiry')" :placeholder="t('workbench.expiry')" @change="search">
            <el-option v-for="key in buckets" :key="key" :value="key" :label="t('expiry.' + key)" />
          </AdaptiveSelect>
          <div class="inline-actions filter-actions">
            <el-button :icon="Search" type="primary" native-type="submit">{{ t('common.search') }}</el-button>
            <el-button :icon="RefreshRight" @click="reset">{{ t('common.reset') }}</el-button>
          </div>
        </form>
      </el-collapse-transition>
      <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
      <section class="panel">
        <AdaptiveTable v-loading="loading" :data="visible" @selection-change="selected = $event" row-key="id" :empty-text="emptyText" data-card-below="780">
          <el-table-column v-if="resource === 'users' && canWrite()" type="selection" :selectable="(row:Row) => !protectedRow(row)" width="44" />
          <el-table-column v-for="key in columns" :key="key" :prop="key" :label="columnLabel(key)"
            :show-overflow-tooltip="key !== 'status' && key !== 'isDefault'" :align="key === 'isDefault' ? 'center' : undefined"
            :width="fixedWidths[key]" :min-width="flexibleWidths[key] ?? 96"
            :class-name="['code','routePath','permissionCode','email','host'].includes(key) ? 'mono' : ''">
            <template #header><span :title="columnLabel(key)">{{ columnLabel(key) }}</span></template>
            <template #default="{ row }">
              <TreeTitle v-if="tree && (key === 'name' || key === 'title')" :depth="row.depth"
                :title="resource === 'menus' ? menuTitle(row) : row.name" :kind="resource === 'orgs' ? 'ORG' : row.menuType"
                :icon="row.icon" :root="isRoot(row)" :branch="row.branch" :expanded="active.has(row.id)"
                @toggle="toggleBranch(active, row.id)" />
              <template v-else-if="key === 'menuIds'">{{ row.menuIds?.length ?? 0 }}</template>
              <RowDefaultRadio v-else-if="key === 'isDefault'" :selected="row.isDefault === true" :name="label(row)"
                :disabled="!canSetDefault(row)" @select="act(row, 'default')" />
              <RowStatusSwitch v-else-if="key === 'status' && [1,2].includes(row.status)" :value="row.status" :dictionary="statusCode"
                :name="label(row)" :writable="canWrite(row)" :disabled="pending || loading || protectedStatus(row)"
                :hint="isRoot(row) ? t('error.ORG_ROOT_PROTECTED') : undefined" :toggle="() => act(row, 'status')" />
              <SysDict v-else-if="dictionaries[key]" :code="key === 'status' ? statusCode : dictionaries[key]" :model-value="row[key]" />
              <div v-else-if="key === 'realName' && resource === 'users'" class="employee-name">
                <AccountAvatar class="employee-avatar" :name="row.realName || row.account" :url="employeeAvatar(row,session.allowed('user.view'))" unified />
                <div>{{ row.realName || '—' }}<small class="secondary">{{ row.account || '—' }}</small>
                  <small v-if="locked(row)" class="status" data-state="DISABLED">{{ t('entry.lockedUntil', { time:dateTime(row.lockedUntil) }) }}</small>
                </div>
              </div>
              <template v-else-if="secondary[key]">
                {{ row[key] || '—' }}
                <small class="secondary">{{ row[secondary[key]] || '—' }}</small>
              </template>
              <template v-else-if="key === 'label'">
                <SysDict :code="dictionary?.code" :model-value="row.value" :options="[{ ...row, value: row.value, label: row.label }]" />
              </template>
              <template v-else-if="['updatedAt','expireTime'].includes(key)">{{ dateTime(row[key]) }}</template>
              <MenuTypeBadge v-else-if="key === 'menuType' && row.menuType" :type="row.menuType" />
              <template v-else-if="['ownerScope','scope'].includes(key)"><span v-if="row[key]" class="table-badge" :data-tone="row[key]">{{ t('space.' + row[key], {}, row[key]) }}</span><template v-else>—</template></template>
              <template v-else-if="key === 'posNames'">{{ row.posNames?.join(' / ') || row.posName || '—' }}</template>
              <template v-else>{{ row[key] === '' ? '—' : row[key] ?? '—' }}</template>
            </template>
          </el-table-column>
          <el-table-column fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')"
            :width="canWrite() || hasDetails || userDetails || resource === 'users' ? 120 : 78">
            <template #default="{ row }">
              <RowActions>
                <template v-if="row.id && canWrite(row)">
                  <TableActionIcon action="edit" :label="t('common.edit')" :disabled="pending || (resource === 'users' && protectedRow(row))" @click="editor = { target: row }" />
                  <TableActionIcon action="add" :label="t('menus.addChild')" v-if="resource === 'menus' && ['ROUTE','GROUP'].includes(row.menuType)" :disabled="pending" @click="editor = { parentId: row.id }" />
                  <TableActionIcon action="add" :label="t('departments.addChild')" v-if="resource === 'orgs'" :disabled="pending" @click="editor = { parentId: row.id }" />
                </template>
                <TableActionIcon action="grant" :label="t('platform.featureGrants.title')" v-if="resource === 'tenants' && !platformTenant(row)" @click="grantTenant = row" />
                <TableActionIcon :action="resource === 'roles' ? 'grant' : 'detail'" :label="t(resource === 'roles' ? 'roles.permissions' : 'common.detail')" v-if="hasDetails || userDetails" @click="detailId = row.id" />
                <TableActionIcon action="history" :label="t('space.changes')" @click="history = row" />
                <TableActionIcon action="assign" :label="t('roles.users.assign')" v-if="resource === 'roles' && session.allowed('role.view')" @click="members = row" />
                <TableActionIcon action="unlock" :label="t('accounts.unlock')" v-if="userAction('unlock') && locked(row)" :disabled="pending || protectedRow(row)" @click="act(row,'unlock')" />
                <TableActionIcon action="keys" :label="t('space.reset')" v-if="row.id && userAction('reset_password')" :disabled="pending || protectedRow(row)" @click="act(row, 'reset')" />
                <TableActionIcon action="assign" :label="t('space.roleIds')" v-if="row.id && userAction('assign')" :disabled="pending || protectedRow(row) || !!assigning" @click="assigning = row" />
                <template v-if="row.id && canWrite(row)">
                  <TableActionIcon action="merge" :label="t('wave.merge')" v-if="resource === 'orgs' && !isRoot(row)" :disabled="pending || row.status === 2" @click="beginMove(row)" />
                  <TableActionIcon action="keys" :label="t('wave.resetAdmin')" v-if="resource === 'tenants' && !platformTenant(row)" :disabled="pending" @click="act(row,'resetAdmin')" />
                  <TableActionIcon action="sync" :label="t('wave.sync')" v-if="resource === 'tenant-packages' && session.allowed('platform.tenants.manage')" :disabled="pending || row.status !== 1" @click="act(row,'sync')" />
                  <TableActionIcon action="renew" :label="t('space.renew')" v-if="resource === 'tenants'" :disabled="pending || protectedRow(row)" @click="renewal = row; expiry = row.expireTime" />
                  <TableActionIcon action="delete" :label="t('common.delete')" :hint="isRoot(row) ? t('departments.rootProtected') : undefined" :disabled="pending || protectedRow(row)" @click="act(row, 'delete')" />
                </template>
              </RowActions>
            </template>
          </el-table-column>
        </AdaptiveTable>
      </section>
      <ListPagination v-if="!tree" :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    </div>
  </div>
  <el-dialog :model-value="!!renewal" :title="t('space.renew') + ' · ' + (renewal?.name || '')" width="min(440px,94vw)"
    :before-close="cancelRenewal">
    <el-date-picker v-model="expiry" type="datetime" :aria-label="t('space.expireTime')" />
    <template #footer>
      <el-button :icon="Close" :disabled="pending" @click="cancelRenewal">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Check" type="primary" :disabled="!expiry" :loading="pending" @click="renew">{{ t('common.save') }}</el-button>
    </template>
  </el-dialog>
  <el-dialog v-if="move" :model-value="true" :title="t(move.org ? 'wave.merge' : 'wave.transfer')" width="min(460px,94vw)" :before-close="() => { if (!pending) move = undefined }">
    <p>{{ move.org ? move.org.name + ' · ' + t('wave.mergeWarn') : t('wave.selected',{count:move.ids.length}) }}</p>
    <AdaptiveSelect v-model="target" filterable :disabled="pending" :placeholder="t('wave.target')" :aria-label="t('wave.target')">
      <el-option v-for="org in targets" :key="org.id" :value="org.id" :label="org.name + (org.code ? ' · ' + org.code : '')" />
    </AdaptiveSelect>
    <template #footer>
      <el-button :icon="Close" :disabled="pending" @click="move = undefined">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Check" type="primary" :loading="pending" :disabled="!target" @click="transfer">{{ t('form.confirm') }}</el-button>
    </template>
  </el-dialog>
  <EmployeeSessions v-if="sessionsOpen && canListSessions" :org-id="applied.orgId" :keyword="applied.keyword" @changed="refresh" @close="sessionsOpen = false" />
  <EmployeeActions v-if="assigning" assign-only :row="assigning" @changed="refresh" @close="assigning = undefined" />
  <RoleMembers v-if="members" :role="members" @close="members = undefined" @changed="refresh" />
  <HistoryDialog v-if="locksOpen" locks @close="locksOpen=false" />
  <FeatureGrants v-if="grantTenant" :id="grantTenant.id" :name="grantTenant.name || grantTenant.id" @saved="refresh" @close="grantTenant = undefined" />
  <RecordDetails v-if="detailId" :resource="resource" :id="detailId" @changed="refresh" @close="detailId = ''" />
  <RecordEditor v-if="editor" v-bind="editor" @avatar-changed="refresh" :resource="resource" :dictionary="dictionary" @saved="saved" @close="editor = undefined" />
  <el-dialog :model-value="!!history" :title="history && label(history)" width="min(540px,94vw)" @close="history = undefined">
    <ChangeRecord v-if="history" :row="history" />
    <template #footer><el-button :icon="Close" @click="history = undefined">{{ t('common.close') }}</el-button></template>
  </el-dialog>
  <ImportCsvDialog v-if="importing && canWrite() && (resource === 'users' || resource === 'orgs')" :kind="resource" @close="importing = false" @saved="refresh" />
  <TemporaryPasswordPanel :platform="platform && resource === 'users'" :credential="credential" @close="credential = null" />
</template>

<style scoped>
.enum-badge { vertical-align: middle; margin: 0; margin-inline-start: 8px; font-weight: 600; letter-spacing: normal; white-space: nowrap; }
.secondary { display:block; color:var(--muted); overflow-wrap:anywhere }
.page-heading h1 { overflow-wrap:anywhere; min-width:0; font-size:21px }
</style>
<style scoped>
@media(min-width: 721px) {
  .accounts-heading .heading-actions { gap:6px }
  .accounts-heading .heading-actions :deep(.el-button) { padding-inline:9px }
}
@media(max-width:720px) {
  .accounts-heading .heading-actions { gap:5px }
  .accounts-heading .heading-actions :deep(.el-button) { padding-inline:6px; font-size:12px; min-height:36px }
  .toolbar > .filter-actions { grid-column:1/-1; justify-content:flex-end }
  .toolbar > .filter-actions .el-button { flex: 1 0 auto; margin:0 }
}
.employee-name { display:flex; gap:7px; align-items:center }
.employee-name > div { min-width:0; overflow:hidden; text-overflow:ellipsis }
</style>
