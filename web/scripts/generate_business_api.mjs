/** 工具 --> 从 Springdoc 提取业务工具、导入、运维与文件预览的实际 HTTP 契约。 */
import { readFile, writeFile } from 'node:fs/promises'
import { resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { recordEntries, renderer } from './generate_employee_api.mjs'

const excel = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
const targets = [
  ['listStorageConfigs', 'get', '/api/platform/storage-configs'],
  ['createStorageConfig', 'post', '/api/platform/storage-configs', 'json', '201'],
  ['updateStorageConfig', 'put', '/api/platform/storage-configs/{id}'],
  ['deleteStorageConfig', 'delete', '/api/platform/storage-configs/{id}', 'void', '204'],
  ['defaultStorageConfig', 'post', '/api/platform/storage-configs/{id}/default'],
  ['testStorageConfig', 'post', '/api/platform/storage-configs/{id}/test'],
  ['exportEmployees', 'get', '/api/tenant/users/export', 'blob', '200', excel],
  ['exportTenantRoles', 'get', '/api/tenant/roles/export', 'blob', '200', excel],
  ['exportPositions', 'get', '/api/tenant/positions/export', 'blob', '200', excel],
  ['exportDepartments', 'get', '/api/tenant/depts/export', 'blob', '200', excel],
  ['exportDictionaryItems', 'get', '/api/tenant/dict-types/{typeId}/items/export', 'blob', '200', excel],
  ['exportTenantParams', 'get', '/api/tenant/params/export', 'blob', '200', excel],
  ['exportTenantDefaults', 'get', '/api/platform/tenant-settings/defaults/export', 'blob', '200', excel],
  ['exportTenants', 'get', '/api/platform/tenants/export', 'blob', '200', excel],
  ['exportPlatformUsers', 'get', '/api/platform/users/export', 'blob', '200', excel],
  ['exportPlatformRoles', 'get', '/api/platform/roles/export', 'blob', '200', excel],
  ['exportTenantPackages', 'get', '/api/platform/tenant-packages/export', 'blob', '200', excel],
  ['getPlatformProfile', 'get', '/api/platform/account/profile'],
  ['updatePlatformProfile', 'put', '/api/platform/account/profile'],
  ['uploadPlatformAvatar', 'post', '/api/platform/account/avatar'],
  ['clearPlatformAvatar', 'delete', '/api/platform/account/avatar', 'void', '204'],
  ['getPlatformUserAvatar', 'get', '/api/platform/users/{id}/avatar', 'blob', '200', 'image/png'],
  ['uploadPlatformUserAvatar', 'post', '/api/platform/users/{id}/avatar'],
  ['clearPlatformUserAvatar', 'delete', '/api/platform/users/{id}/avatar', 'void', '204'],
  ['getPersonalProfile', 'get', '/api/tenant/account/profile'],
  ['updatePersonalProfile', 'put', '/api/tenant/account/profile'],
  ['uploadPersonalAvatar', 'post', '/api/tenant/account/avatar'],
  ['clearPersonalAvatar', 'delete', '/api/tenant/account/avatar', 'void', '204'],
  ['getEmployeeAvatar', 'get', '/api/tenant/users/{id}/avatar', 'blob', '200', 'image/png'],
  ['uploadEmployeeAvatar', 'post', '/api/tenant/users/{id}/avatar'],
  ['clearEmployeeAvatar', 'delete', '/api/tenant/users/{id}/avatar', 'void', '204'],
  ['listPlatformOnlineSessions', 'get', '/api/platform/sessions/online'],
  ['endPlatformOnlineSession', 'delete', '/api/platform/sessions/online/{sessionId}', 'void', '204'],
  ['startImpersonation', 'post', '/api/platform/tenants/{tenantId}/impersonate'],
  ['exitImpersonation', 'post', '/api/tenant/auth/exit-impersonation', 'void', '204'],
  ['platformInboxStream', 'get', '/api/platform/messages/stream', 'stream', '200', 'text/event-stream'],
  ['tenantInboxStream', 'get', '/api/tenant/messages/stream', 'stream', '200', 'text/event-stream'],
  ['listPlatformMessages', 'get', '/api/platform/inbox/messages'],
  ['getPlatformUnreadCount', 'get', '/api/platform/inbox/messages/unread-count'],
  ['readPlatformMessage', 'post', '/api/platform/inbox/messages/{id}/read'],
  ['readAllPlatformMessages', 'post', '/api/platform/inbox/messages/read-all'],
  ['deletePlatformMessage', 'delete', '/api/platform/inbox/messages/{id}', 'void', '204'],
  ['listTenantOnlineSessions', 'get', '/api/tenant/sessions/online'],
  ['endTenantOnlineSession', 'delete', '/api/tenant/sessions/online/{sessionId}', 'void', '204'],
  ['listTenantMessages', 'get', '/api/tenant/inbox/messages'],
  ['getTenantUnreadCount', 'get', '/api/tenant/inbox/messages/unread-count'],
  ['readTenantMessage', 'post', '/api/tenant/inbox/messages/{id}/read'],
  ['readAllTenantMessages', 'post', '/api/tenant/inbox/messages/read-all'],
  ['deleteTenantMessage', 'delete', '/api/tenant/inbox/messages/{id}', 'void', '204'],
  ['listTenantPackages', 'get', '/api/platform/tenant-packages'],
  ['tenantPackageOptions', 'get', '/api/platform/tenant-packages/options'],
  ['tenantPackagePermissions', 'get', '/api/platform/tenant-packages/permissions/tree'],
  ['getTenantPackage', 'get', '/api/platform/tenant-packages/{id}'],
  ['createTenantPackage', 'post', '/api/platform/tenant-packages', 'json', '201'],
  ['updateTenantPackage', 'put', '/api/platform/tenant-packages/{id}'],
  ['deleteTenantPackage', 'delete', '/api/platform/tenant-packages/{id}', 'void', '204'],
  ['syncTenantPackage', 'post', '/api/platform/tenant-packages/{id}/sync-tenants'],
  ['platformPermissions', 'get', '/api/platform/permissions/tree'],
  ['listPlatformRoles', 'get', '/api/platform/roles'],
  ['platformRoleOptions', 'get', '/api/platform/roles/options'],
  ['listPlatformRoleUsers', 'get', '/api/platform/roles/{roleId}/users'],
  ['assignPlatformRoleUsers', 'post', '/api/platform/roles/{roleId}/users'],
  ['revokePlatformRoleUsers', 'delete', '/api/platform/roles/{roleId}/users'],
  ['getPlatformRole', 'get', '/api/platform/roles/{id}'],
  ['createPlatformRole', 'post', '/api/platform/roles', 'json', '201'],
  ['updatePlatformRole', 'put', '/api/platform/roles/{id}'],
  ['deletePlatformRole', 'delete', '/api/platform/roles/{id}', 'void', '204'],
  ['listPlatformUsers', 'get', '/api/platform/users'],
  ['getPlatformUser', 'get', '/api/platform/users/{id}'],
  ['createPlatformUser', 'post', '/api/platform/users', 'json', '201'],
  ['updatePlatformUser', 'put', '/api/platform/users/{id}'],
  ['setPlatformUserStatus', 'put', '/api/platform/users/{id}/status'],
  ['resetPlatformUserPassword', 'post', '/api/platform/users/{id}/reset-password'],
  ['listPositions', 'get', '/api/tenant/positions'],
  ['positionOptions', 'get', '/api/tenant/positions/options'],
  ['createPosition', 'post', '/api/tenant/positions', 'json', '201'],
  ['updatePosition', 'put', '/api/tenant/positions/{id}'],
  ['deletePosition', 'delete', '/api/tenant/positions/{id}', 'void', '204'],
  ['listTenantRoleUsers', 'get', '/api/tenant/roles/{roleId}/users'],
  ['assignTenantRoleUsers', 'post', '/api/tenant/roles/{roleId}/users'],
  ['revokeTenantRoleUsers', 'delete', '/api/tenant/roles/{roleId}/users'],
  ['getTenantRole', 'get', '/api/tenant/roles/{id}'],
  ['createTenantRole', 'post', '/api/tenant/roles', 'json', '201'],
  ['updateTenantRole', 'put', '/api/tenant/roles/{id}'],
  ['platformNavigation', 'get', '/api/platform/menus/nav'],
  ['platformMenus', 'get', '/api/platform/menus'],
  ['createPlatformMenu', 'post', '/api/platform/menus', 'json', '201'],
  ['updatePlatformMenu', 'put', '/api/platform/menus/{id}'],
  ['deletePlatformMenu', 'delete', '/api/platform/menus/{id}', 'void', '204'],
  ['createMenuAction', 'post', '/api/platform/menus/{menuId}/actions', 'json', '201'],
  ['updateMenuAction', 'put', '/api/platform/menus/{menuId}/actions/{actionId}'],
  ['deleteMenuAction', 'delete', '/api/platform/menus/{menuId}/actions/{actionId}', 'void', '204'],
  ['platformMenuTranslations', 'get', '/api/platform/menus/{id}/translations'],
  ['savePlatformMenuTranslation', 'put', '/api/platform/menus/{id}/translations/{code}'],
  ['tenantNavigation', 'get', '/api/tenant/menus/nav'],
  ['tenantMenus', 'get', '/api/tenant/menus'],
  ['createTenantMenu', 'post', '/api/tenant/menus', 'json', '201'],
  ['updateTenantMenu', 'put', '/api/tenant/menus/{id}'],
  ['deleteTenantMenu', 'delete', '/api/tenant/menus/{id}', 'void', '204'],
  ['overrideTenantMenu', 'put', '/api/tenant/menus/overrides/{baseMenuId}'],
  ['restoreTenantMenu', 'delete', '/api/tenant/menus/overrides/{baseMenuId}', 'void', '204'],
  ['tenantMenuTranslations', 'get', '/api/tenant/menus/{id}/translations'],
  ['saveTenantMenuTranslation', 'put', '/api/tenant/menus/{id}/translations/{code}'],
  ['platformDatasets', 'get', '/api/platform/report-datasets'],
  ['updateDataset', 'put', '/api/platform/report-datasets/{key}'],
  ['grantDataset', 'put', '/api/platform/report-datasets/{key}/grants/{tenantId}'],
  ['tenantDatasets', 'get', '/api/tenant/report-datasets'],
  ['reportLimits', 'get', '/api/tenant/reports/limits'],
  ['listReports', 'get', '/api/tenant/reports'],
  ['createReport', 'post', '/api/tenant/reports'],
  ['getReport', 'get', '/api/tenant/reports/{id}'],
  ['updateReport', 'put', '/api/tenant/reports/{id}'],
  ['deleteReport', 'delete', '/api/tenant/reports/{id}', 'void', '204'],
  ['queryReport', 'post', '/api/tenant/reports/{id}/query'],
  ['exportReport', 'get', '/api/tenant/reports/{id}/export', 'blob', '200', 'text/csv'],
  ['printTemplateLimits', 'get', '/api/tenant/print-templates/limits'],
  ['listPrintTemplates', 'get', '/api/tenant/print-templates'],
  ['createPrintTemplate', 'post', '/api/tenant/print-templates'],
  ['updatePrintTemplate', 'put', '/api/tenant/print-templates/{id}'],
  ['deletePrintTemplate', 'delete', '/api/tenant/print-templates/{id}', 'void', '204'],
  ['publishPrintTemplate', 'post', '/api/tenant/print-templates/{id}/publish'],
  ['listPrintVersions', 'get', '/api/tenant/print-templates/{id}/versions'],
  ['renderPrintTemplate', 'post', '/api/tenant/print-templates/{id}/render'],
  ['localeMeta', 'get', '/api/i18n/meta'],
  ['publishedLanguages', 'get', '/api/i18n/languages'],
  ['getLocaleResource', 'get', '/api/i18n/{code}'],
  ['platformLanguages', 'get', '/api/platform/languages'],
  ['createLanguage', 'post', '/api/platform/languages'],
  ['updateLanguage', 'put', '/api/platform/languages/{code}'],
  ['platformTexts', 'get', '/api/platform/languages/{code}/texts'],
  ['savePlatformText', 'put', '/api/platform/languages/{code}/texts/{key}'],
  ['publishPlatformTexts', 'post', '/api/platform/languages/{code}/publish'],
  ['tenantLanguages', 'get', '/api/tenant/languages'],
  ['tenantLanguageOptions', 'get', '/api/tenant/languages/options'],
  ['saveTenantLanguages', 'put', '/api/tenant/languages'],
  ['getLocalePreference', 'get', '/api/tenant/languages/preference'],
  ['saveLocalePreference', 'put', '/api/tenant/languages/preference'],
  ['getContentText', 'get', '/api/tenant/translations/{type}/{id}/{code}'],
  ['saveContentText', 'put', '/api/tenant/translations/{type}/{id}/{code}'],
  ['importLimits', 'get', '/api/tenant/imports/limits'],
  ['importTemplate', 'get', '/api/tenant/imports/{kind}/template', 'blob'],
  ['importPreview', 'post', '/api/tenant/imports/{kind}/preview', 'json', '201'],
  ['importErrors', 'get', '/api/tenant/imports/{id}/errors', 'blob'],
  ['importCommit', 'post', '/api/tenant/imports/{id}/commit'],
  ['codegenStatus', 'get', '/api/platform/devtools/codegen/status'],
  ['codegenDbTables', 'get', '/api/platform/devtools/codegen/db-tables'],
  ['importGenTables', 'post', '/api/platform/devtools/codegen/tables/import', 'json', '201'],
  ['genTables', 'get', '/api/platform/devtools/codegen/tables'],
  ['genTableDetail', 'get', '/api/platform/devtools/codegen/tables/{id}'],
  ['updateGenTable', 'put', '/api/platform/devtools/codegen/tables/{id}'],
  ['syncGenTable', 'post', '/api/platform/devtools/codegen/tables/{id}/sync'],
  ['deleteGenTable', 'delete', '/api/platform/devtools/codegen/tables/{id}', 'void', '204'],
  ['previewGeneratedCode', 'get', '/api/platform/devtools/codegen/tables/{id}/preview'],
  ['downloadGeneratedCode', 'get', '/api/platform/devtools/codegen/tables/{id}/download', 'blob', '200', 'application/zip'],
  ['scheduledTasks', 'get', '/api/platform/operations/tasks'],
  ['configureTask', 'put', '/api/platform/operations/tasks/{taskCode}/config'],
  ['runTask', 'post', '/api/platform/operations/tasks/{taskCode}/run'],
  ['cacheSummary', 'get', '/api/platform/operations/cache/summary'],
  ['cacheKeys', 'get', '/api/platform/operations/cache/keys'],
  ['cacheValue', 'get', '/api/platform/operations/cache/value'],
  ['clearCache', 'delete', '/api/platform/operations/cache/keys'],
  ['serverMetrics', 'get', '/api/platform/operations/metrics'],
  ['taskExecutions', 'get', '/api/platform/operations/tasks/executions'],
  ['taskExecution', 'get', '/api/platform/operations/tasks/executions/{id}'],
  ['retryTaskExecution', 'post', '/api/platform/operations/tasks/executions/{id}/retry'],
  ['retryRuntimeReplay', 'post', '/api/platform/operations/tasks/log-replay/retry'],
  ['instanceStatus', 'get', '/api/platform/operations/instances'],
  ['databaseStructure', 'get', '/api/platform/operations/structure'],
  ['platformLogCorrelation', 'get', '/api/platform/operations/logs/correlation'],
  ['tenantLogCorrelation', 'get', '/api/tenant/operations/logs/correlation'],
  ['fileQuota', 'get', '/api/tenant/files/quota'],
  ['filePreview', 'get', '/api/tenant/files/{id}/preview', 'blob'],
  ['managedAttachmentPreview', 'get', '/api/tenant/notices/{id}/attachments/{fileId}/preview', 'blob'],
  ['receivedAttachmentPreview', 'get', '/api/tenant/inbox/notices/{id}/attachments/{fileId}/preview', 'blob'],
]

const generatedFile = fileURLToPath(new URL('../src/types/businessApi.generated.ts', import.meta.url))

/** 引用只解析文档内已输出的组件。真实响应可以内联 data，也可以引用统一包装对象。 */
function unwrap(schema, models) {
  return schema?.$ref?.startsWith('#/components/') ? models[schema.$ref.split('/').at(-1)] : schema
}

/** 使用实际返回的状态、媒体类型和公共主键参数校验浏览器端契约。 */
function generate(document) {
  const models = document.components?.schemas ?? {}
  const references = new Set()
  const render = renderer(models, references, 'BusinessSchemas')
  const operations = targets.map(([name, method, path, result = 'json', status = '200', mediaType]) => {
    const operation = document.paths?.[path]?.[method]
    const response = unwrap(operation?.responses?.[status], document.components?.responses ?? {})
    if (!response) throw new Error(`${name} 缺少 ${method.toUpperCase()} ${path} 的 HTTP ${status} 响应`)
    const payload = response.content?.['application/json']?.schema ?? response.content?.['*/*']?.schema
    const schema = unwrap(payload, models)
    if (result === 'json' && !schema?.properties?.data) throw new Error(`${name} 缺少明确的 data 响应结构`)
    if (mediaType && !response.content?.[mediaType]) throw new Error(`${name} 缺少 ${mediaType} 响应`)
    const fields = ['response: ' + (result === 'json' ? render(schema.properties.data) : result === 'stream' ? 'EventSource' : result === 'blob' ? 'Blob' : 'void')]
    const body = operation.requestBody?.content?.['application/json']?.schema
    if (body) fields.push('body: ' + render(body))
    const multipart = unwrap(operation.requestBody?.content?.['multipart/form-data']?.schema, models)
    if (multipart?.properties) {
      const renderPart = (value) => value.format === 'binary' ? 'File' : render(value)
      fields.push(`multipart: { ${recordEntries(multipart.properties, multipart.required ?? [], renderPart).join('; ')} }`)
    }
    for (const location of ['path', 'query']) {
      const parameters = (operation.parameters ?? []).filter((parameter) => parameter.in === location)
      if (!parameters.length) continue
      const properties = Object.fromEntries(parameters.map((parameter) => [parameter.name, parameter.schema]))
      if (location === 'path') {
        for (const key of ['id', 'tenantId', 'baseMenuId', 'roleId', 'menuId', 'actionId', 'typeId']) {
          if (properties[key] && render(properties[key]) !== 'string') throw new Error(`${name} 的 ${key} 须为文本主键`)
        }
      }
      const required = parameters.filter((parameter) => parameter.required).map((parameter) => parameter.name)
      fields.push(`${location}: { ${recordEntries(properties, required, render).join('; ')} }`)
    }
    return `  ${name}: { ${fields.join('; ')} }`
  })
  const definitions = new Map()
  for (const name of references) definitions.set(name, render(models[name]))
  return [
    '/** 生成文件 --> pnpm run generate:business-api <Springdoc JSON>。从实际服务契约生成。 */', '',
    'interface BusinessSchemas {',
    ...[...definitions].sort(([a], [b]) => a < b ? -1 : a > b ? 1 : 0).map(([name, schema]) => `  ${JSON.stringify(name)}: ${schema}`),
    '}', '', 'export interface BusinessOperations {', ...operations, '}', '',
  ].join('\n')
}

try {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { check: { type: 'boolean' } } })
  if (positionals.length !== 1) throw new Error('用法：pnpm run generate:business-api <Springdoc JSON 文件> [--check]')
  const generated = generate(JSON.parse(await readFile(resolve(positionals[0]), 'utf8')))
  if (values.check) {
    const existing = (await readFile(generatedFile, 'utf8')).replaceAll('\r\n', '\n')
    if (generated !== existing) throw new Error('业务接口类型与当前 Springdoc 契约不一致')
    console.log('业务接口类型与 Springdoc 契约一致。')
  } else {
    await writeFile(generatedFile, generated, 'utf8')
    console.log(`业务接口类型已生成：${generatedFile}`)
  }
} catch (problem) {
  console.error(problem.message)
  process.exitCode = 1
}
