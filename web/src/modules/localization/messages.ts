/** 纯界面文案层，也供运行配置和 API 客户端使用，不依赖网络请求。 */
import { reactive } from 'vue'
import { offlineLocale } from '../../config/runtimeLimits'
import { defaultTexts } from './localeTexts'
import { englishFallbacks } from './englishFallbacks'

export const localeState = reactive({ code: offlineLocale, direction: 'ltr', texts: {} as Record<string, string> })
export const isEnglish = (code: string) => /^en(?:-|$)/i.test(code)
export const isChineseLocale = () => /^zh(?:-|$)/i.test(localeState.code)

// 历史词条包中保留了旧版内置文案。仅迁移完全匹配的预置值，保留租户的其他译文。
const legacyIdSuffix = '编号'
const previousDefaults: Record<string, Record<string, string | string[]>> = {
  'zh-CN': {
    'regions.4': ['街道', '乡镇街道'],
    'regions.four': '四级 · 省 / 市 / 区县 / 乡镇街道',
    'departments.code': '部门编码', 'settings.parentCode': '上级部门编码',
    'imports.departmentHint': '按部门编码识别记录。新增子部门时，请按模板填写上级部门编码。',
    'permissions.dept': '本部门',
    'permissions.subtree': '本部门及下级',
    'permissions.custom': '自定义部门',
    'permissions.departmentsFor': '{name}的自定义部门',
    'permissions.pickDepartments': '请选择部门，可多选',
    'permissions.requireDepartments': '请为“{name}”至少选择一个部门。',
    'permissions.departmentUnavailable': '部门已不可用',
    'permissions.departmentLoadFailed': '暂时无法加载授权部门，请重试。',
    'permissions.removeUnavailable': '移除不可用部门',
    'permissions.replaceDepartments': '请为“{name}”移除已不可用的部门。',
    'facet.dept': '部门', 'facet.allDepartments': '全部部门', 'facet.findDepartment': '查找部门',
    'imports.employeeHint': '按登录用户名识别员工。请先导入员工所属部门，再按部门编码填写模板。',
    'wave.organization': '组织与员工',
    'monitor.audit': '审计中心', 'navigation.audit': '审计中心',
    'openapi.kid': `公钥${legacyIdSuffix} kid`,
    'wave.confirmRevoke': `立即吊销密钥 {id}？此操作不可撤销。若为主密钥，需轮换后才能恢复无${legacyIdSuffix}调用。`,
    'wave.orgId': '归属部门 ID', 'wave.graceUntil': '原主密钥 {id} 过渡至 {time}',
    'authx.clientId': '客户端ID', 'authx.corpId': '企业ID', 'authx.agentId': '应用ID',
    'imports.employees': '员工账号', 'imports.departments': '部门', 'accounts.department': '所属部门',
    'departments.parent': '上级部门', 'openapi.callRecords.title': '开放API调用记录',
  },
  'en-US': {
    'regions.4': ['Subdistrict', 'Township / subdistrict'],
    'regions.four': '4 levels · Through townships and subdistricts',
    'departments.code': 'Department code', 'settings.parentCode': 'Parent department code',
    'imports.departmentHint': 'Departments are identified by code. For new subdepartments, enter the parent department code in the template.',
    'permissions.dept': 'My department',
    'permissions.subtree': 'My department and its subdepartments',
    'permissions.custom': 'Custom departments',
    'permissions.departmentsFor': 'Custom departments for {name}',
    'permissions.pickDepartments': 'Select one or more departments',
    'permissions.requireDepartments': 'Select at least one department for “{name}”.',
    'permissions.departmentUnavailable': 'Department unavailable',
    'permissions.departmentLoadFailed': 'Unable to load departments for this permission. Try again.',
    'permissions.removeUnavailable': 'Remove unavailable departments',
    'permissions.replaceDepartments': 'Remove unavailable departments from “{name}”.',
    'facet.dept': 'Department', 'facet.allDepartments': 'All departments', 'facet.findDepartment': 'Find a department',
    'imports.employeeHint': 'Employees are identified by username. Import their departments first, then enter each department code in the template.',
    'wave.organization': 'Organization and employees',
    'monitor.audit': 'Audit center', 'navigation.audit': 'Audit',
    'wave.orgId': 'Department ID', 'wave.retryOf': 'Original execution', 'wave.retriedBy': 'Retry execution',
    'wave.graceUntil': 'Previous primary {id} valid until {time}',
    'wave.graceHelp': 'Zero retires the previous primary immediately. During transition, specify its original ID before its expiry. Parallel keys are unaffected.',
    'wave.confirmRevoke': 'Revoke key {id} immediately? This cannot be undone. Rotate a revoked primary before calling without a key ID.',
    'imports.employees': 'employee accounts', 'imports.departments': 'departments', 'accounts.department': 'Department',
    'departments.parent': 'Parent department', 'openapi.callRecords.title': 'Open API calls',
  },
}
export function textOverride(code: string, key: string, value?: string) {
  const previous = previousDefaults[code]?.[key]
  if (value === undefined || (Array.isArray(previous) ? previous.includes(value) : previous === value)) return undefined
  // 旧版 ID 文案大多只替换了同一个后缀。与对应键的新版默认值核对后再回退。
  if (code === 'zh-CN' && value?.includes(legacyIdSuffix)
    && defaultTexts[key]?.replace(/ ID ?/, legacyIdSuffix) === value) return undefined
  return value
}

/** 已发布的资源优先，本地目录同时覆盖离线和资源尚未发布的情况。 */
export function t(key: string, parameters: Record<string, unknown> = {}, fallback?: string) {
  const local = isEnglish(localeState.code) ? englishFallbacks[key] : undefined
  const text = textOverride(localeState.code, key, localeState.texts[key]) ?? local ?? defaultTexts[key] ?? fallback ?? key
  return text.replace(/\{([\w.-]+)\}/g, (_, name: string) => parameters[name] == null ? `{${name}}` : String(parameters[name]))
}

// 枚举的旧名称来自 /dicts/all，按字典、选项值和旧标签匹配，保留自定义翻译。
const oldEnumLabels: Record<string, [string, ...string[]]> = {
  'tenant_type:1': ['tenantType.shared', '共享库(Id)', '共享库(ID)', 'Shared database (Id)', 'Shared DB (Id)'],
  'tenant_type:2': ['tenantType.dedicated', '独立库(Db)', '独立库(DB)', 'Dedicated database (Db)'],
  'data_scope:2': ['permissions.subtree', '本部门及以下', 'Department and descendants'],
  'data_scope:3': ['permissions.dept', '仅本部门', 'Department'],
  'data_scope:5': ['permissions.custom', '自定义部门', 'Custom departments'],
}
export function dictionaryLabel(code: string, item: { value: string | number; label: string }) {
  const entry = oldEnumLabels[`${code}:${item.value}`]
  return entry?.includes(item.label, 1) ? t(entry[0]) : item.label
}

/** common_status 和 yes_no 的字典值是 1/2，筛选接口可能接收布尔值或字符串。 */
export function binaryOptions<T extends boolean | string>(
  items: readonly { value: number | string; label: string }[] | undefined, positive: T, negative: T,
) {
  return (items ?? []).flatMap(({value, label}) => {
    if (Number(value) === 1) return [{ value:positive, label }]
    if (Number(value) === 2) return [{ value:negative, label }]
    return []
  })
}

/** 枚举的业务值和顺序固定，标签在读取时解析，避免模块初始化早于语言加载。 */
export function localizedLabels(keys: Record<string, string>): Readonly<Record<string, string>> {
  const labels = Object.create(null)
  for (const [code, key] of Object.entries(keys)) {
    Object.defineProperty(labels, code, { enumerable: true, get: () => t(key) })
  }
  return labels
}

export function listSeparator(grouped = false) {
  if (isChineseLocale()) return grouped ? '；' : '、'
  return grouped ? '; ' : ', '
}
