import { isEnglish, localeState, t } from '../../configuration/composables/messageStore'
import { dateTime } from '../../../utils/displayFormatters'
import { defaultTexts } from '../../configuration/model/localeTexts'

const deviceLabels = { browser: 'monitor.browser', operatingSystem: 'monitor.operatingSystem' }
const networkLabels = { ipRegion: 'monitor.ipRegion', isIntranet: 'monitor.isIntranet' }
export const clientLabels = { ...deviceLabels, ...networkLabels }
export const clientWidths = { browser: 146, operatingSystem: 150, ipRegion: 176, isIntranet: 92 }
export const sessionClientLabels = { ...deviceLabels, ip: 'operations.onlineUsers.ip', ...networkLabels }
export const sessionClientWidths = { ...clientWidths, ip: clientWidths.ipRegion }

// 会话接口只应返回星号掩码。完整地址只能来自单次授权请求。
export function maskedSessionIp(ip?: string | null) {
  return ip?.includes('*') ? ip.trim() : ''
}

// 只处理展示副本。请求路径和审计摘要也可能带入资源主键，链路号单独原样显示。
const snowflake = /(?<![a-zA-Z0-9])\d{15,19}(?![a-zA-Z0-9])/g
export function logDisplayValue(key: string, value: unknown) {
  if (/^traceId$/i.test(key)) return value
  if (typeof value === 'string') return value.replace(snowflake, '—')
  if (typeof value === 'number' && /^\d{15,19}$/.test(String(value))) return '—'
  return value
}
export function logPath(path?: string | null) {
  return path?.trim().replace(snowflake, '{id}') || ''
}

const sourceLabels: Record<string,string> = { LIVE:'audit.online', ARCHIVE:'wave.archive', ALL:'common.allResults' }
export function sourceLabel(source?: string | null) {
  return source && Object.hasOwn(sourceLabels, source) ? t(sourceLabels[source]) : '—'
}
const logLabels: Record<string, string> = {
  SCHEDULED: 'audit.scheduled', MANUAL: 'monitor.manual', MANUAL_RETRY: 'operations.triggerRetry',
  OK: 'status.SUCCESS', SUCCESS: 'status.SUCCESS', FAILED: 'status.FAILURE', FAILURE: 'status.FAILURE', SKIPPED_LOCKED: 'monitor.skipped',
  INFO: 'audit.info', WARN: 'audit.warning', ERROR: 'audit.error',
  LOGIN: 'audit.login.title', OPERATION: 'audit.operations.title', RUNTIME: 'audit.runtime.title',
  AUDIT: 'task.auditCount', OPEN_API: 'task.openApiCount', TASK: 'task.taskCount',
}
export function logLevelTheme(level?: string | null) {
  return level === 'ERROR' ? 'danger' : level === 'WARN' ? 'warning' : 'primary'
}
export function logLabel(value?: string | null) {
  if (value && Object.hasOwn(logLabels, value)) return t(logLabels[value])
  return value && /^[A-Z][A-Z0-9_]+$/.test(value) ? '—' : readable(value)
}
export function logParts(...parts: (string | number | null | undefined)[]) {
  return parts.map(part => String(part ?? '').trim()).filter(Boolean).join(' · ') || '—'
}
export function requestTarget(method?: string | null, path?: string | null) {
  return [method?.trim(),logPath(path)].filter(Boolean).join(' ')
}

export function taskOutcome(status?:string|null) {
  switch (status) {
    case 'OK':
    case 'SUCCESS': return {tone:'success', label:'status.SUCCESS'} as const
    case 'ERROR':
    case 'FAILED':
    case 'FAILURE': return {tone:'danger', label:'status.FAILURE'} as const
    case 'RUNNING': return {tone:'primary', label:'operations.running'} as const
    case 'SKIPPED_LOCKED': return {tone:'warning', label:'monitor.skipped'} as const
    default: return undefined
  }
}

const taskKey = (code: string) => 'operations.task.' + code
export function taskLabel(code?: string | null, name?: string) {
  if (name && name !== code) return readable(name)
  return code ? t(taskKey(code), {}, '—') : '—'
}

const actions: Record<string, string> = {
  LIST:'oa.list', AVAILABLE:'oa.available', VERSIONS:'oa.versionHistory', VERSIONDETAIL:'oa.versionDetail',
  STARTFORM:'oa.startForm', FIELDS:'oa.fields', OPTIONS:'oa.options', START:'oa.start', RESUBMIT:'oa.resubmit',
  WITHDRAW:'oa.withdraw', REMIND:'oa.remind', PRINT:'printing.print', APPROVE:'oa.approve', REJECT:'oa.reject',
  RETURNNODES:'oa.returnNodes', RETURN:'oa.return', TRANSFER:'oa.transfer', DELEGATE:'oa.delegate',
  ADDBEFORE:'oa.add-before', ADDAFTER:'oa.add-after', REMOVESIGN:'oa.remove-sign', SENDCOPIES:'oa.cc',
  COPIES:'oa.copies', COPYDETAIL:'oa.copyDetail', READCOPY:'oa.markRead',
  ADD_BEFORE:'oa.add-before', ADD_AFTER:'oa.add-after', REMOVE_SIGN:'oa.remove-sign', CC:'oa.cc', CC_READ:'oa.ccRead',
  RESUME:'oa.resume', BRANCH:'oa.branchTaken', AUTO_PASS:'oa.autoPass', AUTO_DELEGATE:'oa.autoDelegate',
  APPROVED:'oa.state.APPROVED', REJECTED:'oa.state.REJECTED', WITHDRAWN:'oa.state.WITHDRAWN',
  PREVIEWROUTE:'oa.previewRoute', CLONE:'oa.clone', DELIVERIES:'oa.deliveries', CLAIM:'oa.claim', UNCLAIM:'oa.unclaim',
  BATCHAPPROVE:'oa.batchApprove', EVIDENCE:'oa.evidence', COMMENTS:'oa.comments', COMMENT:'oa.addComment',
  FORCETRANSFER:'oa.intervention.force-transfer', FORCE_TRANSFER:'oa.intervention.force-transfer',
  TERMINATE:'oa.intervention.terminate', TERMINATED:'oa.state.TERMINATED', JUMP:'oa.intervention.jump', STATISTICS:'oa.statistics',
  AUTO_APPROVE:'oa.timeout.AUTO_APPROVE', AUTO_REJECT:'oa.timeout.AUTO_REJECT', AUTO_SKIP:'oa.autoSkip',
  TIMEOUT:'oa.event.TIMEOUT', ESCALATE:'oa.timeout.ESCALATE', SUB_START:'oa.subStart', SUB_END:'oa.subEnd', SUB_REJECT:'oa.subReject',
  LOGIN:'identity.login.submit', LOGOUT:'common.logout', CHANGE_TENANT:'space.switch', REFRESH:'common.refresh',
  RESET:'accounts.resetCredentials', READALL:'messages.readAll', REGION_AMAP_SYNC:'regions.sync',
  CREATE:'common.add', UPDATE:'common.edit', DELETE:'common.delete', SETSTATUS:'common.status',
  SAVE:'common.save', EXPORT:'common.export', PUBLISH:'common.publish', DETAIL:'common.detail',
  VERIFY:'audit.verifyCaptcha', VERIFYPASSWORD:'audit.verifyPassword', PREFER:'audit.setLanguage',
  ADDITEM:'dictionary.addItem', UPDATEITEM:'dictionary.editItem', DELETEITEM:'audit.deleteItem',
  ADDTYPE:'dictionary.addType', UPDATETYPE:'dictionary.editType', DELETETYPE:'audit.deleteType',
  USERSTATUS:'audit.userStatus', ORGSTATUS:'audit.orgStatus', ROLESTATUS:'audit.roleStatus',
  POSITIONSTATUS:'audit.positionStatus', PACKAGESTATUS:'audit.packageStatus',
  PREVIEW:'common.preview', PREVIEWEDIT:'audit.previewEdit', QUERY:'openapi.query', UPDATEFEATURES:'audit.updateFeatures',
  SYNC:'audit.sync', IMPORT:'audit.import', TRIGGER:'audit.manualTrigger', STATUS:'audit.statusChange',
  BATCH:'audit.batchTranslations', SELECT:'storage.setDefault', SYNCAMAP:'regions.sync',
  RENDER:'wave.render', REMOVE:'common.delete',
  // 身份、组织、租户与个人设置
  CHANGEPASSWORD:'profile.password', FORGOT:'wave.sendLink', RECOVER:'wave.recover',
  BIND:'profile.verify', CONFIRM:'wave.confirmMail', BINDDIRECTORY:'authx.bindLdap', UNBIND:'authx.unbind',
  LDAPLOGIN:'authx.directory', AUTHORIZE:'common.grant', OAUTHCALLBACK:'audit.externalAuthResource',
  DISCONNECT:'operations.onlineUsers.end', ASSIGN:'accounts.assignRoles', UNLOCK:'accounts.unlock',
  MERGE:'wave.merge', RENEW:'space.renew', RESETADMIN:'wave.resetAdmin', PLAN:'audit.expiryPlanEntity',
  UPLOADBACKGROUND:'site.loginBackground', SHORTCUTS:'dashboard.shortcuts',
  // 公告、消息、字典、文件与运维操作
  TRANSLATIONS:'menus.translations', SCHEDULE:'notice.schedule', CANCELSCHEDULE:'notice.cancelSchedule',
  CONFIRMRECEIPT:'notice.confirmReceipt', CONFIGURE:'wave.draftPolicy', READ:'messages.markRead',
  TEST:'authx.test', RETIRE:'wave.retire', GRANTS:'reports.tenantGrant', EDIT:'common.edit', SET:'wave.tenantLanguages',
  UPLOAD:'common.upload', RESTORE:'files.restoreFile', RESTOREBATCH:'files.restoreFile',
  PURGE:'files.erase', PURGEBATCH:'files.erase', ROTATE:'integrations.rotate', ISSUE:'wave.keyIssue',
  REVOKE:'openapi.revokeNow', UPDATEDEFAULTS:'wave.apiDefaults', ARCHIVE:'monitor.archiveNow',
  REVEALIP:'audit.revealIp', EXPORTLOGS:'common.export', CLEAR:'appearance.clear', KICK:'operations.onlineUsers.end',
  RETRY:'wave.retry', COMMIT:'imports.commit', ERRORS:'imports.downloadErrors',
  // ApiGuard 也记录返回服务器错误的查询操作。
  MINE:'oa.list', GET:'common.detail', MINEDETAIL:'common.detail', MANAGED:'common.detail',
  RECEIPTS:'notice.viewReceipts', DOWNLOAD:'common.download', ATTACHMENTPREVIEW:'common.preview',
  DEFAULTS:'operations.defaultValue', PUBLISHPREVIEW:'wave.audienceCheck', UNREAD:'dashboard.unread',
  SUMMARY:'common.view', PENDING:'workbench.open', LIMITS:'common.view', BINDINGS:'wave.binding',
  TENANTS:'workspace.tenantsList', ALL:'oa.list', TYPES:'facet.types', TYPEDETAIL:'common.detail',
  ITEMS:'configuration.dictionaryItems.title', ITEM:'common.detail', ACTIVE:'localization.enabled',
  BUNDLE:'bundle.effective', DRAFT:'status.DRAFT', SELECTED:'wave.tenantLanguages', PREFERENCE:'profile.preference',
  GRANTABLE:'menus.permission', SYNCSTATUS:'common.status', TABLES:'facet.tables', IMPORTED:'wave.catalog',
  TRASH:'wave.trash', TRANSFEROPTIONS:'files.transferTitle', KEYS:'wave.keys', ENDPOINTS:'integrations.catalog',
  CALLS:'openapi.callRecords.title', ATTEMPTS:'openapi.attempts', BATCHES:'wave.batches',
  ORGS:'openapi.organizations', USERS:'openapi.accounts', POLICIES:'wave.policy', LOGS:'openapi.queryLog',
  CORRELATIONS:'operations.correlations.title', HEALTH:'monitor.title', GROUPS:'operations.cache.categories',
  DOCS:'apiDocumentation.interfaces.title', LIVE:'monitor.title', READY:'monitor.title', OVERVIEW:'operations.tasks.title',
  ONLINE:'workbench.onlineSessions', TASKS:'monitor.tasks', EXECUTION:'common.detail', REPLAY:'wave.replay',
  ONLINEDETAIL:'wave.session', INSTANCES:'operations.instances.title', INSTANCE:'operations.instance',
  PERFORMANCE:'operations.metrics.title', TEMPLATE:'settings.template', TREE:'openapi.organizations',
  POSITIONS:'positions.all', POSITIONOPTIONS:'positions.all', POSITIONDETAIL:'common.detail',
  LEADEROPTIONS:'space.managerUserId', ROLEDETAIL:'organization.roleDetail.title', EMPLOYEES:'openapi.accounts',
  MEMBERS:'audit.roleMembersResource', CANDIDATES:'oa.options', HISTORY:'insights.history',
  BRAND:'site.settings', CAPTCHA:'identity.login.captcha', ME:'platform.users.self', SWITCHABLE:'space.switch',
  SESSIONS:'accounts.sessions', DEPARTMENT:'workbench.onlineSessions', PROVIDERS:'authx.sources',
  PROFILE:'profile.details', AVATAR:'profile.avatar', LOGO:'site.logo', BACKGROUND:'site.loginBackground',
  MENUS:'space.menuIds', CURRENT:'platform.packages.bound', CHANGE:'space.changes',
  // 签名开放接口与后台操作共享业务词条。
  OPENTENANTNOTICEMANAGELIST:'oa.list', OPENTENANTNOTICEMANAGEDETAIL:'common.detail',
  OPENTENANTNOTICEUPDATE:'notice.editTitle', OPENTENANTNOTICEPUBLISH:'notice.publishNow',
  OPENTENANTNOTICESCHEDULE:'notice.schedule', OPENTENANTNOTICECANCEL:'notice.cancelSchedule',
  OPENTENANTNOTICEWITHDRAW:'notice.withdraw', OPENTENANTNOTICEDELETE:'common.delete',
  OPENTENANTNOTICERECEIPTS:'notice.viewReceipts', OPENTENANTNOTICEUPLOAD:'common.upload',
  OPENTENANTNOTICEATTACHMENTDOWNLOAD:'common.download', OPENMESSAGESREAD:'messages.viewAll',
  OPENSYSTEMTENANTOVERVIEW:'workbench.home.title', OPENPRINTSRENDER:'wave.render', OPENREPORTSQUERY:'openapi.query',
  OPENTENANTDICTIONARYLIST:'facet.types', OPENTENANTDICTIONARYDETAIL:'common.detail',
  OPENTENANTDICTIONARYCREATE:'dictionary.addType', OPENTENANTDICTIONARYUPDATE:'dictionary.editType',
  OPENTENANTDICTIONARYDELETE:'audit.deleteType', OPENTENANTDICTIONARYITEMLIST:'configuration.dictionaryItems.title',
  OPENTENANTDICTIONARYITEMCREATE:'dictionary.addItem', OPENTENANTDICTIONARYITEMUPDATE:'dictionary.editItem',
  OPENTENANTDICTIONARYITEMDELETE:'audit.deleteItem', OPENDICTSREAD:'configuration.dictionaries.title',
  OPENLANGUAGESREAD:'localization.enabled', OPENMENUSREAD:'space.menuIds', OPENTENANTPARAMETERLIST:'oa.list',
  OPENTENANTPARAMETERUPDATE:'common.edit', OPENTENANTFILELIST:'oa.list', OPENTENANTFILETRASH:'wave.trash',
  OPENTENANTFILEUPLOAD:'files.add', OPENTENANTFILEDOWNLOAD:'common.download', OPENTENANTFILETRANSFER:'files.transfer',
  OPENTENANTFILEREMOVE:'common.delete', OPENTENANTFILERESTORE:'files.restoreFile', OPENTENANTFILEPURGE:'files.erase',
  OPENSYSTEMLOGLOGINLIST:'audit.login.title', OPENSYSTEMLOGOPERATIONLIST:'audit.operations.title',
  OPENTENANTAUDITLOGINLIST:'audit.login.title', OPENTENANTAUDITOPERATIONLIST:'audit.operations.title',
  OPENTENANTAUDITLOGINDETAIL:'common.detail', OPENTENANTAUDITOPERATIONDETAIL:'common.detail',
  OPENTENANTAUDITLOGINEXPORT:'common.export', OPENTENANTAUDITOPERATIONEXPORT:'common.export',
  OPENTENANTDEPARTMENTCREATE:'common.add', OPENTENANTDEPARTMENTUPDATE:'common.edit',
  OPENTENANTDEPARTMENTSTATUS:'audit.orgStatus', OPENTENANTDEPARTMENTMERGE:'wave.merge',
  OPENTENANTDEPARTMENTDELETE:'common.delete', OPENPOSITIONSREAD:'positions.all',
  OPENTENANTEMPLOYEEDETAIL:'organization.userDetail.title', OPENTENANTEMPLOYEECREATE:'common.add',
  OPENTENANTEMPLOYEEUPDATE:'accounts.edit', OPENTENANTEMPLOYEESTATUS:'audit.userStatus',
  OPENTENANTEMPLOYEEBATCHTRANSFER:'wave.transfer', OPENTENANTROLELIST:'workspace.rolesList',
  OPENTENANTROLEDETAIL:'organization.roleDetail.title', OPENTENANTROLECREATE:'common.add',
  OPENTENANTROLEUPDATE:'common.edit', OPENTENANTROLEDELETE:'roles.delete',
  OPENSYSTEMTENANTGRANTSREAD:'platform.featureGrants.title', OPENSYSTEMTENANTGRANTSWRITE:'audit.updateFeatures',
  OPENSYSTEMTENANTGRANTSHISTORY:'platform.grantHistory.title', OPENSYSTEMTENANTLIST:'workspace.tenantsList',
  OPENSYSTEMTENANTDETAIL:'platform.tenantDetails.title', OPENSYSTEMTENANTCREATE:'platform.createTenant.title',
  OPENSYSTEMTENANTUPDATE:'common.edit', OPENSYSTEMTENANTSTATUS:'audit.statusChange',
}
// 同名控制器方法的业务含义可能不同，例如公告预约与任务调度。
const scopedActions: Record<string, string> = {
  'Archive.RESET':'workspace.reset', 'Parameters.RESET':'workspace.reset', 'Languages.RESET':'workspace.reset',
  'Languages.RESTORE':'workspace.reset', 'ReportDatasets.RESET':'workspace.reset', 'NotificationTemplates.RESET':'workspace.reset',
  'NotificationRules.RESET':'workspace.reset', 'Operations.RESETTASK':'workspace.reset', 'OpenPolicies.RESETDEFAULTS':'workspace.reset',
  'OpenPolicies.RESET':'workspace.reset', 'Dict.RESETITEM':'workspace.reset', 'Regions.RESET':'workspace.reset',
  'Operations.SCHEDULE':'operations.schedule.edit', 'Operations.LOGS':'operations.history.title',
  'NotificationRules.TEST':'notificationRules.test', 'Storage.TEST':'storage.test',
  'OpenPolicies.DEFAULTS':'wave.apiDefaults', 'Monitoring.KEYS':'wave.inspectKeys', 'Monitoring.CLEAR':'operations.cache.clear',
  'EmployeeAccount.CLEAR':'profile.clear', 'EmployeeAccount.UPLOAD':'profile.upload', 'EmployeeAccount.READ':'profile.avatar',
  'Profiles.CLEAR':'profile.clear', 'Profiles.UPLOAD':'profile.upload', 'ExternalAuth.BINDINGS':'authx.bindings',
  'Files.TRANSFER':'files.transfer', 'Rbac.TRANSFER':'wave.transfer', 'SiteSettings.UPLOAD':'site.logo',
  'RoleMembers.HISTORY':'wave.lockHistory', 'TenantPackages.HISTORY':'platform.grantHistory.title',
  'RoleMembers.REMOVE':'roles.users.revokeMany', 'Notices.WITHDRAW':'notice.withdraw', 'Notices.DEFAULTS':'wave.draftPolicy',
  'Notices.APPROVE':'notice.approve', 'Notices.PUBLISH':'notice.publishNow',
  'OpenDirectory.ITEMS':'common.detail', 'Devtools.AVAILABLE':'facet.tables',
}
export function actionLabel(action?: string | null, resource?: string | null) {
  if (action && resource) {
    const key = scopedActions[resource + '.' + action]
    if (key) return t(key)
    if (action === 'READ' && resource !== 'Notifications') return t('common.view')
  }
  if (action && Object.hasOwn(actions, action)) return t(actions[action])
  const match = action?.match(/^(ADD|EDIT|DELETE)(USER|ORG|POSITION|ROLE)$/)
  if (!match) return logLabel(action)
  const verb = t(match[1] === 'ADD' ? 'common.add' : match[1] === 'EDIT' ? 'common.edit' : 'common.delete')
  return [verb, changeLabel(match[2] === 'ORG' ? 'Organization' : match[2], true)].join(isEnglish(localeState.code) ? ' ' : '')
}

const controllers: Record<string, string> = {
  OaDefinitions:'menu.oa.definitions', OaInstances:'oa.instance', OaTasks:'menu.oa.tasks', OaDelegates:'oa.delegates',
  Organizations:'organization.departments.title', Rbac:'navigation.organization', Menus:'menus.title',
  Tenants:'platform.tenants.title', TenantPackages:'platform.packages.title', Files:'settings.files',
  Parameters:'settings.parameters', NotificationRules:'notificationRules.title', NotificationTemplates:'templates.title',
  Regions:'regions.title', Audit:'monitor.audit',
  Auth:'audit.authResource', Account:'common.account', AuthProviders:'authx.sources',
  Dict:'configuration.dictionaries.title', LanguageTexts:'settings.translations', Languages:'localization.system.title',
  ContentTranslations:'localization.content', Storage:'platform.storage', Preferences:'workspace.preferences',
  OpenApps:'openapi.apps.title', OpenPolicies:'openapi.settings.title', Exports:'common.export',
  Reports:'insights.reports', PrintTemplates:'printing.templates.title',
  Notices:'openapi.moduleNotice', Devtools:'audit.devtoolsResource', Operations:'audit.operationsResource',
  FormSchemas:'audit.formSchemaEntity', Profiles:'profile.details', SiteSettings:'site.settings',
  EmployeeAccount:'organization.users.title', ExternalAuth:'audit.externalAuthResource', RoleMembers:'audit.roleMembersResource',
  Imports:'settings.import', Notifications:'workspace.notifications', Workbench:'workbench.home.title',
  ReportDatasets:'reports.datasets.title', ReminderSettings:'wave.reminders', Monitoring:'monitor.title',
  Archive:'operations.task.log_archive', OpenDirectory:'integrations.catalog', OpenGateway:'audit.openGatewayResource',
  SignedAuditLogs:'monitor.audit', SignedParameters:'settings.parameters',
}
export function resourceLabel(resource?: string | null) {
  if (!resource || Object.hasOwn(defaultTexts, taskKey(resource))) return taskLabel(resource)
  return readable(changeLabel(resource, true))
}

const entityKeys: Record<string, string> = {
  oadefinition:'oa.workflow', oainstance:'oa.instance', oanode:'oa.step', oaversion:'oa.processVersion',
  oatask:'oa.task', oarecord:'oa.records', oacc:'business.OA_CC', oadelegate:'oa.delegates',
  oacomment:'oa.comments', oadelivery:'oa.deliveries',
  user: 'audit.userEntity', role: 'audit.roleEntity', roleorg: 'audit.roleOrgEntity',
  userorganization: 'audit.userOrgEntity', userrole: 'audit.userRoleEntity', userposition: 'audit.userPositionEntity',
  organization: 'audit.organizationEntity', position: 'space.posName', fileobject: 'audit.fileEntity', menu: 'audit.menuEntity',
  tenant: 'space.tenant', tenantpackage: 'platform.packages.label', dicttype: 'facet.types',
  dictitem: 'configuration.dictionaryItems.title', notice: 'openapi.moduleNotice', authprovider: 'audit.authProviderEntity',
  notificationrule: 'notificationRules.title', notificationtemplate: 'templates.title', region: 'regions.title',
  parameter: 'settings.parameters', storageconfig: 'storage.title', scheduledtask: 'monitor.tasks',
  logarchivesetting: 'audit.archiveTitle', tenantfeaturegrant: 'platform.featureGrants.title',
  tenantfeaturegranthistory: 'platform.grantHistory.title', reportdefinition: 'audit.reportEntity',
  printtemplate: 'audit.printTemplateEntity', printtemplateversion: 'audit.printVersionEntity',
  openapiapp: 'audit.openAppEntity', userpreference: 'audit.preferenceEntity',
  applicationkey: 'wave.keys', endpointpolicy: 'wave.policy', opendefaults: 'wave.apiDefaults',
  language: 'common.language', interfacepack: 'localization.texts', langtext: 'localization.content', rolemenu: 'space.menuIds',
  generatortable: 'audit.generatorTableEntity', formschema: 'audit.formSchemaEntity',
  reportdataset: 'reports.dataset', reportdatasetgrant: 'reports.grants.title',
  useridentity: 'authx.bindings', usershortcut: 'dashboard.shortcuts', lockhistory: 'wave.lockHistory',
  accountchallenge: 'audit.accountChallengeEntity', notification: 'workspace.notifications',
  noticeread: 'audit.noticeReadEntity', noticereceipt: 'business.NOTICE_RECEIPT',
  expiryplan: 'audit.expiryPlanEntity', expirydelivery: 'audit.expiryDeliveryEntity',
  openapicalllog: 'openapi.callRecords.title', opencallitem: 'openapi.batch', openrequest: 'audit.openRequestEntity',
}
const fieldKeys: Record<string, string> = {
  definitionid:'oa.workflow', processname:'oa.workflow', processversion:'oa.processVersion', processversionid:'oa.processVersion',
  formid:'oa.form', formversion:'oa.formVersion', printtemplateid:'oa.template', printtemplateversionid:'oa.template',
  instanceid:'oa.instance', serialno:'oa.serialNo', initiatorid:'oa.initiator', initiatorname:'oa.initiator',
  taskid:'oa.task', nodekey:'oa.step', nodename:'oa.step', targetnodekey:'oa.targetNode', targetuserid:'oa.targetUser',
  assigneeid:'oa.assignee', assigneename:'oa.assignee', originaluserid:'oa.originalUser', batchid:'oa.batch',
  recipientid:'oa.recipient', agentid:'oa.agent', comment:'oa.comment', startsat:'oa.startsAt', endsat:'oa.endsAt',
  activatedat:'oa.activatedAt', finishedat:'oa.finishedAt', remindedat:'oa.remindedAt',
  bindingmode:'oa.bindingMode', businesstype:'oa.businessType', businesskey:'oa.businessKey', detailroute:'oa.detailRoute',
  parentinstanceid:'oa.parentInstance', parentnodekey:'oa.parentNode', parenttaskid:'oa.task', claimstate:'oa.claimState',
  claimedat:'oa.claimedAt', dueat:'oa.dueAt', timeoutat:'oa.timeoutAt', attachmentids:'oa.evidence', signaturefileid:'oa.signature',
  targetusername:'oa.targetUser', recipientname:'oa.recipient', mentions:'oa.mention', mentionuserids:'oa.mention',
  eventtype:'oa.hookEvents', attempts:'oa.attempts', lastattemptat:'oa.lastAttempt', nextattemptat:'oa.nextAttempt',
  lastresult:'common.result', eventhistory:'oa.deliveryHistory', publishedversion:'oa.publishedVersion',
  kind:'common.category', action:'common.actions', content:'settings.STRING', reason:'common.reason',
  parentid: 'departments.parent', sortno: 'common.sortOrder', isdeleted: 'audit.deletedField',
  posid: 'editor.primaryPosition', posids: 'space.posName', orgid: 'accounts.department', orgtype: 'space.orgType',
  extraorgids: 'space.extraOrgIds', owneruserid: 'audit.ownerField', leaderuserid: 'wave.leader', leadername: 'wave.leader',
  status: 'common.status', enabled: 'audit.enabledField', roleids: 'space.roleIds', roleid: 'audit.roleEntity',
  name: 'common.name', code: 'common.code', userid: 'audit.userEntity', title: 'space.title', remark: 'platform.remark',
  realname: 'space.realName', username: 'common.username', account: 'audit.userEntity', phone: 'profile.phone',
  email: 'common.email', gender: 'profile.gender', employeestatus: 'space.employeeStatus', datascope: 'space.dataScope',
  tenantid: 'space.tenant', packageid: 'platform.packages.label', menutype: 'space.menuType', superadminonly: 'menus.superAdminOnly',
  isdefault: 'dictionary.isDefault', visibility: 'wave.visibility', cronexpression: 'operations.schedule.cron',
  misfirepolicy: 'audit.misfire', expiretime: 'space.expireTime', revokedat: 'openapi.revokedAt', isprimary: 'wave.primaryKey',
  expiresat: 'space.expireTime', maintenance: 'wave.maintenance', ratelimitpermin: 'openapi.requestRate',
  defaultkeyid: 'wave.primaryKey', recordmode: 'openapi.logMode', batchlimit: 'wave.batchLimit', retrylimit: 'wave.retryLimit',
  idempotencyminutes: 'wave.window', keylifetimedays: 'wave.lifetime', auditretentiondays: 'monitor.auditDays',
  runtimeretentiondays: 'monitor.runtimeDays', taskretentiondays: 'wave.taskDays', openapiretentiondays: 'wave.openDays',
  autoarchiveenabled: 'monitor.autoArchive',
  routepath: 'space.routePath', permissioncode: 'space.permissionCode', visible: 'space.visible', menuids: 'space.menuIds',
}
function normalized(key: string) {
  return key?.replaceAll('_', '').toLowerCase()
}
export function changeLabel(key: string, entity = false, type?: string) {
  if (entity && Object.hasOwn(controllers, key)) return t(controllers[key])
  const name = normalized(key)
  if (!entity && name === 'parentid' && type && normalized(type) !== 'organization') return t('space.parentId')
  const keys = entity ? entityKeys : fieldKeys
  return Object.hasOwn(keys, name) ? t(keys[name], {}, key) : key
}
export function logDateTime(display:unknown) {
  if (typeof display === 'string' && /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:\d{2})?$/.test(display)) return dateTime(display)
}
export function changeValue(field: string, value: unknown, label?: string) {
  const key = normalized(field)
  if (key === 'traceid') return String(value ?? '').trim() || '—'
  const display = label?.trim() || value
  const timestamp = logDateTime(display)
  if (timestamp) return timestamp
  if (typeof label === 'string' && label.trim()) return readable(label)
  if (/(?:^id|Id|ID|_id)s?$/.test(field) && (Array.isArray(value) || /^\d+$/.test(String(value).trim()))) return '—'
  if (key === 'status') {
    if (value === 1 || value === '1') return t('common.enable')
    if (value === 2 || value === '2') return t('common.disable')
    if (typeof value === 'string' && Object.hasOwn(defaultTexts, 'oa.state.' + value)) return t('oa.state.' + value)
    if (typeof value === 'string' && Object.hasOwn(defaultTexts, 'oa.delivery.' + value)) return t('oa.delivery.' + value)
  }
  const group = oaFields[key]
  if (group && typeof value === 'string' && Object.hasOwn(defaultTexts, group + value)) return t(group + value)
  if (key === 'action' && typeof value === 'string') return actionLabel(value)
  if (typeof value === 'boolean') return t(value ? 'common.yes' : 'common.no')
  return readable(value)
}
const oaFields:Record<string,string> = {
  kind:'oa.kind.', bindingmode:'oa.binding.', claimstate:'oa.claim.', eventtype:'oa.event.', nodetype:'oa.node.',
}
export function readable(value:unknown) {
  const text = typeof value === 'object' && value !== null
    ? JSON.stringify(value, logDisplayValue) : String(logDisplayValue('', value) ?? '').trim()
  return !text || /^\{\s*\}$/.test(text) ? '—' : text
}
export function changes(raw?: string | null) {
  if (!raw) return []
  try {
    const rows: unknown = JSON.parse(raw)
    if (Array.isArray(rows)) return rows.filter(row => typeof row?.field === 'string')
      .map(({ entity, field, before, after, entityLabel, beforeLabel, afterLabel }) => ({
        entity, field, before, after, entityLabel: entityLabel ? readable(entityLabel) : undefined, beforeLabel, afterLabel,
      }))
  } catch { /* Older entries may lack structured changes. */ }
  return []
}
