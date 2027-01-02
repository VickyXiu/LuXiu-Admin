<script setup lang="ts">
import BooleanTag from '../../../components/BooleanTag.vue'
import { Tag as TTag, Button as TButton, DatePicker as TDatePicker, Option as TOption, MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { vNativeField } from '../../../components/nativeField'
import FilterToolbar from '../../../components/FilterToolbar.vue'
import AccountAvatar from '../../../components/AccountAvatar.vue'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import RowDefaultRadio from '../../../components/RowDefaultRadio.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { localeState } from '../../configuration/composables/localeStore'
import { computed, onMounted, reactive, ref, inject } from 'vue'
import { readStatusDetail } from '../../../hooks/useRecordAction'
import { settingSource, useOverrides } from '../../configuration/composables/useOverrides'
import { setDictionaryDefault, toggleDictionary } from '../../configuration/api/dictionaryStatus'
import HistoryDialog from '../../collaboration/components/HistoryDialog.vue'
import EmployeeSessions from '../components/EmployeeSessions.vue'
import EmployeeActions from '../components/EmployeeActions.vue'
import RoleMembers from '../components/RoleMembers.vue'
import RecordExport from '../../../components/RecordExport.vue'
import ImportCsvDialog from '../components/ImportCsvDialog.vue'
import FeatureGrants from '../../tenancy/components/FeatureGrants.vue'
import MenuTypeBadge from '../../configuration/components/MenuTypeBadge.vue'
import RecordDetails from '../components/RecordDetails.vue'
import { routeLocationKey } from 'vue-router'
import { isBucket } from '../../collaboration/model/collaboration'
import { useActivity } from '../../collaboration/composables/useActivity'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { CheckIcon as Check, CloseIcon as Close, LockOnIcon as Lock, DesktopIcon as Monitor, AddIcon as Plus, RefreshIcon as RefreshRight, SearchIcon as Search, SwapIcon as Switch, UploadIcon as Upload } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import TableRightToolbar from '../../../components/TableRightToolbar.vue'
import RowActions from '../../../components/RowActions'
import { expandRows } from '../../configuration/model/menuRows'
import TreeTitle from '../components/TreeTitle.vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import FacetNavigation, { type FacetNode } from '../../../components/FacetNavigation.vue'
import TreeExpansionActions from '../../../components/TreeExpansionActions.vue'
import { branchKeys, filterBranches, toggleBranch, useTreeExpansion } from '../../../components/treeExpansion'
import ClearableInput from '../../../components/ClearableInput.vue'
import TemporaryPasswordPanel from '../../../components/TemporaryPasswordPanel.vue'
import SysDict from '../../../components/SysDict.vue'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { useTableTools } from '../../../hooks/useTableTools'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { usePageGuard, pageStateKey } from '../../../hooks/workspaceState'
import { collectPaginatedItems, request, type Row } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { binaryOptions, dictionaryChoices, t } from '../../configuration/composables/messageStore'
import RecordEditor from '../components/RecordEditor.vue'
import ChangeRecord from '../../operations/components/ChangeRecord.vue'
import { employeeAvatar, flatten, builtin, dictionaries, isEnumDictionary, labelKey, menuHierarchy, payload, resources, writable, type Resource } from '../model/resources'
import { useRequestError } from '../../../hooks/useRequestError'
import { menuTitle } from '../../../layout/contextMenu'

const showRequestError = useRequestError()

const props = defineProps<{ resource: Resource; dictionary?: Row }>()
const resource = props.resource
const session = useSessionStore()
const config = resources[resource]
const members = ref<Row>()
const platform = session.isSystem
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
const tools = useTableTools(path, Object.fromEntries(cols.slice(1).map(key => [
  key, key === 'readOnly' ? { labelKey: labelKey(key), initialAfter: 'ownerScope' } : labelKey(key),
] as const)))
const labelWidth = (zh: number, other: number) => localeState.code.startsWith('zh') ? zh : other
const enumItem = (row: Row) => isEnumDictionary(props.dictionary) || isEnumDictionary(row)
const fixedWidths = computed<Record<string, number>>(() => ({
  ...(resource === 'orgs' && { name: 360 }),
  ...(resource === 'users' && { orgName: 212 }),
  updatedAt: resource === 'users' ? 154 : 158, expireTime: 158,
  // 按宽松密度预留标签内边距和表格留白，普通短标签不拆行。
  status: labelWidth(96, 128), gender: labelWidth(84, 112),
  employeeStatus: labelWidth(116, 160), superAdminOnly: labelWidth(96, 204),
  menuType: labelWidth(96, 144), ownerScope: labelWidth(120, 156),
  readOnly: labelWidth(80, 100), sysFlag: 100, isTenant: labelWidth(96, 140),
  sortNo: 60, orderNo: 60, isDefault: labelWidth(68, 86), menuIds: 114,
}))
const flexibleWidths = computed<Record<string, number>>(() => ({
  name: resource === 'tenants' ? 192 : 136, title: 208, code: resource === 'menus' ? 150 : 110, email: 112, phone: 100, orgType: 74, leaderName: 112,
  realName: 142, jobNum: labelWidth(100, 120), posNames: 100, permissionCode: 210, routePath: 150,
}))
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
  const all = await collectPaginatedItems<Row>((page,pageSize) => request('/menus', { signal, query:{ page,pageSize,superAdminOnly: applied.value.superAdminOnly } }),
    undefined, session.pagination.maxSize)
  return menuHierarchy(all)
}
const applied = ref<Row>({ ...filters })
const { rows, total, page, size, load, changeSize, error, retry, retryable, loading, emptyText } =
  usePaginatedQuery(() => path, () => ({ ...applied.value, dictTypeId: props.dictionary?.id }), savedSearch,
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
  const changedDomain = resource === 'menus' && applied.value.superAdminOnly !== filters.superAdminOnly
  applied.value = { ...filters }
  if (!tree || changedDomain) void load(1)
}
const departments = ref<FacetNode[]>([])
const userOptions = ref<Record<string,Row[]>>({})
const renewal = ref<Row>()
const expiry = ref<string | Date>()
const editor = ref<{ target?: Row; parentId?: string }>()
const history = ref<Row>()
const grantTenant = ref<Row>()
const detailId = ref('')
const hasDetails = ['tenants','tenant-packages','roles'].includes(resource)
const importing = ref(false)
const credential = ref<Row | null>(null)
const pending = ref(false)
const editorBusy = computed(() => pending.value || !!editor.value || !!grantTenant.value)
const { canReset, restore } = useOverrides(pending)
const canWrite = (row?: Row) => writable(session, resource, row, props.dictionary)
const changed = () => !!renewal.value && expiry.value !== renewal.value.expireTime
usePageGuard(changed, () => pending.value)
async function cancelRenewal() {
  if (await confirmFormClose(changed(), pending.value)) renewal.value = undefined
}
async function renew() {
  const row = renewal.value
  if (!row || !expiry.value || pending.value || !canWrite(row)) return
  pending.value = true
  try {
    await request('/tenants/' + row.id + '/expire-time', { method: 'PUT', body: { expireTime: expiry.value, version: row.version } })
    renewal.value = undefined
    await refresh()
  } catch (e) { showRequestError(e) }
  finally { pending.value = false }
}
const title = computed(() => props.dictionary ? props.dictionary.name + ' · ' + props.dictionary.code : t(config.title))
const label = (row: Row) => row.name?.trim() || row.realName?.trim() || row.label?.trim() || row.title?.trim() || '—'
const isRoot = (row: Row) => resource === 'orgs' && (!row.parentId || row.parentId === '0')
const protectedRow = (row: Row) => isRoot(row) ||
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
    await confirmAction(removing && hint ? t(hint) + ' ' + message : message,
      t('form.confirm'), t('form.confirm'))
    if (session.epoch !== epoch) return
    const url = path + '/' + row.id
    if (action === 'resetAdmin') {
      const result = await request(url + '/reset-admin-password', {method:'POST'})
      credential.value = { username: result.account, tenantCode: row.code, temporaryPassword: result.temporaryPassword }
    }
    if (action === 'sync' && session.allowed('system.tenants.manage')) {
      const result = await request(url + '/sync', {method:'POST',body:{version:row.version}})
      MessagePlugin.success(t('wave.synced',{count:result.updatedCount}))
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
      MessagePlugin.success(t('common.saved'))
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
    <h1 class="tag-line"><span>{{ title }}</span><t-tag variant="light-outline" v-if="isEnumDictionary(dictionary)" data-tone="info" theme="primary">{{ t('dictionary.enumReadOnly') }}</t-tag></h1>
    <div class="heading-actions">
      <t-button theme="primary" v-if="canWrite()" :disabled="editorBusy" @click="editor = {}"><template #icon><Plus /></template>
        {{ t(dictionary ? 'dictionary.addItem' : 'common.add') }}
      </t-button>
      <t-button theme="default" variant="outline" v-if="userAction('unlock')" @click="locksOpen=true"><template #icon><Lock /></template>{{ t('wave.lockHistory') }}</t-button>
      <t-button theme="default" variant="outline" v-if="canListSessions" @click="sessionsOpen = true"><template #icon><Monitor /></template>{{ t('accounts.sessions') }}</t-button>
      <t-button theme="default" variant="outline" v-if="resource === 'users' && canWrite()" :disabled="!selected.length || loading" @click="beginMove()"><template #icon><Switch /></template>{{ t('wave.transfer') }}</t-button>
      <t-button theme="default" variant="outline" v-if="canWrite() && (resource === 'users' || resource === 'orgs')" @click="importing = true"><template #icon><Upload /></template>{{ t('settings.import') }}</t-button>
      <RecordExport v-if="exportable" :path="'/exports/' + resource" :name="resource" :filters="dictionary ? {...applied,dictTypeId:dictionary.id} : applied" :disabled="loading" />
      <TreeExpansionActions v-if="tree" v-model="active" :branches="branches" :disabled="loading" />
      <TableRightToolbar :tools="tools" :loading="loading" @refresh="load()" />
    </div>
  </header>
  <div :class="showDeptTree ? 'facet-layout' : 'list-stack'">
    <FacetNavigation v-if="showDeptTree" :nodes="departments" :title="t('facet.dept')" :placeholder="t('facet.findDepartment')"
      :all="t('facet.allDepartments')" :model-value="filters.orgId || ''" @choose="filters.orgId = $event || undefined; search()" />
    <div class="facet-content">
      <FilterToolbar :expanded="tools.showFilters" @search="search">
        <ClearableInput v-model="filters.keyword" :prefix-icon="Search" :placeholder="t('space.search')" :aria-label="t('space.search')" />
        <SysDict v-model="filters.status" :code="statusCode" numeric mode="select" clearable
          :aria-label="t('common.status')" :placeholder="t('records.allStatus')" />
        <AdaptiveSelect v-if="resource === 'menus'" v-model="filters.superAdminOnly" clearable
          :placeholder="t('menus.superAdminOnly')" :aria-label="t('menus.superAdminOnly')"
          :options="binaryOptions(session.dicts.yes_no, 'true', 'false')" />
        <SysDict v-if="resource === 'orgs'" v-model="filters.orgType" code="org_type" mode="select" clearable
          :aria-label="t('space.orgType')" :placeholder="t('space.orgType')" @change="search" />
        <template v-if="resource === 'users'">
          <AdaptiveSelect v-for="(items,key) in userOptions" :key="key" v-model="filters[key]" filterable clearable
            :aria-label="t(key === 'posId' ? 'space.posId' : 'space.roleId')" :placeholder="t(key === 'posId' ? 'space.posId' : 'space.roleId')">
            <t-option v-for="item in items" :key="item.id" :value="item.id" :label="item.name" />
          </AdaptiveSelect>
          <SysDict v-model="filters.employeeStatus" code="employee_status" mode="select" clearable :aria-label="t('space.employeeStatus')" :placeholder="t('space.employeeStatus')" />
        </template>
        <AdaptiveSelect v-if="resource === 'tenants'" v-model="filters.expiryBucket" clearable
          :aria-label="t('workbench.expiry')" :placeholder="t('workbench.expiry')" @change="search">
          <t-option v-for="item in dictionaryChoices(session.dicts.tenant_expiry_bucket)" :key="item.value" v-bind="item" />
        </AdaptiveSelect>
        <div class="inline-actions filter-actions">
          <t-button theme="primary" type="submit"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
          <t-button theme="default" variant="outline" @click="reset"><template #icon><RefreshRight /></template>{{ t('common.reset') }}</t-button>
        </div>
      </FilterToolbar>
      <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
      <section class="panel">
        <AdaptiveTable :loading="loading" :data="visible" @selection-change="selected = $event" row-key="id" :empty-text="emptyText" data-card-below="780">
          <RecordColumn v-if="resource === 'users' && canWrite()" type="multiple" :selectable="(row:Row) => !protectedRow(row)" width="44" />
          <RecordColumn v-for="key in columns" :key="key" :col-key="key" :title="columnLabel(key)"
            :ellipsis="!['status','isDefault','orgName'].includes(key) && !(resource === 'tenants' && key === 'name')
              && !(tree && (key === 'name' || key === 'title'))" :align="key === 'isDefault' ? 'center' : undefined"
            :width="fixedWidths[key]" :min-width="flexibleWidths[key] ?? 96"
            :class-name="['code','routePath','permissionCode','email','host'].includes(key) ? 'mono' : ''">
            <template #header><span :title="columnLabel(key)">{{ columnLabel(key) }}</span></template>
            <template #default="{ row }">
              <TreeTitle v-if="tree && (key === 'name' || key === 'title')" :depth="row.depth"
                :title="(resource === 'menus' ? menuTitle(row) : row.name)?.trim() || '—'" :kind="resource === 'orgs' ? 'ORG' : row.menuType"
                :icon="row.icon" :root="isRoot(row)" :branch="row.branch" :expanded="active.has(row.id)"
                @toggle="toggleBranch(active, row.id)" />
              <BooleanTag v-else-if="key === 'superAdminOnly' || key === 'sysFlag' || key === 'isTenant'"
                :value="row[key]" :warning="key !== 'isTenant'" />
              <template v-else-if="key === 'menuIds'">{{ row.menuIds?.length ?? 0 }}</template>
              <RowDefaultRadio v-else-if="key === 'isDefault'" :selected="row.isDefault === true" :name="label(row)"
                :disabled="!canSetDefault(row)" @select="act(row, 'default')" />
              <RowStatusSwitch v-else-if="key === 'status' && [1,2].includes(row.status)" :value="row.status" :dictionary="statusCode"
                :name="label(row)" :writable="canWrite(row)" :disabled="pending || loading || protectedStatus(row)"
                :hint="isRoot(row) ? t('error.ORG_ROOT_PROTECTED') : undefined" :toggle="() => act(row, 'status')" />
              <SysDict v-else-if="dictionaries[key]" :code="key === 'status' ? statusCode : dictionaries[key]" :model-value="row[key]" />
              <div v-else-if="key === 'realName' && resource === 'users'" class="employee-name flex items-center gap-2">
                <AccountAvatar class="employee-avatar" :name="row.realName || row.account" :url="employeeAvatar(row,session.allowed('user.view'))" unified />
                <div>{{ row.realName || '—' }}<small class="secondary">{{ row.account || '—' }}</small>
                  <t-tag variant="light-outline" class="wrap-tag" v-if="locked(row)" theme="warning">{{ t('entry.lockedUntil', { time:dateTime(row.lockedUntil) }) }}</t-tag>
                </div>
              </div>
              <span v-else-if="resource === 'tenants' && key === 'name'" class="whitespace-normal wrap-anywhere">{{ row.name || '—' }}</span>
              <template v-else-if="secondary[key]">
                <span class="whitespace-normal wrap-anywhere">{{ row[key] || '—' }}</span>
                <small class="secondary">{{ row[secondary[key]] || '—' }}</small>
              </template>
              <template v-else-if="key === 'label'">
                <SysDict :code="dictionary?.code" :model-value="row.value" :options="[{ ...row, value: row.value, label: row.label }]" />
              </template>
              <template v-else-if="['updatedAt','expireTime'].includes(key)">{{ dateTime(row[key]) }}</template>
              <MenuTypeBadge v-else-if="key === 'menuType' && row.menuType" :type="row.menuType" />
              <t-tag v-else-if="key === 'ownerScope' && resource === 'dict-items'" variant="light-outline"
                :theme="enumItem(row) ? 'warning' : row.isOverridden || row.source === 'TENANT' ? 'success' : 'primary'" data-tone="info">
                {{ enumItem(row) ? t('dictionary.enum') : settingSource(row) }}
              </t-tag>
              <BooleanTag v-else-if="key === 'readOnly'" :value="enumItem(row)" />
              <template v-else-if="key === 'ownerScope'"><t-tag variant="light-outline" v-if="row[key]" :theme="row[key] === 'TENANT' ? 'success' : 'primary'" data-tone="info">{{ t('space.' + row[key], {}, '—') }}</t-tag><template v-else>—</template></template>
              <template v-else-if="key === 'posNames'">{{ row.posNames?.join(' / ') || row.posName || '—' }}</template>
              <template v-else>{{ row[key] === '' ? '—' : row[key] ?? '—' }}</template>
            </template>
          </RecordColumn>
          <RecordColumn fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')"
            :width="canWrite() || hasDetails || userDetails || resource === 'users' ? 120 : 78">
            <template #default="{ row }">
              <RowActions>
                <template v-if="row.id && canWrite(row)">
                  <TableActionIcon action="edit" :label="t('common.edit')" :disabled="editorBusy || (resource === 'users' && protectedRow(row))" @click="editor = { target: row }" />
                  <TableActionIcon action="add" :label="t('menus.addChild')" v-if="resource === 'menus' && ['ROUTE','GROUP'].includes(row.menuType)" :disabled="editorBusy" @click="editor = { parentId: row.id }" />
                  <TableActionIcon action="add" :label="t('departments.addChild')" v-if="resource === 'orgs'" :disabled="editorBusy" @click="editor = { parentId: row.id }" />
                </template>
                <TableActionIcon v-if="resource === 'dict-items' && !session.isSystem" action="restore" :label="t('workspace.reset')"
                  :disabled="loading || !canWrite(row) || !canReset('dict-items',row)" @click="restore('dict-items',row,refresh)" />
                <TableActionIcon action="grant" :label="t('platform.featureGrants.title')" v-if="resource === 'tenants'" :disabled="editorBusy" @click="grantTenant = row" />
                <TableActionIcon :action="resource === 'roles' ? 'grant' : 'detail'" :label="t(resource === 'roles' ? 'roles.permissions' : 'common.detail')" v-if="hasDetails || userDetails" @click="detailId = row.id" />
                <TableActionIcon action="history" :label="t('space.changes')" @click="history = row" />
                <TableActionIcon action="assign" :label="t('roles.users.assign')" v-if="resource === 'roles' && session.allowed('role.view')" @click="members = row" />
                <TableActionIcon action="unlock" :label="t('accounts.unlock')" v-if="userAction('unlock') && locked(row)" :disabled="pending || protectedRow(row)" @click="act(row,'unlock')" />
                <TableActionIcon action="keys" :label="t('space.reset')" v-if="row.id && userAction('reset_password')" :disabled="pending || protectedRow(row)" @click="act(row, 'reset')" />
                <TableActionIcon action="assign" :label="t('space.roleIds')" v-if="row.id && userAction('assign')" :disabled="pending || protectedRow(row) || !!assigning" @click="assigning = row" />
                <template v-if="row.id && canWrite(row)">
                  <TableActionIcon action="merge" :label="t('wave.merge')" v-if="resource === 'orgs' && !isRoot(row)" :disabled="pending || row.status === 2" @click="beginMove(row)" />
                  <TableActionIcon action="keys" :label="t('wave.resetAdmin')" v-if="resource === 'tenants'" :disabled="pending" @click="act(row,'resetAdmin')" />
                  <TableActionIcon action="sync" :label="t('wave.sync')" v-if="resource === 'tenant-packages' && session.allowed('system.tenants.manage')" :disabled="pending || row.status !== 1" @click="act(row,'sync')" />
                  <TableActionIcon action="renew" :label="t('space.renew')" v-if="resource === 'tenants'" :disabled="pending || protectedRow(row)" @click="renewal = row; expiry = row.expireTime" />
                  <TableActionIcon v-if="resource !== 'dict-items' || session.isSystem || (row.ownerScope === 'TENANT' && !row.isOverridden)" action="delete" :label="t('common.delete')" :hint="isRoot(row) ? t('departments.rootProtected') : undefined" :disabled="pending || protectedRow(row)" @click="act(row, 'delete')" />
                </template>
              </RowActions>
            </template>
          </RecordColumn>
        </AdaptiveTable>
      </section>
      <ListPagination v-if="!tree" :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    </div>
  </div>
  <PageDialog :model-value="!!renewal" :title="t('space.renew') + ' · ' + (renewal?.name?.trim() || '—')" width="min(440px,94vw)"
    :before-close="cancelRenewal">
    <t-date-picker class="w-full" v-native-field :popup-props="{ overlayClassName: 'form-date-options' }" v-model="expiry" enable-time-picker value-type="Date" :aria-label="t('space.expireTime')" />
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="pending" @click="cancelRenewal"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :disabled="!expiry" :loading="pending" @click="renew"><template #icon><Check /></template>{{ t('common.save') }}</t-button>
    </template>
  </PageDialog>
  <PageDialog v-if="move" :model-value="true" :title="t(move.org ? 'wave.merge' : 'wave.transfer')" width="min(460px,94vw)" :before-close="() => { if (!pending) move = undefined }">
    <p class="mb-3">{{ move.org ? [move.org.name, t('wave.mergeWarn')].filter(Boolean).join(' · ') : t('wave.selected',{count:move.ids.length}) }}</p>
    <AdaptiveSelect v-model="target" filterable :disabled="pending" :placeholder="t('wave.target')" :aria-label="t('wave.target')">
      <t-option v-for="org in targets" :key="org.id" :value="org.id" :label="org.name?.trim() || '—'" />
    </AdaptiveSelect>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="pending" @click="move = undefined"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :loading="pending" :disabled="!target" @click="transfer"><template #icon><Check /></template>{{ t('form.confirm') }}</t-button>
    </template>
  </PageDialog>
  <EmployeeSessions v-if="sessionsOpen && canListSessions" :org-id="applied.orgId" :keyword="applied.keyword" @changed="refresh" @close="sessionsOpen = false" />
  <EmployeeActions v-if="assigning" assign-only :row="assigning" @changed="refresh" @close="assigning = undefined" />
  <RoleMembers v-if="members" :role="members" @close="members = undefined" @changed="refresh" />
  <HistoryDialog v-if="locksOpen" locks @close="locksOpen=false" />
  <FeatureGrants v-if="grantTenant" :id="grantTenant.id" :name="grantTenant.name?.trim() || '—'" @saved="refresh" @close="grantTenant = undefined" />
  <RecordDetails v-if="detailId" :resource="resource" :id="detailId" @changed="refresh" @close="detailId = ''" />
  <RecordEditor v-if="editor" v-bind="editor" @avatar-changed="refresh" :resource="resource" :dictionary="dictionary" @saved="saved" @close="editor = undefined" />
  <PageDialog :model-value="!!history" :title="history && label(history)" width="min(540px,94vw)" @close="history = undefined">
    <ChangeRecord v-if="history" :row="history" />
    <template #footer><t-button theme="default" variant="outline" @click="history = undefined"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
  <ImportCsvDialog v-if="importing && canWrite() && (resource === 'users' || resource === 'orgs')" :kind="resource" @close="importing = false" @saved="refresh" />
  <TemporaryPasswordPanel :platform="platform && resource === 'users'" :credential="credential" @close="credential = null" />
</template>

<style scoped>
.secondary { display:block; color:var(--muted); overflow-wrap:anywhere }
.page-heading h1 { overflow-wrap:anywhere; min-width:0; font-size:calc(var(--td-font-size-title-medium) + 4px) }
@media(min-width: 721px) {
  .accounts-heading .heading-actions { gap:8px }
  .accounts-heading .heading-actions :deep(.t-button) { padding-inline:8px }
}
@media(max-width:720px) {
  .accounts-heading .heading-actions { gap:4px }
  .accounts-heading .heading-actions :deep(.t-button) { padding-inline:8px; font-size:var(--td-font-size-body-small); min-height:36px }
  .toolbar > .filter-actions { justify-content:flex-end }
  .toolbar > .filter-actions .t-button { flex: 1 0 auto; margin:0 }
}
.employee-name > div { min-width:0; overflow:hidden; text-overflow:ellipsis }
</style>
