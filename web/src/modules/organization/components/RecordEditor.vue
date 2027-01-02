<script setup lang="ts">
import { Alert as TAlert, Button as TButton, DatePicker as TDatePicker, Input as TInput, InputNumber as TInputNumber, Option as TOption, Switch as TSwitch, Textarea as TTextarea } from 'tdesign-vue-next'
import { keepErrorVisible, revealInvalidField, vNativeField } from '../../../components/nativeField'
import { CheckIcon as Check, CloseIcon as Close, DeleteIcon as Delete, Edit1Icon as EditPen, RefreshIcon as Refresh, RefreshIcon as RefreshRight } from 'tdesign-icons-vue-next'
import type { LeaderOption, User } from '../../../types/v1.generated'
import { fetchActiveLanguages } from '../../configuration/composables/activeLanguagesStore'
import RecordEditorGroups from './RecordEditorGroups.vue'
import ProfileAvatar from '../../tenancy/components/ProfileAvatar.vue'
import MenuIconPicker from '../../../components/icons/MenuIconPicker.vue'
import { computed, nextTick, onMounted, ref, useId, watch } from 'vue'
import PermissionScopes from './PermissionScopes.vue'
import MenuChoices from '../../configuration/components/MenuChoices.vue'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import SysDict from '../../../components/SysDict.vue'
import BinaryChoice from '../../../components/BinaryChoice.vue'
import DictTag from '../../../components/DictTag.vue'
import { initialChoice, initialStatus, useSessionStore, type Menu } from '../../tenancy/composables/sessionStore'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { menuTitle } from '../../../layout/contextMenu'
import { ApiError, displayError, collectPaginatedItems, request, type Row } from '../../../utils/apiClient'
import { dictionaryChoices, t } from '../../configuration/composables/messageStore'
import { employeeAvatar, builtin, dictionaries, flatten, hasDirectoryId, hints, tenantSections, userSections, userTab, labelKey, numeric, payload, menuHierarchy, scopedMenus, resources, secrets, visibleFields, writable, type Resource } from '../model/resources'
import ChangeRecord from '../../operations/components/ChangeRecord.vue'
import MultiLangInput from '../../configuration/components/MultiLangInput.vue'
import { useContentTranslations } from '../../configuration/composables/useContentTranslations'

const props = defineProps<{ resource: Resource; target?: Row; dictionary?: Row; parentId?: string }>()
const emit = defineEmits<{ close: []; avatarChanged: []; saved: [row: Row, account?: string] }>()
const session = useSessionStore()
const formId = useId()
const resource = props.resource
const existing = props.target
const form = ref<HTMLFormElement>()
const activeTab = ref('profile')
const invalidField = ref('')
const sections: Record<string,string> = resource === 'users' ? userSections : resource === 'tenants' ? tenantSections : {}
const fieldLabel = (key: string) => resource === 'orgs' && key === 'parentId' ? 'departments.parent' : labelKey(key)
const groupParents = ref(new Set<string>())
const hasGroupChild = ref(false)
const allowsGroup = (id?: string) => !id || id === '0' || groupParents.value.has(id)
const orgTypes = computed(() => session.dicts.org_type?.filter(item =>
  String(item.value) === '101' ? allowsGroup(model.value.parentId) : !hasGroupChild.value))
function adjustOrgType(draft: Row) {
  if (draft.orgType !== '101' || allowsGroup(draft.parentId) || hasGroupChild.value) return
  draft.orgType = undefined
  error.value = t('editor.reselectOrgType')
}
const translations = useContentTranslations(resource)
const canSystem = session.isSystem && session.allowed('dict.manage')
const model = ref<Row>({})
const initial = ref('')
const admin = !session.isSystem && (session.current?.isSuperAdmin || session.current?.accountType === 888)
const canProtect = !!canSystem && !!session.current?.isSuperAdmin
const flagFields = ['sysFlag','isTenant']
const binaryFields = [...flagFields,'visible','keepAlive','affixTab','isDefault']
function editorRows(keys: string[]) {
  return keys.flatMap(key => {
    const field = { key, heading: false }
    return sections[key] ? [{ key, heading: true }, field] : [field]
  })
}
const fields = computed(() => visibleFields(resource, model.value, !!existing).filter(key =>
  (key !== 'sysFlag' || canProtect) && key !== 'permissionScopes' && (key !== 'isAdmin' || admin)))
const parents = ref<Menu[]>([])
const pending = ref(false)
const ready = ref(false)
const error = ref('')
const grantMissing = ref(false)
const hasGrant = computed(() => !!model.value.packageId || !!model.value.menuIds?.length)
watch(hasGrant, granted => { if (granted) grantMissing.value = false })
watch([invalidField, () => model.value[invalidField.value]], ([key, value], [previousKey]) => {
  if (key && key === previousKey && !empty(value)) {
    invalidField.value = ''
    error.value = ''
  }
})
function empty(value: unknown) {
  return value == null || (typeof value === 'string' && !value.trim()) || (Array.isArray(value) && !value.length)
}
const options = ref<Record<string, Row[]>>({})
const menuTree = ref<Menu[]>([])
const editorTitle = computed(() => t(existing ? 'common.edit' : 'common.add') + ' · ' +
  t(resources[resource].title))
const dirty = () => ready.value && (translations.dirty || (!translations.saved && JSON.stringify(model.value) !== initial.value))
const canClose = useUnsavedForm(dirty, () => pending.value)
async function cancel() {
  if (!await canClose()) return
  if (translations.saved) emit('saved', translations.saved)
  else emit('close')
}
function named(rows: Row[]) {
  return rows.map(row => {
    const name = (resource === 'menus' ? menuTitle(row) : row.name || row.title)?.trim()
    return {
      value: row.id, disabled: resource !== 'orgs' && row.status === 2,
      label: name ? '　'.repeat(row.depth ?? 0) + [name, row.code].filter(Boolean).join(' · ') : '—',
    }
  })
}
function people(rows: LeaderOption[], exclude?: string) {
  return rows.filter(user => user.id && user.id !== exclude).map(user => ({
    value:user.id, label:[user.name,user.account,user.orgName].filter(Boolean).join(' · ') || '—',
  }))
}
async function managerOptions() {
  if (session.allowed('user.view') || session.allowed('dept.manage')) {
    return people(await request<LeaderOption[]>('/users/options'), existing?.id)
  }
  // 仅有账号管理权限时，精简选人接口不可见，按当前权限范围读取启用账号。
  const users = await collectPaginatedItems<User>((page,pageSize) =>
    request('/users',{query:{page,pageSize,status:1}}), undefined, session.pagination.maxSize)
  return people(users.map(({id,realName,account,orgName}) => ({id,name:realName,account,orgName})),existing?.id)
}
async function init() {
  if (pending.value) return
  pending.value = true
  error.value = ''
  try {
    const row = existing ? await request<Row>('/' + resource + '/' + existing.id) : {}
    if (existing && (row.id !== existing.id || !writable(session, resource, row, props.dictionary))) throw new Error(t('workspace.denied'))
    const value: Row = {
      parentId: props.parentId,
      roleIds: [], posIds:[], permissionScopes:[], customOrgIds: [], menuIds: [],
    }
    for (const key of resources[resource].fields.split(' ')) {
      if (key in row && !secrets.includes(key)) value[key] = row[key]
      else if (!existing && (binaryFields.includes(key) || key === 'superAdminOnly')) {
        // Tenant-created dictionary types cannot be system-protected.
        if (key === 'sysFlag' && !canProtect) value[key] = 'N'
        else if (flagFields.includes(key)) {
          const selected = initialChoice(session.dicts.yes_no,'Y','N')
          if (key !== 'isTenant' || canSystem || selected === 'Y') value[key] = selected
        } else value[key] = initialChoice(session.dicts.yes_no,true,false)
      } else if (!existing && dictionaries[key]) {
        const code = key === 'status' && resource === 'tenants' ? 'tenant_status' : dictionaries[key]
        if (key === 'status') {
          value.status = initialStatus(session.dicts[code])
          continue
        }
        const option = session.dicts[code]?.find(item => item.isDefault === true && Number(item.status) !== 2)
        if (option) value[key] = numeric.includes(key) ? Number(option.value) : String(option.value)
      }
    }
    if (value.orgId === '0') value.orgId = undefined
    if (value.orgType != null) value.orgType = String(value.orgType)
    const choices: Record<string, Row[]> = {}
    if (resource === 'tenants' && !existing) {
      const [packages, menus] = await Promise.all([
        collectPaginatedItems<Row>((page,pageSize)=>request('/tenant-packages',{query:{page,pageSize,status:1}}),undefined,session.pagination.maxSize),
        request<Menu[]>('/tenant-packages/grantable-menus'),
      ])
      choices.packageId = named(packages)
      menuTree.value = menus
    }
    if (['users','roles','orgs'].includes(resource)) {
      const orgs = await request<Row[]>('/orgs/tree')
      const candidates = flatten(orgs, resource === 'orgs' ? row.id : undefined)
      if (resource === 'orgs') {
        const leaders = await request<LeaderOption[]>('/users/options')
        choices.leaderUserId = people(leaders)
        if (row.leaderUserId && !choices.leaderUserId.some(o => o.value === row.leaderUserId)) {
          choices.leaderUserId.push({ value:row.leaderUserId, label:row.leaderName?.trim() || '—', disabled:true })
        }
        groupParents.value = new Set(candidates.filter(item => String(item.orgType) === '101').map(item => item.id))
        hasGroupChild.value = !!existing && !!flatten(orgs).find(item => item.id === row.id)?.children?.some((child: Row) => String(child.orgType) === '101')
        if (!existing) adjustOrgType(value)
      }
      const available = named(hasGroupChild.value ? candidates.filter(item => allowsGroup(item.id)) : candidates)
      choices[resource === 'orgs' ? 'parentId' : resource === 'roles' ? 'customOrgIds' : 'orgId'] = available
    }
    if (resource === 'users') {
      const [roles, positions, managers, languages] = await Promise.all([
        request<Row[]>('/roles/options'), request<Row[]>('/positions/options'), managerOptions(), fetchActiveLanguages(session.tenant?.id),
      ])
      choices.managerUserId = managers
      if (!hasDirectoryId(value.managerUserId) || value.managerUserId === existing?.id) value.managerUserId = undefined
      else if (!managers.some(item => item.value === value.managerUserId)) {
        choices.managerUserId.push({value:value.managerUserId,label:row.managerName?.trim() || '—',disabled:true})
      }
      choices.languageCode = languages.map(item => ({ value:item.code, label:item.name + ' (' + item.code + ')' }))
      choices.extraOrgIds = choices.orgId
      if (value.extraOrgIds) value.extraOrgIds = value.extraOrgIds.filter((id:string) => id !== value.orgId)
      choices.roleIds = named(roles)
      choices.posId = choices.posIds = named(positions)
      if (!hasDirectoryId(value.posId)) value.posId = undefined
      value.posIds = (value.posIds ?? []).filter(hasDirectoryId)
      if (value.posId) value.posIds = [...new Set([value.posId, ...value.posIds])]
    }
    if (resource === 'roles' || resource === 'tenant-packages') {
      const menus = await request<Menu[]>('/' + resource + '/grantable-menus')
      menuTree.value = resource === 'roles' ? scopedMenus(menus, session.isSystem) : menus
      // 保留历史失效项直至管理员明确移除，不能在编辑其他字段时静默撤权。
      value.menuIds ??= []
      value.permissionScopes ??= []
    }
    if (resource === 'menus') {
      const all = await collectPaginatedItems<Menu>((page, pageSize) => request('/menus', { query: { page, pageSize } }), undefined, session.pagination.maxSize)
      parents.value = all
      const parent = all.find(item => item.id === props.parentId)
      // 子菜单不得突破父项的超管限制。
      if (!existing && parent?.superAdminOnly) value.superAdminOnly = true
      choices.parentId = named(flatten(menuHierarchy(all), existing?.id).filter(item => ['ROUTE','GROUP'].includes(item.menuType)))
      choices.menuType = dictionaryChoices(session.dicts.menu_type).filter(item =>
        item.value !== 'REPORT' || session.allowed('report.view') || value.menuType === 'REPORT')
      if (session.allowed('report.view')) {
        const reports = await collectPaginatedItems<Row>((page,pageSize)=>request('/reports',{query:{page,pageSize,status:1}}),undefined,session.pagination.maxSize)
        choices.reportId = reports.map(row=>({value:row.id,label:row.name?.trim() || row.title?.trim() || '—'}))
      }
      choices.openMode = dictionaryChoices(session.dicts.menu_open_mode)
    }
    if (resource === 'dict-items') {
      choices.tagType = dictionaryChoices(session.dicts.dict_tag_type)
      // 编辑全局项也只写入当前企业的增量覆盖。
      value.ownerScope = session.isSystem ? 'SYSTEM' : 'TENANT'
    }
    // Preserve inaccessible associations without letting the select render their raw values.
    for (const key of ['orgId','extraOrgIds','customOrgIds','roleIds','posId','posIds']) {
      const items = choices[key]
      if (!items) continue
      const ids = key.endsWith('Ids') ? [...(value[key] ?? [])] : [value[key]]
      if (key === 'customOrgIds') {
        for (const scope of value.permissionScopes ?? []) ids.push(...(scope.customOrgIds ?? []))
      }
      for (const id of new Set(ids)) {
        if (hasDirectoryId(id) && !items.some(item => item.value === id)) {
          items.push({value:id, label:'—', disabled:true})
        }
      }
    }
    if (choices.parentId) choices.parentId.unshift({ value:'0', label:t('editor.topLevel') })
    options.value = choices
    model.value = value
    initial.value = JSON.stringify(value)
    detail.value = row
    if (translations.field) translations.reset(row)
    ready.value = true
    conflict.value = false
    latest.value = undefined
    preview.value = undefined
  } catch (e) { error.value = displayError(e as Error) || t('client.failed') }
  finally { pending.value = false }
}
const detail = ref<Row>()
function selectField(key: string, selected: Row[string]) {
  const draft = model.value
  const previous = draft[key]
  draft[key] = selected
  if (key === 'orgId' && draft.extraOrgIds) draft.extraOrgIds = draft.extraOrgIds.filter((id:string) => id !== selected)
  if (key === 'extraOrgIds') draft.extraOrgIds = (selected ?? []).filter((id:string) => id !== draft.orgId)
  if (resource === 'menus' && key === 'parentId' && !existing && parents.value.some(item => item.id === selected && item.superAdminOnly)) {
    draft.superAdminOnly = true
  }
  if (resource === 'orgs' && key === 'parentId') adjustOrgType(draft)
  if (key === 'menuType') {
    if (selected !== 'REPORT') delete draft.reportId
    if (selected !== 'EXTERNAL') { delete draft.url; delete draft.openMode }
    if (selected !== 'ROUTE') {
      delete draft.routePath
      delete draft.component
    }
    if (selected === 'BUTTON') delete draft.icon
  }
  if (key === 'posId') {
    const ids = selected ? [selected, ...draft.posIds] : draft.posIds.filter((id:string) => id !== previous)
    draft.posIds = [...new Set(ids)]
  } else if (key === 'posIds') {
    const ids: string[] = selected ?? []
    draft.posId = ids.includes(draft.posId) ? draft.posId : undefined
    draft.posIds = draft.posId ? [...new Set([draft.posId, ...ids])] : [...new Set(ids)]
  }
}
function placeholder(key: string) {
  if (existing && (key === 'connection' || key === 'slaveConnections')) {
    const configured = key === 'connection' ? detail.value?.hasConnection : detail.value?.hasSlaveConnections
    return configured ? '•••••• · ' + t('space.keep') : t('parameters.unconfigured')
  }
  if (secrets.includes(key)) return t(existing ? 'space.keep' : key.endsWith('Password') ? 'space.generate' : 'space.' + key)
  if (key === 'code' && resource === 'dict-items') return ''
  if (key === 'remark' && resource === 'tenants') return t('editor.tenantRemark')
  return hints[key] ? t(hints[key]) : ''
}
onMounted(init)
function required(key: string) {
  if (key === 'gender') return false
  if (['adminRealName','parentId','ownerScope','posId'].includes(key)) return true
  if (['sortNo', 'orderNo'].includes(key)) return true
  if (key === 'code') return resource !== 'dict-items'
  if (key === 'customOrgIds') return model.value.dataScope === 5
  if (key === 'connection') return !existing && model.value.dbType != null && model.value.dbType !== 2
  if (key === 'routePath') return model.value.menuType === 'ROUTE'
  if (binaryFields.includes(key) || ['menuType','superAdminOnly','openMode','url','reportId'].includes(key)) return true
  if (key === 'permissionCode') return model.value.menuType === 'BUTTON'
  return ['account','name','realName','adminAccount','configId','label','value','title'].includes(key) &&
    !(resource === 'tenants' && key === 'title') || !!dictionaries[key]
}
function locked(key: string) {
  if (key === 'superAdminOnly' && parents.value.some(item => item.id === model.value.parentId && item.superAdminOnly)) return true
  if (resource === 'dict-items' && key === 'value' && !session.isSystem && existing && (existing.ownerScope === 'SYSTEM' || existing.isOverridden)) return true
  if (key === 'isTenant' && !canSystem && existing) return true
  if (resource === 'dict-types' && (key === 'sysFlag' || key === 'status')) return existing?.sysFlag === 'Y' || detail.value?.sysFlag === 'Y'
  if (!existing) return false
  if (resource === 'tenants') return ['tenantType','configId','dbType'].includes(key)
  if (resource === 'menus' && builtin(existing)) return !['title','sortNo','visible','keepAlive','affixTab'].includes(key)
  if (resource === 'menus' && ['superAdminOnly','menuType','permissionCode'].includes(key)) return true
  if (resource === 'users') return key === 'account' || (key === 'status' && existing.id === session.current?.userId)
  return resource !== 'dict-items' && builtin(existing) && ['code','isTenant','superAdminOnly','menuType','permissionCode','routePath'].includes(key)
}
const preview = ref<Row>()
const conflict = ref(false)
const latest = ref<Row>()
const validIds = computed(() => new Set(flatten(menuTree.value).map(row => row.id)))
const unavailable = computed(() => (model.value.menuIds ?? []).filter((id:string) => !validIds.value.has(id)))
function removeUnavailable() {
  model.value.menuIds = model.value.menuIds.filter((id:string) => validIds.value.has(id))
}
async function reload() {
  if (await canClose()) await init()
}
async function compareLatest() {
  if (!existing) return
  pending.value = true
  try {
    const row = await request<Row>('/roles/' + existing.id)
    if (row.id !== existing.id) throw new Error(t('client.failed'))
    latest.value = row
    error.value = ''
  } catch (e) { error.value = displayError(e as Error) }
  finally { pending.value = false }
}
const differences = computed(() => {
  const base = latest.value ?? detail.value ?? {}
  const draft = preview.value ?? payload('roles',model.value,detail.value)
  const menus = flatten(menuTree.value)
  const namedMenu = new Map(menus.map(item => [item.id, menuTitle(item)?.trim() || '—']))
  const namedPermission = new Map(menus.filter(item => item.permissionCode).map(item => [item.permissionCode, namedMenu.get(item.id)]))
  const lookup = (key:string,id:string) => key === 'menuIds' ? namedMenu.get(id) ?? '—' :
    options.value.customOrgIds?.find(option => option.value === id)?.label ?? '—'
  const describeValue = (key:string, value:unknown) => {
    const code = dictionaries[key]
    const option = session.dicts[code]?.find(o => String(o.value) === String(value))
    return code ? option?.label?.trim() || '—' : String(value)
  }
  const rows: { key:string; before:string; after:string }[] = []
  for (const key of resources.roles.fields.split(' ')) {
    if (key === 'permissionScopes') {
      const describe = (items:Row[] = []) => (items ?? []).map(v => (namedPermission.get(v.permissionCode) ?? '—') + ' · ' +
        describeValue('dataScope', v.dataScope) +
        (v.customOrgIds?.length ? ' (' + v.customOrgIds.map((id:string)=>lookup('customOrgIds',id)).join(', ') + ')' : '')).sort().join(' / ')
      const before = describe(base[key]), after = describe(draft[key])
      if (before !== after) rows.push({key,before,after})
      continue
    }
    const before = base[key] ?? ''
    const after = draft[key] ?? ''
    if (key.endsWith('Ids')) {
      const diff = (a:string[],b:string[]) => a.filter(id => !b.includes(id)).map(id => lookup(key,id)).join(' · ')
      const removed = diff(before || [],after || [])
      const added = diff(after || [],before || [])
      if (removed || added) rows.push({ key, before:removed, after:added })
    } else if (before !== after) {
      rows.push({ key, before:describeValue(key,before), after:describeValue(key,after) })
    }
  }
  return rows
})
async function avatarSaved(url: string) {
  if (!existing || !detail.value) return
  pending.value = true
  emit('avatarChanged')
  try {
    const updated = await request<Row>('/users/' + existing.id)
    if (updated.id !== existing.id || updated.version !== detail.value.version + 1) throw new Error(t('client.failed'))
    detail.value = { ...detail.value, avatar:url, version:updated.version }
  } catch (e) { error.value = displayError(e as Error) }
  finally { pending.value = false }
}
async function save() {
  if (!ready.value || pending.value || !writable(session, resource, existing, props.dictionary)) return
  if (conflict.value || preview.value || unavailable.value.length) return
  const body = payload(resource, model.value, existing && detail.value, props.dictionary)
  error.value = ''
  invalidField.value = ''
  grantMissing.value = false
  if (resource === 'menus' && body.menuType === 'BUTTON' &&
    (!body.permissionCode || !parents.value.some(m=>m.id === body.parentId && m.menuType === 'ROUTE' && m.permissionCode))) {
    error.value = t('wave.buttonParent')
    await showFieldError(body.permissionCode ? 'parentId' : 'permissionCode')
    return
  }
  if (resource === 'roles') {
    const codes = new Set(flatten(menuTree.value).filter(m=>body.menuIds.includes(m.id)).map(m=>m.permissionCode))
    body.permissionScopes = (body.permissionScopes ?? []).filter((s:Row)=>codes.has(s.permissionCode))
    if (body.permissionScopes.some((s:Row)=>s.dataScope === 5 && !s.customOrgIds?.length)) {
      error.value = t('wave.scopeMissing')
      await showFieldError('menuIds')
      return
    }
  }
  if (resource === 'users') {
    for (const key of Object.keys(body)) if (key !== 'version' && !fields.value.includes(key)) delete body[key]
    if (!body.isAdmin) delete body.isAdmin
    if (hasDirectoryId(body.posId)) body.posIds = [...new Set([body.posId,...(body.posIds ?? [])])]
    else body.posId = null
  }
  for (const key of fields.value) {
    if (required(key) && (key === 'superAdminOnly' ? typeof body[key] !== 'boolean' : empty(body[key]))) {
      error.value = t('form.required', { label: t(fieldLabel(key)) })
      await showFieldError(key)
      return
    }
    if (key === 'email' && form.value?.querySelector<HTMLInputElement>('input[type=email]')?.validity.typeMismatch) {
      error.value = t('error.PROFILE_EMAIL_INVALID')
      await showFieldError(key)
      return
    }
  }
  for (const key of ['extData', 'slaveConnections']) {
    if (!body[key]) continue
    try {
      const parsed = JSON.parse(body[key])
      if (key === 'slaveConnections' && (!Array.isArray(parsed) || parsed.some(v => typeof v !== 'string' || !v.trim()))) throw Error()
    } catch {
      error.value = t('space.json', { label:t(fieldLabel(key)) })
      await showFieldError(key)
      return
    }
  }
  if (resource === 'tenants' && !existing && !body.packageId) {
    if (!model.value.menuIds.length) {
      grantMissing.value = true
      await revealError('[data-grant] .field-error')
      return
    }
    body.grantedMenuIds = [...model.value.menuIds]
  }
  if (resource === 'roles') {
    error.value = ''
    preview.value = body
    return
  }
  await commit(body)
}
function showFieldError(key?:string) {
  if (!key || !fields.value.includes(key)) return
  if (resource === 'users') activeTab.value = userTab(key)
  invalidField.value = key
  return revealError(`[data-field="${key}"]`)
}
async function revealError(selector:string) {
  await nextTick()
  revealInvalidField(form.value?.querySelector<HTMLElement>(selector))
}
function checkRemainingError() {
  if (!invalidField.value && !grantMissing.value) return
  const field = invalidField.value ? `[data-field="${invalidField.value}"]` : '[data-grant]'
  const message = form.value?.querySelector(`${field} > .field-error`)
  if (message) keepErrorVisible(message)
}
const userErrorFields: Record<string,string> = {
  USER_PHONE_INVALID:'phone', PROFILE_EMAIL_INVALID:'email', USER_POSITION_DISABLED:'posId',
  USER_ORG_DISABLED:'orgId', USER_GENDER_INVALID:'gender', USER_EMPLOYEE_STATUS_INVALID:'employeeStatus',
  USER_EMPLOYMENT_TYPE_INVALID:'employmentType', LANGUAGE_INVALID:'languageCode',
  ROLE_DISABLED:'roleIds', ROLE_GRANT_FORBIDDEN:'roleIds', ROLE_SCOPE_FORBIDDEN:'roleIds',
}
async function commit(body:Row) {
  if (pending.value || conflict.value || !writable(session,resource,existing,props.dictionary)) return
  preview.value = undefined
  pending.value = true
  try {
    const data = await translations.persist(() =>
      request<Row>('/' + resource + (existing ? '/' + existing.id : ''), { method: existing ? 'PUT' : 'POST', body }))
    ready.value = false
    emit('saved', data ?? {}, body.adminAccount || body.account)
  } catch (e) {
    error.value = displayError(e as Error)
    if (e instanceof ApiError) {
      const field = e.body.details?.field
      await showFieldError(typeof field === 'string' && fields.value.includes(field)
        ? field : resource === 'users' ? userErrorFields[e.body.code ?? ''] : undefined)
    }
    if (existing && resource === 'roles' && e instanceof ApiError && e.status === 409 &&
        (!e.body.code || e.body.code === 'VERSION_CONFLICT')) {
      conflict.value = true
      await compareLatest()
    }
  } finally { pending.value = false }
}
</script>

<template>
  <PageDialog :preparing="!ready && !error" :model-value="true" :title="editorTitle" :before-close="cancel"
    :width="fields.includes('menuIds') || (resource === 'tenants' && !existing) ? 'min(1040px,94vw)' : 'min(780px,94vw)'">
    <form v-if="ready" v-show="!preview && !latest" ref="form" :id="formId" novalidate class="form-grid directory-fields" @submit.prevent="save">
      <RecordEditorGroups v-model="activeTab" :users="resource === 'users'" :fields="fields" v-slot="{keys}">
        <ProfileAvatar v-if="resource === 'users' && keys.includes('account') && existing && detail?.accountType === 777 && existing.id !== session.current?.userId && session.allowed('user.manage')"
          class="full-line" :user-id="existing.id" :name="detail.realName || detail.account" :url="employeeAvatar(detail,session.allowed('user.view'))"
          :disabled="pending" @saved="avatarSaved" />
        <TransitionGroup name="field-row">
          <template v-for="{ key, heading } in editorRows(keys)" :key="(heading ? 'heading-' : 'field-') + key">
            <h3 v-if="heading" :key="'heading-' + key" class="full-line editor-heading">{{ t(sections[key]) }}</h3>
            <div v-else :key="'field-' + key" class="field-label" :data-field="key" :inert="(!!translations.saved && key !== translations.field) || (translations.allowed && pending)"
              :class="{ 'full-line': ['menuIds','extData','remark','customOrgIds','roleIds','isAdmin'].includes(key) }">
              <span>{{ t(fieldLabel(key)) }}<b v-if="required(key)" aria-hidden="true"> *</b>
              </span>
              <SysDict v-if="dictionaries[key]" v-model="model[key]" mode="select" :clearable="key === 'gender'" @change="key==='orgType' && (error='')" :code="key === 'status' && resource === 'tenants' ? 'tenant_status' : dictionaries[key]"
                :options="key === 'orgType' ? orgTypes : undefined"
                :filter="key === 'status' && resource === 'tenants' ? item => Number(item.value) !== 3 : undefined" :numeric="numeric.includes(key)"
                :disabled="locked(key)" :aria-label="t(fieldLabel(key))" />
              <t-input v-native-field v-else-if="key === 'ownerScope'" readonly :model-value="t('space.' + model.ownerScope, {}, '—')" :aria-label="t(fieldLabel(key))" />
              <MenuIconPicker v-else-if="key === 'icon'" v-model="model.icon" :disabled="pending || locked(key)" />
              <template v-else-if="key === 'menuIds'">
                <MenuChoices v-model="model.menuIds" :menus="menuTree" :disabled="pending" />
                <t-button theme="default" variant="outline" v-if="unavailable.length" :disabled="pending" @click="removeUnavailable"><template #icon><Delete /></template>{{ t('roles.removeUnavailable') }}</t-button>
              </template>
              <AdaptiveSelect v-else-if="options[key]" :model-value="model[key]" :multiple="key.endsWith('Ids')" filterable
                @update:model-value="selectField(key, $event)"
                :disabled="locked(key)" :aria-label="t(fieldLabel(key))" :clearable="!required(key)" :placeholder="['leaderUserId','managerUserId'].includes(key) ? t('site.findLeader') : undefined">
                <t-option v-for="opt in key === 'extraOrgIds' ? options[key].filter(o => o.value !== model.orgId) : options[key]" :key="opt.value" :label="opt.label" :value="opt.value" :disabled="opt.disabled">
                  <DictTag v-if="key === 'tagType'" :list-class="opt.value" :label="opt.label" />
                  <template v-else>{{ opt.label }}</template>
                </t-option>
              </AdaptiveSelect>
              <BinaryChoice v-else-if="binaryFields.includes(key)" v-model="model[key]" code="yes_no" :flag="flagFields.includes(key)"
                :positive-only="key==='isTenant' && !canSystem" :disabled="pending || locked(key)" :aria-label="t(fieldLabel(key))" />
              <t-switch role="switch" :aria-checked="!!model[key]" v-else-if="key==='isAdmin' || key==='superAdminOnly'" v-model="model[key]"
                :disabled="locked(key)" :aria-label="t(fieldLabel(key))" />
              <t-input-number v-native-field v-else-if="['orderNo','sortNo'].includes(key)" v-model="model[key]" :aria-label="t(fieldLabel(key))" :min="0" :decimal-places="0" />
              <t-date-picker v-native-field :popup-props="{ overlayClassName: 'form-date-options' }" v-else-if="key === 'joinDate'" v-model="model.joinDate" clearable
                format="YYYY-MM-DD" value-type="YYYY-MM-DD" :aria-label="t(fieldLabel(key))" />
              <t-date-picker v-native-field :popup-props="{ overlayClassName: 'form-date-options' }" v-else-if="key === 'expireTime'" v-model="model[key]" enable-time-picker value-type="Date" :aria-label="t(fieldLabel(key))" :disabled="locked(key)" />
              <MultiLangInput v-else-if="key === translations.field" v-model="model[key]" :editor="translations"
                :disabled="pending || locked(key)" :aria-label="t(fieldLabel(key))" :required="required(key)" :placeholder="placeholder(key)" />
              <t-textarea v-native-field v-else-if="key === 'remark' || key === 'extData'" v-model="model[key]"
                :disabled="locked(key)" :aria-label="t(fieldLabel(key))" :required="required(key)"
                :maxlength="key === 'remark' && resource === 'users' ? 500 : undefined" :placeholder="placeholder(key)" />
              <t-input v-native-field v-else v-model="model[key]" :disabled="locked(key)" :aria-label="t(fieldLabel(key))" :required="required(key)"
                :maxlength="key === 'jobNum' ? 32 : undefined"
                :type="secrets.includes(key) ? 'password' : 'text'"
                :inputmode="key === 'email' ? 'email' : undefined" :autocomplete="secrets.includes(key) ? 'new-password' : 'off'"
                :placeholder="placeholder(key)" />
              <small v-if="key === 'posIds'">{{ t('editor.positions') }}</small>
              <small v-if="key === 'roleIds'">{{ t('platform.users.roleLimit') }}</small>
              <small v-if="key === 'isAdmin'">{{ t('wave.adminHint') }}</small>
              <Transition name="form-feedback" @after-enter="keepErrorVisible" @after-leave="checkRemainingError">
                <span v-if="error && invalidField === key" role="alert" class="field-error">{{ error }}</span>
              </Transition>
            </div>
          </template>
        </TransitionGroup>
      </RecordEditorGroups>
      <small class="full-line" v-if="resource === 'dict-types' && (!canSystem || !session.current?.isSuperAdmin)">{{ t('wave.dictTypeHint') }}</small>
      <small class="full-line" v-if="resource === 'dict-items'">{{ t('wave.dictHint') }}</small>
      <div v-if="resource === 'dict-items'" class="inline-actions">
        {{ t('common.preview') }}
        <SysDict code="preview" model-value="preview" :options="[{ ...model, value: 'preview', label: model.label || t('space.label') }]" />
      </div>
      <Transition name="form-feedback">
        <div v-if="resource === 'tenants' && !existing && !model.packageId" class="full-line" data-grant>
          <Transition name="form-feedback" @after-enter="keepErrorVisible">
            <p v-if="!hasGrant" :role="grantMissing ? 'alert' : undefined" :class="{ 'field-error': grantMissing }">{{ t('editor.requireGrant') }}</p>
          </Transition>
          <MenuChoices v-model="model.menuIds" :menus="menuTree" :disabled="pending" />
        </div>
      </Transition>
      <PermissionScopes v-if="resource === 'roles'" v-model="model.permissionScopes" :ids="model.menuIds"
        :menus="menuTree" :orgs="options.customOrgIds ?? []" :disabled="pending" />
      <p v-if="resource === 'positions' && existing && model.status===2" class="full-line">{{ t('wave.positionHint') }}</p>
      <ChangeRecord v-if="existing && detail" class="full-line" :row="detail" />
    </form>
    <Transition name="form-feedback">
      <t-alert v-if="translations.saved && error" theme="warning" :title="t('translation.partial')" />
    </Transition>
    <Transition name="form-feedback">
      <t-alert v-if="error && !invalidField" theme="error" :title="error" />
    </Transition>
    <template v-if="conflict">
      <t-alert :title="t('roles.reloadHint')" theme="warning" />
      <t-button theme="default" variant="outline" v-if="!latest" :loading="pending" @click="compareLatest"><template #icon><RefreshRight /></template>{{ t('common.retry') }}</t-button>
    </template>
    <Transition name="form-feedback">
      <section v-if="preview || latest" class="comparison">
        <h3>{{ t('roles.compare') }}</h3>
        <div class="compare-row">
          <strong>{{ t('roles.field') }}</strong>
          <strong>{{ t(latest ? 'roles.latest' : 'roles.savedScope') }} · {{ (latest ?? detail)?.version ?? '—' }}</strong>
          <strong>{{ t('roles.draft') }}</strong>
        </div>
        <div v-for="diff in differences" :key="diff.key" class="compare-row">
          <strong>{{ t(fieldLabel(diff.key)) }}</strong>
          <span>{{ diff.before || '—' }}</span>
          <span>{{ diff.after || '—' }}</span>
        </div>
        <p v-if="!differences.length">{{ t('roles.noChanges') }}</p>
      </section>
    </Transition>
    <template v-if="preview" #footer>
      <t-button theme="default" variant="outline" @click="preview = undefined"><template #icon><EditPen /></template>{{ t('workspace.edit') }}</t-button>
      <t-button theme="primary" @click="commit(preview)"><template #icon><Check /></template>{{ t('common.confirmSave') }}</t-button>
    </template>
    <template v-else #footer>
      <t-button theme="default" variant="outline" :disabled="pending" @click="cancel"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" v-if="conflict" :loading="pending" @click="reload"><template #icon><Refresh /></template>{{ t('roles.reload') }}</t-button>
      <t-button theme="primary" v-else :loading="pending" :disabled="!ready || !!unavailable.length" type="submit" :form="formId"><template #icon><Check /></template>{{ t('common.save') }}</t-button>
    </template>
  </PageDialog>
</template>

<style scoped>
.compare-row { display:grid; grid-template-columns:1fr 2fr 2fr; gap:8px; padding:8px 0; overflow-wrap:anywhere; border-bottom:1px solid var(--hair) }
.t-dialog .directory-fields { grid-template-columns:repeat(2,minmax(0,1fr)) }
.editor-heading { margin: 8px 0 0; padding-block-start: 16px; border-block-start: 1px solid var(--hair); color: var(--ink); font-size: var(--font-emphasis); }
.editor-heading:first-child { margin: 0; border: 0; padding: 0; }
.directory-fields b, .field-error { color:var(--bad) }
.directory-fields .t-switch { justify-self:start }
@media(max-width:620px) { .t-dialog .directory-fields { grid-template-columns:minmax(0,1fr) } }
</style>
