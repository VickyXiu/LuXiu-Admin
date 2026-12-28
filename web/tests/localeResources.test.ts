/** 测试 --> 第三种语言、RTL、回退链与默认文案避免资源不全导致页面不可用。 */
import { beforeEach, expect, it, vi } from 'vitest'
import { dictionaryLabel } from '../src/modules/localization/messages'
import { dateTime, relativeDate, shortDate, statusLabel } from '../src/utils/displayFormatters'
import { resolveApiErrorMessage } from '../src/utils/apiClient'
import { englishFallbacks } from '../src/modules/localization/englishFallbacks'
import { defaultTexts } from '../src/modules/localization/localeTexts'
import { activateLocale, localeState, t } from '../src/modules/localization/locale'

const mocks = vi.hoisted(() => ({ resource: vi.fn() }))
vi.mock('../src/modules/localization/localization.api', () => ({ getLocaleResource: mocks.resource }))

/** 每次提供独立的语言目录模拟。 */
beforeEach(() => mocks.resource.mockReset())

it('explains dictionary ownership in workspace terms without exposing the scope codes', () => {
  const key = 'error.DICT_OWNER_INVALID'
  expect(defaultTexts[key]).toBe('字典项归属仅允许系统公共或企业私有，且须与当前空间匹配。')
  expect(englishFallbacks[key]).toBe('Dictionary ownership must be System shared or Enterprise private and match the current workspace.')
})

it('keeps localized timestamps in the browser time zone and switches relative time per locale', () => {
  const previous = localeState.code
  const time = new Date(2026, 1, 5, 4, 3, 2)
  vi.useFakeTimers()
  vi.setSystemTime(time.getTime() + 120000)
  try {
    for (const code of ['zh-CN','en-US']) {
      localeState.code = code
      const expected = new Intl.DateTimeFormat(code,{year:'numeric',month:'2-digit',day:'2-digit',
        hour:'2-digit',minute:'2-digit',second:'2-digit',hourCycle:'h23'}).format(time)
      expect(dateTime(time.toISOString())).toBe(expected)
      expect(shortDate(time.toISOString(), {day:'2-digit'})).toBe('05')
      expect(relativeDate(time.toISOString())).toBe(code === 'zh-CN' ? '2 分钟前' : '2 minutes ago')
    }
    for (const format of [dateTime,shortDate,relativeDate]) {
      expect(format()).toBe('—')
      expect(format('invalid')).toBe('invalid')
    }
  } finally {
    vi.useRealTimers()
    localeState.code = previous
  }
})

it('一次请求使用已合并的回退链和当前语种方向，缺项仍用内置默认文案', async () => {
  mocks.resource.mockResolvedValue({
    direction: 'RTL', fallbackCode: 'fr-FR', fallbackKeys: ['common.cancel'],
    texts: { 'common.save': 'حفظ', 'common.cancel': 'Annuler' },
  })
  await activateLocale('ar-SA')
  expect(mocks.resource.mock.calls).toEqual([['ar-SA']])
  expect(document.documentElement).toHaveProperty('dir', 'rtl')
  expect(localeState.code).toBe('ar-SA')
  expect(t('common.save')).toBe('حفظ')
  expect(t('common.cancel')).toBe('Annuler')
  expect(t('common.logout')).toBe('退出登录')
  expect(t('error.EXAMPLE', { target: 'A' }, '记录 {target} 暂不可用')).toBe('记录 A 暂不可用')
})

it('英文登录资源缺失或照抄中文时补齐本地译文，保留自定义英文及其他回退值', async () => {
  mocks.resource.mockResolvedValue({ direction: 'LTR', fallbackCode: 'zh-CN', texts: {
    'identity.login.tenant': 'Staff portal', 'identity.login.enterTenantCode': '请输入企业编码',
    'common.cancel': '取消', 'identity.login.submit': ' ', 'billing.label': '本地账单',
  } })
  await activateLocale('en-US')
  expect(mocks.resource.mock.calls).toEqual([['en-US']])
  expect(document.documentElement.lang).toBe('en-US')
  expect(document.documentElement.dir).toBe('ltr')
  expect(t('identity.login.tenant')).toBe('Staff portal')
  expect(t('common.cancel')).toBe('Cancel')
  expect(t('identity.login.enterTenantCode')).toBe('Enter your company code')
  expect(t('billing.label')).toBe('本地账单')
  for (const key of Object.keys(defaultTexts).filter(k => /^(identity\.login\.|entry\.)/.test(k))) {
    expect(t(key).trim(), key).toMatch(/[A-Za-z]/)
    expect(t(key), key).not.toMatch(/[\u3400-\u9fff]/)
  }
})

it('界面键符合 LocaleRules.messageKey，双语文案和占位符逐一对应', () => {
  const params = (s: string) => (s.match(/\{[\w.-]+\}/g) ?? []).sort()
  expect(Object.keys(defaultTexts)).toHaveLength(3209)
  expect(Object.keys(englishFallbacks).sort()).toEqual(Object.keys(defaultTexts).sort())
  for (const [key, value] of Object.entries(defaultTexts)) {
    expect(key.length, key).toBeLessThanOrEqual(160)
    expect(key).toMatch(/^[a-zA-Z0-9_]+(?:[.-][a-zA-Z0-9_]+)+$/)
    expect(value.trim(), key).toBeTruthy()
    expect(value, key).toBe(value.trim())
    expect(englishFallbacks[key], key).toBe(englishFallbacks[key].trim())
    expect(englishFallbacks[key]?.trim(), key).toBeTruthy()
    expect(englishFallbacks[key], key).not.toMatch(/\p{Script=Han}/u)
    expect(params(englishFallbacks[key]), key).toEqual(params(value))
  }
})

const previousErrors = [
  'ADMIN_PROTECTED', 'APPROVAL_REQUIRED', 'AUDIENCE_CHANGED', 'AUTH_REQUIRED', 'CAPTCHA_REQUIRED',
  'CREDENTIAL_ALREADY_ISSUED', 'CSRF_INVALID', 'CURRENT_PASSWORD_INVALID', 'DICTIONARY_OPTION_UNAVAILABLE',
  'DUPLICATE', 'DUPLICATE_KEY', 'ENDPOINT_NOT_OPEN', 'FILE_FORMAT_NOT_ALLOWED', 'FILE_PREVIEW_UNSUPPORTED',
  'FILE_TOO_LARGE', 'FILE_UNAVAILABLE', 'FORBIDDEN', 'GRANT_CONFIRMATION_REQUIRED', 'IDEMPOTENCY_CONFLICT',
  'IMPERSONATION_READ_ONLY', 'IMPORT_CONTENT_CHANGED', 'IMPORT_DEPENDENCY', 'INTERNAL_ERROR', 'INVALID_ARGUMENT', 'INVALID_CLIENT',
  'INVALID_CREDENTIALS', 'INVALID_DEPT_TREE', 'INVALID_IP_RULE', 'INVALID_LINK', 'INVALID_STATE', 'IP_NOT_ALLOWED',
  'METHOD_NOT_ALLOWED', 'NOT_FOUND', 'PASSWORD_CHANGE_REQUIRED', 'PERMISSION_DEPENDENCY', 'RATE_LIMIT_EXCEEDED',
  'REPEAT_SUBMIT', 'REQUEST_IN_PROGRESS', 'REQUEST_TOO_LARGE', 'RESOURCE_IN_USE', 'STORAGE_MOVE_REQUIRED', 'STORAGE_QUOTA_EXCEEDED',
  'TASK_ALREADY_RETRIED', 'TASK_ALREADY_RUNNING', 'TASK_NOT_RETRYABLE', 'TOO_MANY_ATTEMPTS', 'UNAVAILABLE', 'VERSION_CONFLICT',
]

const v1Errors = [
  'LOCAL_PASSWORD_UNAVAILABLE',
  'AUTH_PROVIDER_CONFIG_INVALID','AUTH_PROVIDER_IN_USE','AUTH_PROVIDER_UNAVAILABLE','EXTERNAL_AUTH_FAILED',
  'EXTERNAL_IDENTITY_CONFLICT','EXTERNAL_IDENTITY_UNBOUND','OAUTH_STATE_INVALID',
  'NOTIFICATION_TEMPLATE_VARIABLE_INVALID', 'REGION_CYCLE', 'REGION_AMAP_BUSY', 'REGION_AMAP_FAILED', 'REGION_AMAP_KEY_MISSING',
  'REGION_AMAP_LEVEL_INVALID', 'REGION_AMAP_REJECTED',
  'OPEN_BATCH_LIMIT', 'OPEN_DISABLED', 'OPEN_IDEMPOTENCY_REQUIRED', 'OPEN_MAINTENANCE',
  'OPEN_POLICY_INVALID', 'OPEN_REQUEST_CONFLICT', 'OPEN_RETRY_LIMIT',
  'GENERATOR_REFERENCE', 'TASK_DISABLED', 'TASK_RETRY_DENIED', 'TASK_SCHEDULE_INVALID',
  'PRINT_BINDING_INVALID', 'PRINT_NOT_PUBLISHED', 'PRINT_RETIRED', 'REPORT_DEFINITION_INVALID',
  'LOG_RETENTION_INVALID',
  'SPREADSHEET_INVALID',
  'EXPORT_LIMIT_EXCEEDED',
  'ACCOUNT_LOCKED',
  'TENANT_FEATURE_INVALID',
  'PROFILE_EMAIL_INVALID',
  'FILE_REFERENCED',
  'CACHE_GROUP_PROTECTED',
  'ROLE_MEMBERS_INVALID',
  'AVATAR_INVALID',
  'TENANT_PACKAGE_INACTIVE',
  'TENANT_PACKAGE_IN_USE',
  'NOTIFICATION_WEBHOOK_INVALID',
  'NOTIFICATION_TIME_ZONE_INVALID',
  'NOTIFICATION_REMINDER_INVALID',
  'NOTIFICATION_HOURS_INVALID',
  'NOTIFICATION_CHANNEL_REQUIRED',
  'NOTIFICATION_RULE_TYPE_INVALID',
  'OA_CATEGORY_INVALID', 'OA_FLOW_INVALID', 'OA_FORM_INVALID', 'OA_PRINT_INVALID',
  'OA_FIELD_INVALID', 'OA_ASSIGNEE_INVALID', 'OA_CONDITION_INVALID', 'OA_DEFINITION_UNAVAILABLE',
  'OA_DEFINITION_IN_USE', 'OA_INSTANCE_CLOSED', 'OA_TASK_CLOSED', 'OA_RETURN_INVALID',
  'OA_SIGN_INVALID', 'OA_DELEGATE_INVALID', 'OA_DELEGATE_OVERLAP', 'OA_REMIND_LIMITED',
  'OA_ACTION_DISABLED', 'OA_ATTACHMENT_INVALID', 'OA_BATCH_INVALID', 'OA_BINDING_INVALID',
  'OA_CLAIM_INVALID', 'OA_INTERVENTION_INVALID', 'OA_MENTION_INVALID', 'OA_SIGNATURE_REQUIRED',
  'OA_SLA_INVALID', 'OA_SUBPROCESS_INVALID', 'OA_TRANSFER_INVALID', 'OA_WEBHOOK_INVALID',
  'OPEN_API_BODY_TOO_LARGE',
  'OPEN_API_SECRET_ROTATION_REQUIRED',
  'OPEN_API_RATE_LIMITED',
  'OPEN_API_SCOPE_FORBIDDEN',
  'OPEN_API_APP_INACTIVE',
  'OPEN_API_REPLAY',
  'OPEN_API_TIMESTAMP_INVALID',
  'OPEN_API_SIGNATURE_INVALID',
  'MIGRATION_CONFLICT',
  'NOTIFICATION_TRANSITION_INVALID',
  'TASK_LOCK_UNAVAILABLE',
  'AUDIT_FILTER_INVALID',
  'CODEGEN_FIELD_INVALID',
  'CODEGEN_TABLE_INVALID',
  'DATASET_GRANT_INVALID',
  'DATASET_PROTECTED',
  'DATASET_SOURCE_UNSUPPORTED',
  'DATASET_UNAVAILABLE',
  'DOCUMENT_INVALID',
  'OPEN_API_LIMIT_INVALID',
  'OPEN_API_SCOPE_INVALID',
  'OPS_SELF_KICK',
  'PRINT_ORIENTATION_INVALID',
  'EXTERNAL_CHALLENGE_UNAVAILABLE', 'GRANT_REVIEW_REQUIRED', 'LINK_INVALID', 'MAIL_UNAVAILABLE',
  'MENU_IN_USE', 'ORG_ROOT_PROTECTED', 'SESSION_POLICY_DENIED',
  'REPORT_BUDGET_EXCEEDED',
  'REPORT_DISABLED',
  'TASK_RUNNING',
  'TASK_UNSUPPORTED',
  'FILE_EMPTY',
  'FILE_NAME_INVALID',
  'FILE_TOO_LARGE',
  'IMPORT_CHANGED',
  'IMPORT_DUPLICATE',
  'IMPORT_FORMAT_INVALID',
  'IMPORT_HAS_ERRORS',
  'IMPORT_KIND_INVALID',
  'IMPORT_REFERENCE_INVALID',
  'IMPORT_ROWS_INVALID',
  'IMPORT_TOKEN_INVALID',
  'LANGUAGE_IN_USE',
  'LANGUAGE_INVALID',
  'LANGUAGE_LAST_ACTIVE',
  'LANGUAGE_PROTECTED',
  'PARAMETER_INVALID',
  'PARAMETER_OVERRIDE_FORBIDDEN',
  'PARAMETER_PROTECTED',
  'STORAGE_DEFAULT_PROTECTED',
  'STORAGE_ENDPOINT_INVALID',
  'STORAGE_PATH_INVALID',
  'STORAGE_PROVIDER_INVALID',
  'STORAGE_UNAVAILABLE',
  'TRANSLATION_DUPLICATE',
  'TRANSLATION_INVALID',
  'EXPIRY_BUCKET_INVALID',
  'NOTICE_AUDIENCE_EMPTY',
  'NOTICE_AUDIENCE_INVALID',
  'NOTICE_CONTENT_CONFLICT',
  'NOTICE_OPTION_INVALID',
  'NOTICE_SCHEDULE_INVALID',
  'NOTICE_STATE_INVALID',
  'NOTICE_VERSION_REQUIRED',
  'NOTIFICATION_FILTER_INVALID',
  'NOTIFICATION_TARGET_INVALID',
  'SHORTCUT_INVALID',
  'CAPTCHA_REQUIRED', 'CAPTCHA_INVALID', 'CAPTCHA_EXPIRED',
  'REFRESH_TOKEN_REQUIRED', 'REFRESH_TOKEN_INVALID', 'REFRESH_TOKEN_EXPIRED',
  'CURRENT_PASSWORD_INVALID', 'DICT_ENUM_READ_ONLY', 'DICT_EXT_DATA_INVALID', 'DICT_ITEM_IN_USE',
  'DICT_ITEM_PROTECTED', 'DICT_OWNER_IMMUTABLE', 'DICT_OWNER_INVALID', 'DICT_SYSTEM_FORBIDDEN',
  'DICT_TENANT_FORBIDDEN', 'DICT_TYPE_IN_USE', 'DICT_TYPE_PROTECTED', 'DUPLICATE',
  'ENDPOINT_NOT_FOUND', 'FIELD_FORMAT_INVALID', 'FIELD_REQUIRED', 'FIELD_TOO_LONG',
  'FILE_PREVIEW_UNSUPPORTED','FILE_TRANSFER_INVALID','FILE_TRASH_EXPIRED','FILE_VISIBILITY_INVALID','LOGIN_WAIT','TEMPORARY_EXPIRED','PASSWORD_SCORE_INVALID','FLAG_INVALID', 'FORBIDDEN', 'INTERNAL_ERROR', 'LOGIN_FAILED',
  'MENU_EXTERNAL_URL_INVALID', 'MENU_HAS_CHILDREN', 'MENU_PARENT_CYCLE', 'MENU_PARENT_INVALID', 'MENU_PROTECTED',
  'MENU_ROUTE_INVALID', 'MENU_SCOPE_INVALID', 'MENU_TYPE_INVALID', 'METHOD_NOT_ALLOWED',
  'MODEL_VALIDATION_FAILED', 'NEW_PASSWORD_REQUIRED', 'NOT_FOUND', 'ORG_IN_USE',
  'ORG_PARENT_CYCLE', 'ORG_TYPE_INVALID', 'PAGE_INVALID', 'PAGE_SIZE_INVALID',
  'PASSWORD_CHANGE_REQUIRED', 'PASSWORD_LENGTH_INVALID', 'PASSWORD_UNCHANGED', 'PLATFORM_TENANT_PROTECTED',
  'POSITION_IN_USE', 'REQUEST_BODY_INVALID', 'REQUEST_ERROR', 'ROLE_CUSTOM_ORGS_REQUIRED',
  'ROLE_DISABLED', 'ROLE_GRANT_FORBIDDEN', 'ROLE_IN_USE', 'ROLE_ORG_INVALID',
  'ROLE_PERMISSION_EMPTY', 'ROLE_SCOPE_FORBIDDEN', 'ROLE_SCOPE_INVALID', 'ROLE_SELF_EDIT_FORBIDDEN',
  'SORT_FIELD_INVALID', 'SORT_ORDER_INVALID', 'STATUS_INVALID', 'TENANT_CONFIG_ID_DUPLICATE',
  'TENANT_CONFIG_ID_IMMUTABLE', 'TENANT_CONFIG_ID_INVALID', 'TENANT_CONNECTION_REQUIRED', 'TENANT_DB_TYPE_INVALID',
  'TENANT_DISABLED', 'TENANT_DUPLICATE', 'TENANT_EXPIRED', 'TENANT_HOST_INVALID',
  'TENANT_HOST_MISMATCH', 'TENANT_ISOLATION_CHANGE_NOT_ALLOWED', 'TENANT_RENEWAL_INVALID', 'TENANT_SLAVE_CONNECTIONS_INVALID',
  'TENANT_SQLITE_PATH_INVALID', 'TENANT_SQLITE_REPLICAS_UNSUPPORTED', 'TENANT_SWITCH_FORBIDDEN', 'TENANT_TYPE_INVALID',
  'TOO_MANY_REQUESTS', 'UNAUTHORIZED', 'UNSUPPORTED_MEDIA_TYPE', 'USER_ACCOUNT_TYPE_FORBIDDEN',
  'USER_EMPLOYEE_STATUS_INVALID', 'USER_EMPLOYMENT_TYPE_INVALID', 'USER_GENDER_INVALID', 'USER_ORG_DISABLED',
  'USER_PHONE_INVALID', 'USER_POSITION_DISABLED', 'USER_PROTECTED', 'VERSION_CONFLICT',
]
const businessErrors = [...new Set([...previousErrors, ...v1Errors])]

it('全部业务错误在中文保留具体原因，空白或缺失时用登记文案，英文优先本地译文', async () => {
  const keys = businessErrors.map(code => 'error.' + code)
  expect(v1Errors).toHaveLength(244)
  expect(keys).toHaveLength(281)
  expect(Object.keys(defaultTexts).filter(k => k.startsWith('error.')).sort()).toEqual(keys.sort())
  mocks.resource.mockResolvedValue({ direction: 'LTR', texts: {} })
  const message = '请给第 3 行指定上级部门 {field}'
  for (const locale of ['zh-CN', 'zh-Hant-TW', 'en-US']) {
    await activateLocale(locale)
    const english = locale === 'en-US'
    for (const code of businessErrors) {
      const key = 'error.' + code
      const details = { field: 'parent', max: 10, min: 1, retryAfter: 15 }
      const translated = t(key, details)
      expect(translated).not.toMatch(/\{[\w.-]+\}/)
      expect(resolveApiErrorMessage({ code, message, details }), code)
        .toBe(english ? translated : message)
      expect(resolveApiErrorMessage({ code, message: '  ', details }), code).toBe(translated)
      expect(resolveApiErrorMessage({ code, details }), code).toBe(translated)
    }
    expect(resolveApiErrorMessage({}), locale).toBe(t('client.failed'))
    expect(resolveApiErrorMessage({ code: 'NEW_CODE', message: 'Service detail' })).toBe('Service detail')
  }
})

it('已发布的错误译文支持结构化参数和继承键，中文具体原因优先级最高', async () => {
  mocks.resource.mockResolvedValue({ direction: 'LTR', fallbackKeys: ['error.NOT_FOUND'], texts: {
    'error.INVALID_ARGUMENT': 'Check row {row} ({field}).', 'error.NOT_FOUND': '未找到记录',
  } })
  const body = { code: 'INVALID_ARGUMENT', details: { row: 5, field: 'Name' }, message: '第五行缺少名称' }
  await activateLocale('en-US')
  expect(resolveApiErrorMessage(body)).toBe('Check row 5 (Name).')
  expect(resolveApiErrorMessage({ code: 'NOT_FOUND', message: '没有此部门' })).toBe(englishFallbacks['error.NOT_FOUND'])
  await activateLocale('zh-CN')
  expect(resolveApiErrorMessage(body)).toBe(body.message)
})

it('英文只替换已标明继承的界面键，自主发布的同名文案和新增业务键保持原样', async () => {
  const texts = {
    'common.cancel': '放弃本次操作', 'common.save': '保存', 'workspace.closeTab': 'Dismiss {title} 工作区',
    'billing.label': '账单', 'status.RECONFIRM': 'Review again',
  }
  mocks.resource.mockResolvedValueOnce({
    direction: 'LTR', fallbackCode: 'zh-CN', texts, fallbackKeys: ['billing.label', 'common.cancel'],
  })
  await activateLocale('en-US')
  expect(t('common.cancel')).toBe('Cancel')
  expect(t('common.save')).toBe('保存')
  expect(t('workspace.closeTab', { title: '华南' })).toBe('Dismiss 华南 工作区')
  expect(t('billing.label')).toBe('账单')
  expect(statusLabel('RECONFIRM')).toBe('Review again')
  expect(t('common.logout')).toBe(englishFallbacks['common.logout'])
  mocks.resource.mockResolvedValueOnce({
    direction: 'LTR', fallbackCode: 'zh-CN', texts: { ...texts, 'common.cancel': 'Discard' }, fallbackKeys: [],
  })
  await activateLocale(localeState.code)
  expect(t('common.cancel')).toBe('Discard')
  expect(t('common.save')).toBe('保存')
  mocks.resource.mockRejectedValueOnce(new Error('offline'))
  await activateLocale(localeState.code)
  expect(t('common.cancel')).toBe('Discard')
  expect(mocks.resource.mock.calls).toEqual([['en-US'], ['en-US'], ['en-US']])
})

it('仅在无内置语种主请求失败时加载默认包，过期响应不会覆盖新语种', async () => {
  let complete!: (value: unknown) => void
  mocks.resource.mockRejectedValueOnce(new Error('missing'))
    .mockReturnValueOnce(new Promise(resolve => { complete = resolve }))
    .mockRejectedValueOnce(new Error('offline'))
  const old = activateLocale('fr-FR')
  await Promise.resolve()
  expect(mocks.resource.mock.calls).toEqual([['fr-FR'], ['zh-CN']])
  await activateLocale('en-GB')
  complete({ direction: 'LTR', texts: { 'common.save': '自定义保存' } })
  await old
  expect(localeState.code).toBe('en-GB')
  expect(t('common.save')).toBe('Save')
  expect(mocks.resource).toHaveBeenCalledTimes(3)
})

it('五项公告徽章沿用原目录中的中英文', async () => {
  const codes = ['DRAFT', 'SCHEDULED', 'RECONFIRM', 'PUBLISHED', 'WITHDRAWN']
  mocks.resource.mockResolvedValue({ direction: 'LTR', texts: {} })
  await activateLocale('zh-CN')
  expect(codes.map(statusLabel)).toEqual(['草稿', '已预约', '待确认', '已发布', '已撤回'])
  await activateLocale('en-US')
  expect(codes.map(statusLabel)).toEqual(['Draft', 'Scheduled', 'To confirm', 'Published', 'Withdrawn'])
})

it('同名中文默认值仅在英文下回退，自定义混排、参数和未知业务键不改写', async () => {
  mocks.resource.mockResolvedValue({ direction: 'LTR', texts: {
    'workspace.closeTab': 'Close {title} 工作区', 'common.save': '保存', 'business.row': '来源 English',
  } })
  await activateLocale('en-US')
  expect(t('common.save')).toBe('Save')
  expect(t('workspace.closeTab', { title: '华东' })).toBe('Close 华东 工作区')
  expect(t('business.row')).toBe('来源 English')
  await activateLocale('zh-CN')
  expect(t('common.save')).toBe('保存')
})

it('uses the published tenant label verbatim and exposes the standard OSS translation key', async () => {
  mocks.resource.mockResolvedValueOnce({ code:'zh-CN', direction:'LTR', texts:{'space.TENANT':'租户'} })
  await activateLocale('zh-CN')
  expect(t('space.TENANT')).toBe('租户')
  expect(defaultTexts['storage.provider.OSS']).toBe('阿里云 OSS')
  expect(englishFallbacks['storage.provider.OSS']).toBe('Alibaba Cloud OSS')
})

it('共用状态与列操作响应英文资源更新，业务扩展值不进入界面翻译', async () => {
  mocks.resource.mockResolvedValue({ direction: 'LTR', texts: {
    'status.ENABLED': '已启用', 'status.DISABLED': 'Unavailable (暂停)', 'status.ORG': 'Do not substitute',
  } })
  await activateLocale('en-US')
  expect(statusLabel('ENABLED')).toBe('Enabled')
  expect(statusLabel('DISABLED')).toBe('Unavailable (暂停)')
  expect(statusLabel('SUCCESS')).toBe('Success')
  expect(statusLabel('ORG')).toBe('ORG')
  expect(statusLabel('自定义业务文案')).toBe('自定义业务文案')
  expect(t('table.moveUp', { name: '批次' })).toBe('Move 批次 up')
  mocks.resource.mockResolvedValue({ direction: 'LTR', texts: {} })
  await activateLocale('zh-CN')
  expect(statusLabel('SUCCESS')).toBe('成功')
})

it.each([
  ['zh-CN','员工账号','所属部门','开放API调用记录','导入账号','所属组织 / 岗位','开放 API 调用记录'],
  ['en-US','employee accounts','Department','Open API calls','Import accounts','Organization / Position','Open API call records'],
])('replaces only obsolete seeded defaults for %s', async (code, accounts, org, calls, title, column, heading) => {
  mocks.resource.mockResolvedValueOnce({ code, direction:'LTR', texts:{
    'imports.employees':accounts, 'accounts.department':org, 'openapi.callRecords.title':calls,
  } })
  await activateLocale(code)
  expect(t('imports.title',{kind:t('imports.employees')})).toBe(title)
  expect(t('accounts.department') + ' / ' + t('space.posName')).toBe(column)
  expect(t('openapi.callRecords.title')).toBe(heading)
  localeState.texts['accounts.department'] = 'Custom'
  expect(t('accounts.department')).toBe('Custom')
})

it('uses ID labels throughout the Chinese catalog and upgrades old published labels without touching custom text', async () => {
  expect(Object.values(defaultTexts).filter(text => text.includes('编号'))).toEqual([])
  const old = {
    'audit.logId':'日志编号', 'audit.traceId':'链路编号', 'monitor.tenantId':'租户编号', 'wave.operatorId':'操作人编号',
    'openapi.kid':'公钥编号 kid', 'wave.idEntry':'可输入目标编号后按回车添加', 'wave.secondary':'指定编号使用',
    'wave.confirmRevoke':'立即吊销密钥 {id}？此操作不可撤销。若为主密钥，需轮换后才能恢复无编号调用。',
    'file.id':'文件编号', 'monitor.audit':'审计中心', 'navigation.audit':'审计中心',
    'error.PRINT_BINDING_INVALID':'请检查打印绑定、布局或业务记录编号。',
  }
  mocks.resource.mockResolvedValueOnce({code:'zh-CN',direction:'LTR',texts:{...old,'audit.orgId':'自定义组织标识'}})
  await activateLocale('zh-CN')
  for (const key of Object.keys(old)) expect(t(key),key).toBe(defaultTexts[key])
  expect(t('audit.logId')).toBe('日志 ID')
  expect(t('audit.traceId')).toBe('链路 ID')
  expect(t('openapi.kid')).toBe('公钥 ID (kid)')
  expect(t('monitor.audit')).toBe('审计日志')
  expect(t('audit.orgId')).toBe('自定义组织标识')
  expect(resolveApiErrorMessage({code:'PRINT_BINDING_INVALID',message:old['error.PRINT_BINDING_INVALID']},'zh-CN'))
    .toBe('请检查打印绑定、布局或业务记录 ID。')
  expect(resolveApiErrorMessage({code:'PRINT_BINDING_INVALID',message:'自定义打印提示'},'zh-CN')).toBe('自定义打印提示')
})

it('updates only obsolete organization and tenant labels in seeded texts and enum options', async () => {
  mocks.resource.mockResolvedValueOnce({ direction:'LTR', texts:{
    'facet.dept':'部门', 'facet.allDepartments':'全部部门', 'facet.findDepartment':'查找部门',
    'permissions.custom':'自定义部门', 'departments.code':'部门编码',
    'imports.employeeHint':'按登录用户名识别员工。请先导入员工所属部门，再按部门编码填写模板。',
  } })
  await activateLocale('zh-CN')
  expect([t('facet.dept'),t('facet.allDepartments'),t('facet.findDepartment')]).toEqual(['组织架构','全部组织','搜索组织'])
  expect(t('departments.code')).toBe('组织编码')
  expect(t('imports.employeeHint')).toContain('账号所属组织，再按组织编码')
  expect(dictionaryLabel('tenant_type',{value:'1',label:'共享库(Id)'})).toBe('共享库（ID）')
  expect(dictionaryLabel('tenant_type',{value:2,label:'独立库(Db)'})).toBe('独立库（DB）')
  expect(dictionaryLabel('data_scope',{value:'5',label:'自定义部门'})).toBe('自定义组织')
  expect(t('permissions.chooseOrgs')).toBe('选择组织')
  expect(dictionaryLabel('data_scope',{value:5,label:'指定小组'})).toBe('指定小组')
  mocks.resource.mockResolvedValueOnce({ direction:'LTR', texts:{'permissions.custom':'Custom departments'} })
  await activateLocale('en-US')
  expect(dictionaryLabel('tenant_type',{value:1,label:'Shared database (Id)'})).toBe('Shared DB (ID)')
  expect(dictionaryLabel('data_scope',{value:5,label:'Custom departments'})).toBe('Custom organizations')
})
