import type { Row } from '../../../utils/apiClient'
import { inScope } from '../../../layout/contextMenu'
import type { Menu, useSessionStore } from '../../tenancy/composables/sessionStore'

export const resources = {
  'tenant-packages': { title:'platform.packages.title', manage:'system.packages.manage',
    fields:'code name status remark menuIds', columns:'name code menuIds status remark' },
  tenants: { title: 'platform.tenants.title', manage: 'system.tenants.manage',
    fields: 'name code tenantType status expireTime packageId remark dbType configId connection slaveConnections host logo title viceTitle watermark copyright icp adminAccount adminRealName adminPassword',
    columns: 'name code tenantType host expireTime status' },
  orgs: { title: 'organization.departments.title', manage: 'dept.manage',
    fields: 'name code parentId orgType leaderUserId phone email sortNo status remark', columns: 'name code orgType leaderName phone email sortNo status' },
  positions: { title: 'organization.positions.title', manage: 'position.manage',
    fields: 'name code sortNo status remark', columns: 'name code sortNo status remark' },
  roles: { title: 'organization.roles.title', manage: 'role.manage',
    fields: 'name code dataScope customOrgIds sortNo status remark menuIds permissionScopes', columns: 'name code dataScope sortNo status remark' },
  users: { title: 'organization.users.title', manage: 'user.manage',
    fields: 'account realName nickName initialPassword phone email gender languageCode jobNum joinDate orgId extraOrgIds posId posIds managerUserId employeeStatus employmentType sortNo status remark roleIds isAdmin',
    columns: 'realName jobNum orgName posNames gender phone employeeStatus status' },
  menus: { title: 'menus.title', manage: 'menus.manage',
    fields: 'title code parentId superAdminOnly menuType titleKey routePath component url openMode reportId icon permissionCode visible keepAlive affixTab sortNo status',
    columns: 'title code superAdminOnly menuType routePath permissionCode status' },
  'dict-types': { title: 'facet.types', manage: 'dict.manage',
    fields: 'name code sysFlag isTenant orderNo status remark', columns: 'name code sysFlag isTenant status' },
  'dict-items': { title: 'configuration.dictionaryItems.title', manage: 'dict.manage',
    fields: 'label value code tagType styleSetting classSetting isDefault ownerScope orderNo status extData remark',
    columns: 'label value code ownerScope readOnly orderNo isDefault status' },
} as const
export type Resource = keyof typeof resources

const shared: Record<string, string> = {
  superAdminOnly: 'menus.superAdminOnly', readOnly: 'oa.access.READONLY',
  languageCode: 'localization.default',
  url:'menus.url', openMode:'menus.openMode', reportId:'menus.report',
  packageId:'platform.packages.title', leaderName:'wave.leader', leaderUserId:'wave.leader', posId:'editor.primaryPosition', posIds:'wave.positions', posNames:'wave.positions', isAdmin:'wave.admin', permissionScopes:'wave.scopes',
  name: 'common.name', code: 'common.code', status: 'common.status', remark: 'positions.remark',
  sortNo: 'common.sortOrder', orderNo: 'common.sortOrder', updatedAt: 'audit.updatedAt',
  account: 'audit.userEntity', phone: 'profile.phone', gender: 'profile.gender', email: 'common.email',
  value: 'dictionary.stored', tagType: 'dictionary.listClass', isDefault: 'dictionary.isDefault',
  orgId: 'accounts.department', orgName: 'accounts.department', customOrgIds: 'permissions.chooseOrgs',
}
export const tenantSections: Record<string, string> = {
  name: 'editor.basics', dbType: 'editor.database', host: 'editor.brand', adminAccount: 'editor.admin',
}
export const userSections: Record<string,string> = { account:'editor.userBasics', orgId:'editor.userEmployment' }
export const userTab = (key:string) => key === 'roleIds' || key === 'isAdmin' ? 'access' : 'profile'
export const hints: Record<string, string> = {
  code: 'editor.code', titleKey: 'editor.titleKey', routePath: 'editor.route', component: 'editor.component',
  permissionCode: 'editor.permission', host: 'editor.host', logo: 'editor.logo', adminAccount: 'editor.adminAccount',
  adminRealName: 'editor.adminName', leaderName: 'editor.leader', phone: 'editor.phone', email: 'editor.email',
  account: 'editor.account', styleSetting: 'editor.style', classSetting: 'editor.class', extData: 'editor.extra',
}
export const labelKey = (field: string) => shared[field] ?? 'space.' + field
export const dictionaries: Record<string, string> = {
  tenantType: 'tenant_type', status: 'common_status', dbType: 'db_type', gender: 'gender', orgType: 'org_type',
  employeeStatus: 'employee_status', employmentType: 'employment_type', dataScope: 'data_scope',
}
export const numeric = ['status', 'tenantType', 'dbType', 'gender', 'dataScope']
export const secrets = ['connection','slaveConnections','initialPassword','adminPassword']
export function hasDirectoryId(id: unknown) {
  return typeof id === 'string' ? /^[1-9]\d*$/.test(id) : typeof id === 'number' && Number.isSafeInteger(id) && id > 0
}
export const isEnumDictionary = (row?: Row) => row?.isEnum === true || row?.source === 'ENUM'
export const builtin = (row: Row) => row.sysFlag === 'Y' || row.builtIn || isEnumDictionary(row)
export function writable(session: ReturnType<typeof useSessionStore>, resource: Resource, row?: Row, type?: Row) {
  if (resource === 'dict-types' || resource === 'dict-items') {
    if (isEnumDictionary(row) || isEnumDictionary(type)) return false
    if (!session.allowed('dict.manage')) return false
    if (session.isSystem) return resource === 'dict-types' || !row || row.ownerScope === 'SYSTEM'
    if (resource === 'dict-types') return !row || row.ownerScope === 'TENANT' && row.tenantId === session.tenant?.id
    return type?.isTenant === 'Y'
  }
  return (resource !== 'menus' || session.isSuperAdmin) && session.allowed(resources[resource].manage)
}
export function employeeAvatar(row: Row, canView: boolean) {
  return row.avatar && canView ? '/api/v1/users/' + row.id + '/avatar?v=' + row.version : ''
}
export function visibleFields(resource: Resource, model: Row, editing: boolean) {
  return resources[resource].fields.split(' ').filter(key => {
    if (editing && ['packageId','initialPassword','adminAccount','adminRealName','adminPassword'].includes(key)) return false
    if (['dbType','configId','connection','slaveConnections'].includes(key)) return model.tenantType === 2
    if (resource === 'menus') {
      if (key === 'routePath' || key === 'component') return model.menuType === 'ROUTE'
      if (key === 'url' || key === 'openMode') return model.menuType === 'EXTERNAL'
      if (key === 'reportId') return model.menuType === 'REPORT'
      if (key === 'icon' || (key === 'visible' && editing)) return model.menuType !== 'BUTTON'
    }
    if (key === 'customOrgIds') return model.dataScope === 5
    return true
  })
}
export function payload(resource: Resource, model: Row, target?: Row, type?: Row): Row {
  const body: Row = target ? { version: target.version } : {}
  for (const key of visibleFields(resource, model, !!target)) {
    const value = model[key]
    if (key === 'extraOrgIds' && value == null) continue
    if (secrets.includes(key) && !value) continue
    if (!target && key === 'gender' && (value == null || value === '')) continue
    body[key] = typeof value === 'string' && !secrets.includes(key) ? value.trim() || null : value ?? null
  }
  if (resource === 'menus' && model.menuType === 'BUTTON' && target) body.visible = target.visible
  if (resource === 'roles' && model.dataScope !== 5) body.customOrgIds = []
  if (resource === 'dict-items') body.dictTypeId = type?.id
  return body
}

export function scopedMenus(rows: Menu[], superAdmin: boolean): Menu[] {
  return rows.filter(row => inScope(row, superAdmin) && row.status !== 2).map(row =>
    ({ ...row, children:scopedMenus(row.children ?? [], superAdmin) }))
}

export function menuHierarchy(rows: Row[]) {
  const nodes = new Map<string,Row>()
  for (const row of rows) nodes.set(row.id, { ...row, children:[] })
  const roots: Row[] = []
  for (const row of nodes.values()) {
    const parent = nodes.get(row.parentId)
    if (parent) parent.children.push(row)
    else roots.push(row)
  }
  return roots
}

export function flatten(rows: Row[], skip?: string, depth = 0): Row[] {
  return rows.flatMap(row => row.id === skip ? [] : [
    { ...row, depth }, ...flatten(row.children ?? [], skip, depth + 1),
  ])
}
