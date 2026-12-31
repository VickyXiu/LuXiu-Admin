import { queryClient, queryScope } from '../../../utils/queryClient'
import { computed, ref, shallowRef } from 'vue'
import { defineStore } from 'pinia'
import { ApiError, isRequestCancelled, getRefreshToken, hasAccessToken, readPaginationConfiguration, request, setAccessToken, siteLogoUrl, type Row } from '../../../utils/apiClient'
import { brandTitle } from '../model/brand'
import type { LoginResult, LoginRequest, MeInfo, PasswordRequest } from '../../../types/v1.generated'
import { loadLanguages, invalidateLanguages } from '../../configuration/composables/activeLanguagesStore'
import { localeState, t } from '../../configuration/composables/messageStore'

export interface ListSearchState { filters: Row; page: number; size: number; requestedSize?: number }
export interface Tenant { id: string; name: string; code: string; host?: string; tenantType?: number; status?: number; logo?: string; title?: string; viceTitle?: string; watermark?: string; loginBackground?: string | null }
export interface Branding extends Omit<Tenant, 'id'> {
  matched: boolean; tenantId?: string; allowTenantSelect: boolean; tenants: Tenant[]
  copyright?: string; icp?: string; captchaEnabled?: boolean; captchaMode?: string; siteKey?: string
}
export interface Identity extends Pick<MeInfo, 'siteTitle' | 'defaultPageSize' | 'maxPageSize' | 'directPermissions' | 'watermarkConfig'> {
  logoutMode: 'BOTH'|'CURRENT'|'ALL'; sessionAdmin: 'BOTH'|'SELF'|'ALL'
  gender?: number; hasAvatar?: boolean; emailVerified?: boolean
  roleCodes?: readonly string[]
  userId: string; account: string; realName: string; nickName?: string; avatar?: string; phone?: string; email?: string
  accountType: number; isSuperAdmin: boolean; mustChangePassword: boolean; orgId?: string; orgName?: string
  tenant: Tenant; tenantId: string; originTenantId: string; actingTenant?: Tenant | null; canSwitchTenant: boolean; permissions: string[]
}
export interface Menu {
  keepAlive?: boolean
  affixTab?: boolean
  url?: string; openMode?: string; reportId?: string
  status?: number
  builtIn?: boolean
  hasCustomTranslation?: boolean
  id: string; parentId?: string; component?: string; code: string; title: string; titleKey?: string; icon?: string; superAdminOnly: boolean
  menuType: 'GROUP' | 'ROUTE' | 'BUTTON' | 'EXTERNAL' | 'REPORT'; routePath?: string; permissionCode?: string; sortNo: number; visible: boolean; children?: Menu[]
}
export interface DictOption {
  id?: string; dictTypeId?: string; typeCode?: string; isTenant?: string; label: string; value: string | number; code?: string; tagType?: string
  styleSetting?: string; classSetting?: string; extData?: unknown; isDefault?: boolean; orderNo?: number
  status?: string | number; isEnum?: boolean; source?: 'ENUM' | 'SYSTEM' | 'TENANT'
}
export function initialStatus(options?: DictOption[]) {
  const selected = options?.find(item => item.isDefault === true && Number(item.status) !== 2 && [1, 2].includes(Number(item.value)))
  return selected ? Number(selected.value) : undefined
}
export function initialChoice<T extends boolean | string>(options: DictOption[] | undefined, yes: T, no: T) {
  const value = initialStatus(options)
  return value === 1 ? yes : value === 2 ? no : undefined
}
type Dictionary = Record<string, DictOption[]>
type Ticket = Omit<LoginResult, 'user'> & { user?: Identity }

export function inPermissionDomain(code: string | undefined, superAdmin: boolean) {
  return superAdmin || !(code?.startsWith('system.') || code === 'menus.manage')
}

export const useSessionStore = defineStore('session', () => {
  const current = shallowRef<Identity | null>(null)
  const refreshToken = computed(() => getRefreshToken())
  const tenant = computed(() => current.value?.tenant)
  const isSystem = computed(() => current.value?.tenantId === '0')
  const isSuperAdmin = computed(() => current.value?.isSuperAdmin === true)
  const actingTenant = computed(() => current.value?.actingTenant)
  const inOriginTenant = computed(() => !!current.value && current.value.originTenantId === current.value.tenantId)
  const siteTitle = computed(() => tenant.value?.title?.trim() || current.value?.siteTitle?.trim())
  const pagination = computed(() => readPaginationConfiguration({
    defaultSize: current.value?.defaultPageSize, maxSize: current.value?.maxPageSize,
  }))
  const branding = shallowRef<Branding>()
  // 匿名接口的 title 已包含站点参数。登录后只使用当前租户的配置。
  const brand = computed(() => ({
    title: brandTitle(current.value ? siteTitle.value : branding.value?.title),
    logoUrl: siteLogoUrl((tenant.value ?? branding.value)?.logo?.trim()),
  }))
  const menus = shallowRef<Menu[]>([])
  const menuUnavailable = ref(false)
  const dicts = shallowRef<Dictionary>({})
  const epoch = ref(0)
  const switching = ref(false)
  const loggingOut = ref(false)
  const listSearch = ref<Record<string, ListSearchState>>({})
  let changing = false
  let defaultsRevision = 0
  let loading: Promise<Identity | null> | undefined

  // 隐含的列表查看权限不能用于下载、库选或文件写操作。
  function directlyAllowed(...codes:string[]) {
    const user = current.value
    return !!user && !user.mustChangePassword && codes.some(code => inPermissionDomain(code, isSuperAdmin.value) && user.directPermissions?.includes(code))
  }
  function allowed(permission?: string) {
    const user = current.value
    if (!user) return false
    if (!permission) return true
    if (user.mustChangePassword || !inPermissionDomain(permission, isSuperAdmin.value)) return false
    return user.permissions?.includes(permission) === true
  }
  // 账号类型由 MeInfo 提供。自定义角色只能按会话明确授予的角色码判断，不能从菜单权限推断。
  function hasRole(code: string) {
    const user = current.value
    if (!user || user.mustChangePassword || !code) return false
    if (code === 'SuperAdmin') return isSuperAdmin.value
    if (code === 'TenantAdmin') return user.accountType === 888 && !isSuperAdmin.value
    if (code === 'User') return user.accountType === 777 && !isSuperAdmin.value
    return Array.isArray(user.roleCodes) && user.roleCodes.includes(code)
  }
  function clear() {
    epoch.value++
    invalidateLanguages()
    localeState.texts = {}
    loading = undefined
    current.value = null
    menus.value = []
    menuUnavailable.value = false
    dicts.value = {}
    branding.value = undefined
    listSearch.value = {}
    setAccessToken('')
  }
  async function loadBranding(signal?: AbortSignal, tenantCode?: string) {
    const result = await request<Branding>('/auth/tenant-branding', { query: { host: location.hostname, tenantCode }, signal })
    if (signal?.aborted) return
    const choices = !result.matched && result.allowTenantSelect
      ? result.tenants ?? await request<Tenant[]>('/auth/tenants', { signal }) : []
    if (!signal?.aborted) branding.value = { ...result, tenants: choices.filter(item => item.id && item.id !== '0') }
  }
  function contextQuery<T>(path: '/menus/my' | '/dicts/all') {
    return queryClient.fetchQuery({
      queryKey: ['context', queryScope.value, localeState.code, path],
      queryFn: ({ signal }) => request<T>(path, { signal }),
    })
  }
  async function reloadDictionaries() {
    const scope = queryScope.value
    const language = localeState.code
    const result = await contextQuery<Dictionary>('/dicts/all')
    if (scope === queryScope.value && language === localeState.code) dicts.value = result
  }
  async function readMenus() {
    try {
      const tree = await contextQuery<Menu[]>('/menus/my')
      if (!Array.isArray(tree)) throw new Error(t('client.failed'))
      return tree
    } catch (e) {
      // 只对暂时不可用的导航降级。权限拒绝、会话失效与正常空树均不启动静态导航。
      if (isRequestCancelled(e) || !(e instanceof ApiError) ||
          (e.status > 0 && e.status < 500 && e.status !== 408)) throw e
      return null
    }
  }
  async function reloadMenus() {
    if (!current.value || current.value.mustChangePassword) return
    const scope = queryScope.value
    const language = localeState.code
    const tree = await readMenus()
    if (scope !== queryScope.value || language !== localeState.code) return
    menus.value = tree ?? []
    menuUnavailable.value = tree === null
  }
  async function reloadTranslations() {
    if (!current.value || current.value.mustChangePassword) return
    await Promise.all([reloadMenus(), reloadDictionaries()])
  }
  // 参数修改后只读本人上下文，避免重新加载菜单、字典或覆盖正在编辑的资料。
  async function refreshDefaults() {
    const active = current.value
    if (!active) return
    const revision = ++defaultsRevision
    const generation = epoch.value
    const me = await request<MeInfo>('/auth/me')
    if (generation !== epoch.value || revision !== defaultsRevision || !current.value) return
    if (me?.tenantId !== active.tenantId || me.tenant?.id !== active.tenantId || me.userId !== active.userId) throw new Error(t('client.failed'))
    const { siteTitle, defaultPageSize, maxPageSize, watermarkConfig } = me
    const policy: Partial<Identity> = {}
    if (me.logoutMode === 'BOTH' || me.logoutMode === 'CURRENT' || me.logoutMode === 'ALL') policy.logoutMode = me.logoutMode
    if (me.sessionAdmin === 'BOTH' || me.sessionAdmin === 'SELF' || me.sessionAdmin === 'ALL') policy.sessionAdmin = me.sessionAdmin
    current.value = { ...current.value, siteTitle, defaultPageSize, maxPageSize, watermarkConfig, ...policy }
  }
  function refresh() { return loadContext() }
  async function loadContext(supplied?: Identity) {
    if (!hasAccessToken()) return null
    if (loading) return loading
    const revision = epoch.value
    loading = (async () => {
      const user = supplied ?? await request<Identity>('/auth/me')
      if (revision !== epoch.value) return null
      if (!user?.tenantId || user.tenant?.id !== user.tenantId || !user.userId) throw new Error(t('client.failed'))
      if (!current.value && !user.mustChangePassword) {
        await loadLanguages(undefined, user.tenantId, user.originTenantId === user.tenantId).catch(() => {})
        if (revision !== epoch.value) return null
      }
      const [tree, dictionary] = user.mustChangePassword ? [[], {}] as const :
        await Promise.all([readMenus(), contextQuery<Dictionary>('/dicts/all')])
      if (revision !== epoch.value) return null
      menus.value = tree ? [...tree] : []
      menuUnavailable.value = tree === null
      dicts.value = dictionary
      branding.value = { ...user.tenant, matched: true, tenantId: user.tenantId, allowTenantSelect: false, tenants: [] }
      current.value = user
      return user
    })()
    try { return await loading } finally { if (revision === epoch.value) loading = undefined }
  }
  async function install(ticket: Ticket, expected?: string) {
    clear()
    if (!ticket.accessToken) throw new Error(t('client.failed'))
    setAccessToken(ticket.accessToken, ticket.refreshToken ?? '')
    const revision = epoch.value
    try {
      const user = await loadContext(ticket.user)
      if (!user || (expected && user.tenantId !== expected)) throw new Error(t('client.failed'))
      return user
    } catch (error) {
      if (revision === epoch.value) clear()
      throw error
    }
  }
  async function externalLogin(path:string, body:unknown, signal?:AbortSignal, tenantId?:string) {
    const result = await request<Ticket>(path, {method:'POST',body,signal,anonymous:true})
    if (!result.accessToken || signal?.aborted) throw new Error(t('client.failed'))
    return install(result,tenantId)
  }
  async function login(body: LoginRequest & { account: string; password: string }, signal?: AbortSignal) {
    const result = await request<Ticket>('/auth/login', { method: 'POST', body, signal })
    if (signal?.aborted) throw new DOMException('Cancelled', 'AbortError')
    return install(result, body.tenantId ?? undefined)
  }
  async function changeTenant(tenantId: string, enter?: (user: Identity) => Promise<unknown>) {
    if (!current.value?.canSwitchTenant || !tenantId || tenantId === tenant.value?.id) return
    if (tenantId === '0' && !(isSuperAdmin.value && actingTenant.value)) return
    if (changing || loggingOut.value) return
    changing = true
    try {
      const ticket = await request<Ticket>('/auth/change-tenant', { method: 'POST', body: { tenantId } })
      switching.value = true
      const user = await install(ticket, tenantId)
      await enter?.(user)
      return user
    } finally {
      switching.value = false
      changing = false
    }
  }
  async function changePassword(body: PasswordRequest) {
    const ticket = await request<Ticket>('/account/password', { method: 'PUT', body })
    return install(ticket)
  }
  async function logout(mode?: 'CURRENT'|'ALL', language?: string) {
    if (loggingOut.value || changing) return false
    loggingOut.value = true
    try {
      const user = current.value
      const generation = epoch.value
      if (language && user && !user.mustChangePassword && user.originTenantId === user.tenantId) {
        await request('/account/language', { method:'PUT', body: { code:language } })
        if (epoch.value !== generation) return false
      }
      await request('/auth/logout', { method: 'POST', ...(mode ? { body:{ mode } } : {}) })
      clear()
      return true
    } finally { loggingOut.value = false }
  }
  return { current, tenant, isSystem, isSuperAdmin, actingTenant, inOriginTenant, siteTitle, brand, pagination, refreshDefaults, refreshToken, branding, menus, dicts, epoch, switching, loggingOut, loadBranding, allowed, directlyAllowed, hasRole, clear, login, externalLogin, logout,
    changeTenant, changePassword, refresh, reloadMenus, menuUnavailable, reloadDictionaries, reloadTranslations,
    listSearch }
})
