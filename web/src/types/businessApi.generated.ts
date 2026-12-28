/** 生成文件 --> pnpm run generate:business-api <Springdoc JSON>。从实际服务契约生成。 */

interface BusinessSchemas {
  "Avatar": { "avatarUrl"?: string; "hasAvatar"?: boolean }
  "Bundle": { "code"?: string; "direction"?: string; "fallbackCode"?: string; "fallbackKeys"?: Array<string>; "texts"?: { [key: string]: string }; "version"?: string }
  "CacheCategory": { "clearable"?: boolean; "code"?: string; "keyCount"?: number; "name"?: string; "prefix"?: string; "sensitive"?: boolean }
  "CacheCommandStat": { "calls"?: number; "name"?: string; "usec"?: number; "usecPerCall"?: number }
  "CacheDeletion": { "deletedCount"?: number }
  "CacheItem": { "category"?: string; "dataType"?: string; "deletable"?: boolean; "key"?: string; "sensitive"?: boolean; "sizeBytes"?: number; "ttlSeconds"?: number }
  "CacheKeys": { "items"?: Array<BusinessSchemas["CacheItem"]>; "truncated"?: boolean }
  "CacheSummary": { "categories"?: Array<BusinessSchemas["CacheCategory"]>; "commandStats"?: Array<BusinessSchemas["CacheCommandStat"]>; "connectedClients"?: number; "dbSize"?: number; "hitRate"?: number; "keyspaceHits"?: number; "keyspaceMisses"?: number; "maxMemoryBytes"?: number; "memoryFragmentationRatio"?: number; "memoryUsageRatio"?: number; "mode"?: string; "namespace"?: string; "uptimeSeconds"?: number; "usedMemoryBytes"?: number; "usedMemoryHuman"?: string; "version"?: string }
  "CacheValue": { "category"?: string; "dataType"?: string; "key"?: string; "sensitive"?: boolean; "ttlSeconds"?: number; "value"?: string; "valueMasked"?: boolean }
  "CodegenStatus": { "enabled"?: boolean; "profile"?: string }
  "CommitInput": { "allowPartial"?: boolean }
  "ConnectionPool": { "active"?: number; "idle"?: number; "pending"?: number; "total"?: number }
  "Content": { "body"?: string; "label"?: string; "title"?: string; "translated"?: boolean }
  "CreatePlatformUser": { "displayName"?: string; "gender"?: string; "isSuperAdmin"?: boolean; "phone"?: string; "roleIds"?: Array<string>; "username"?: string }
  "DatabaseStructureResponse": { "actualTables"?: number; "differences"?: Array<unknown>; "expectedTables"?: number; "naming"?: string; "tables"?: Array<{ [key: string]: unknown }> }
  "DatasetUpdate": { "enabled"?: boolean; "name"?: string }
  "DatasetView": { "dimensions"?: Array<BusinessSchemas["Field"]>; "enabled"?: boolean; "filters"?: Array<BusinessSchemas["Field"]>; "granted"?: boolean; "key"?: string; "metrics"?: Array<BusinessSchemas["Field"]>; "name"?: string; "sorts"?: Array<string> }
  "DbTableItem": { "createdAt"?: string; "tableComment"?: string; "tableName"?: string; "updatedAt"?: string }
  "Definition": { "datasetKey"?: string; "dimensions"?: Array<string>; "filters"?: { [key: string]: string }; "metrics"?: Array<string>; "name"?: string; "sort"?: BusinessSchemas["Sort"] }
  "Dependencies": { "database"?: string; "redis"?: string; "status"?: string }
  "Disk": { "path"?: string; "totalBytes"?: number; "usableBytes"?: number; "usedBytes"?: number }
  "EditPlatformUser": { "displayName"?: string; "gender"?: string; "isSuperAdmin"?: boolean; "phone"?: string; "roleIds"?: Array<string>; "version"?: number }
  "Element": { "height"?: number; "source"?: string; "text"?: string; "type"?: string; "width"?: number; "x"?: number; "y"?: number }
  "Field": { "key"?: string; "label"?: string; "options"?: Array<string> }
  "GenTableColumnItem": { "columnComment"?: string; "columnName"?: string; "columnType"?: string; "dictType"?: string; "editable"?: boolean; "htmlType"?: "input" | "textarea" | "select" | "integer" | "switch" | "date"; "id"?: string; "insertable"?: boolean; "javaField"?: string; "javaType"?: "String" | "Long" | "Integer" | "BigDecimal" | "Boolean" | "LocalDateTime" | "LocalDate"; "listable"?: boolean; "pk"?: boolean; "queryType"?: "EQ" | "LIKE" | "BETWEEN"; "queryable"?: boolean; "required"?: boolean; "sortNo"?: number }
  "GenTableDetail": { "businessName"?: string; "className"?: string; "columnCount"?: number; "columns"?: Array<BusinessSchemas["GenTableColumnItem"]>; "createdAt"?: string; "functionName"?: string; "id"?: string; "moduleName"?: string; "packageName"?: string; "permissionPrefix"?: string; "routePath"?: string; "subTableFkName"?: string; "subTableName"?: string; "tableComment"?: string; "tableName"?: string; "templateCategory"?: "CRUD" | "TREE" | "SUB"; "tenantScoped"?: boolean; "treeCodeColumn"?: string; "treeNameColumn"?: string; "treeParentCodeColumn"?: string; "updatedAt"?: string; "version"?: number }
  "GenTableInput": { "businessName"?: string; "className"?: string; "columns"?: Array<BusinessSchemas["GenTableColumnItem"]>; "functionName"?: string; "moduleName"?: string; "packageName"?: string; "permissionPrefix"?: string; "routePath"?: string; "subTableFkName"?: string; "subTableName"?: string; "tableComment"?: string; "templateCategory"?: "CRUD" | "TREE" | "SUB"; "tenantScoped"?: boolean; "treeCodeColumn"?: string; "treeNameColumn"?: string; "treeParentCodeColumn"?: string; "version"?: number }
  "GenTableSummary": { "businessName"?: string; "className"?: string; "columnCount"?: number; "createdAt"?: string; "functionName"?: string; "id"?: string; "moduleName"?: string; "packageName"?: string; "permissionPrefix"?: string; "routePath"?: string; "subTableFkName"?: string; "subTableName"?: string; "tableComment"?: string; "tableName"?: string; "templateCategory"?: "CRUD" | "TREE" | "SUB"; "tenantScoped"?: boolean; "treeCodeColumn"?: string; "treeNameColumn"?: string; "treeParentCodeColumn"?: string; "updatedAt"?: string; "version"?: number }
  "GeneratedFile": { "content"?: string; "language"?: "java" | "typescript" | "vue" | "yaml"; "path"?: string }
  "GrantUpdate": { "enabled"?: boolean }
  "Host": { "cpuCores"?: number; "freeMemoryBytes"?: number; "osArch"?: string; "osName"?: string; "processCpuUsage"?: number; "systemCpuUsage"?: number; "systemLoadAverage"?: number; "totalMemoryBytes"?: number; "usedMemoryBytes"?: number }
  "Impersonation": { "active"?: boolean; "actorUsername"?: string; "expiresAt"?: string; "readOnly"?: boolean; "tenantCode"?: string; "tenantId"?: string; "tenantName"?: string }
  "ImportTables": { "tableNames"?: Array<string> }
  "InboxMessageItem": { "category"?: "SYSTEM" | "NOTICE" | "APPROVAL" | "SECURITY" | "TENANT_EXPIRY"; "content"?: string; "createdAt"?: string; "id"?: string; "linkPath"?: string; "read"?: boolean; "readAt"?: string; "title"?: string }
  "InstanceStatusResponse": { "connectionPool"?: BusinessSchemas["ConnectionPool"]; "health"?: BusinessSchemas["Dependencies"]; "heartbeatAt"?: string; "instanceId"?: string; "jvm"?: BusinessSchemas["Jvm"]; "startedAt"?: string; "status"?: string; "tasks"?: Array<BusinessSchemas["Task"]>; "uptimeSeconds"?: number; "version"?: string }
  "Jvm": { "daemonThreadCount"?: number; "gcCount"?: number; "gcTimeMs"?: number; "heapCommittedBytes"?: number; "heapMaxBytes"?: number; "heapUsedBytes"?: number; "javaVersion"?: string; "jvmName"?: string; "nonHeapUsedBytes"?: number; "peakThreadCount"?: number; "pid"?: number; "startTime"?: string; "threadCount"?: number; "uptimeSeconds"?: number }
  "Language": { "code"?: string; "direction"?: string; "enabled"?: boolean; "fallbackCode"?: string; "name"?: string }
  "Layout": { "elements"?: Array<BusinessSchemas["Element"]>; "height"?: number; "width"?: number }
  "LineView": { "action"?: string; "changes"?: { [key: string]: unknown }; "errors"?: Array<string>; "rowNo"?: number; "status"?: string }
  "LogCorrelationGroup": { "items"?: Array<{ [key: string]: unknown }>; "kind"?: string; "source"?: string; "total"?: number }
  "LogCorrelationResponse": { "groups"?: Array<BusinessSchemas["LogCorrelationGroup"]>; "requestId"?: string }
  "MenuActionInput": { "adminOnly"?: boolean; "code"?: string; "label"?: string; "scopeOptions"?: Array<string>; "sortNo"?: number }
  "MenuActionItem": { "adminOnly"?: boolean; "builtIn"?: boolean; "code"?: string; "editable"?: boolean; "id"?: string; "label"?: string; "moduleKey"?: string; "scopeOptions"?: Array<string>; "sortNo"?: number }
  "MenuOverrideInput": { "customName"?: string; "icon"?: string; "parentCode"?: string; "sortNo"?: number; "version"?: number; "visible"?: boolean }
  "MenuTranslationInput": { "name"?: string }
  "MessageDraft": { "key"?: string; "text"?: string }
  "Meta": { "defaultLocale"?: string; "defaultLocaleDirection"?: string; "defaultLocaleName"?: string; "maxDictionaryLabelLength"?: number; "maxInterfaceTextLength"?: number; "maxNoticeTitleLength"?: number; "maxNoticeTranslationLength"?: number; "paginationDefaultSize"?: number; "paginationMaxSize"?: number }
  "NavMenuItem": { "children"?: Array<BusinessSchemas["NavMenuItem"]>; "code"?: string; "externalUrl"?: string; "icon"?: string; "name"?: string; "openMode"?: string; "permissionCode"?: string; "reportId"?: string; "routePath"?: string; "sortNo"?: number; "source"?: string; "type"?: string }
  "OnlineSessionItem": { "current"?: boolean; "departmentName"?: string; "displayName"?: string; "ip"?: string; "issuedAt"?: string; "lastSeenAt"?: string; "realm"?: string; "sessionId"?: string; "superAdmin"?: boolean; "tenantId"?: string; "tenantName"?: string; "userId"?: string; "username"?: string }
  "OperationCount": { "avgDurationMs"?: number; "count"?: number; "errorCount"?: number; "maxDurationMs"?: number; "operation"?: string; "slowCount"?: number }
  "OrganizationImportLimits": { "maxRows"?: number; "maxUploadBytes"?: number }
  "PackageInput": { "code"?: string; "defaultQuotaBytes"?: string; "name"?: string; "permissionCodes"?: Array<string>; "remark"?: string; "status"?: string; "version"?: number }
  "PackageOption": { "code"?: string; "defaultQuotaBytes"?: string; "id"?: string; "name"?: string; "permissionCodes"?: Array<string> }
  "PackageRow": { "code"?: string; "createdAt"?: string; "defaultQuotaBytes"?: string; "id"?: string; "name"?: string; "permissionCodes"?: Array<string>; "permissionCount"?: number; "remark"?: string; "status"?: string; "tenantCount"?: number; "updatedAt"?: string; "version"?: number }
  "PackageSync": { "syncedCount"?: number; "tenantIds"?: Array<string> }
  "PageResponseDbTableItem": { "items"?: Array<BusinessSchemas["DbTableItem"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PageResponseGenTableSummary": { "items"?: Array<BusinessSchemas["GenTableSummary"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PageResponseInboxMessageItem": { "items"?: Array<BusinessSchemas["InboxMessageItem"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PageResponseOnlineSessionItem": { "items"?: Array<BusinessSchemas["OnlineSessionItem"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PageResponsePackageRow": { "items"?: Array<BusinessSchemas["PackageRow"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PageResponsePlatformRoleAssignedUserItem": { "items"?: Array<BusinessSchemas["PlatformRoleAssignedUserItem"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PageResponsePlatformRoleRow": { "items"?: Array<BusinessSchemas["PlatformRoleRow"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PageResponsePlatformUserRow": { "items"?: Array<BusinessSchemas["PlatformUserRow"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PageResponseRoleAssignedUserItem": { "items"?: Array<BusinessSchemas["RoleAssignedUserItem"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PageResponseStorageConfigItem": { "items"?: Array<BusinessSchemas["StorageConfigItem"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PersonalProfile": { "avatarUrl"?: string; "displayName"?: string; "gender"?: string; "hasAvatar"?: boolean; "phone"?: string }
  "PlatformMenuInput": { "anyPermissions"?: Array<string>; "code"?: string; "defaultName"?: string; "enabled"?: boolean; "externalUrl"?: string; "icon"?: string; "openMode"?: string; "parentId"?: string; "permissionAdminOnly"?: boolean; "permissionCode"?: string; "permissionLabel"?: string; "permissionModuleKey"?: string; "realm"?: string; "registerPermission"?: boolean; "reportId"?: string; "routePath"?: string; "sortNo"?: number; "titleKey"?: string; "type"?: string; "version"?: number; "visible"?: boolean }
  "PlatformMenuNode": { "actions"?: Array<BusinessSchemas["MenuActionItem"]>; "anyPermissions"?: Array<string>; "builtIn"?: boolean; "children"?: Array<BusinessSchemas["PlatformMenuNode"]>; "code"?: string; "defaultName"?: string; "enabled"?: boolean; "externalUrl"?: string; "icon"?: string; "id"?: string; "openMode"?: string; "parentId"?: string; "permissionCode"?: string; "realm"?: string; "reportId"?: string; "routePath"?: string; "sortNo"?: number; "titleKey"?: string; "translations"?: { [key: string]: string }; "type"?: string; "version"?: number; "visible"?: boolean }
  "PlatformRoleAssignedUserItem": { "currentUser"?: boolean; "displayName"?: string; "id"?: string; "isSuperAdmin"?: boolean; "status"?: string; "username"?: string }
  "PlatformRoleOption": { "code"?: string; "id"?: string; "name"?: string }
  "PlatformRoleRow": { "code"?: string; "createdAt"?: string; "id"?: string; "name"?: string; "permissionCodes"?: Array<string>; "permissionCount"?: number; "remark"?: string; "status"?: string; "updatedAt"?: string; "userCount"?: number; "version"?: number }
  "PlatformUserCreated": { "temporaryExpiresAt"?: string; "temporaryPassword"?: string; "user"?: BusinessSchemas["PlatformUserRow"] }
  "PlatformUserReset": { "temporaryExpiresAt"?: string; "temporaryPassword"?: string; "version"?: number }
  "PlatformUserRow": { "avatarUrl"?: string; "createdAt"?: string; "displayName"?: string; "email"?: string; "gender"?: string; "hasAvatar"?: boolean; "id"?: string; "isSuperAdmin"?: boolean; "phone"?: string; "roleIds"?: Array<string>; "roles"?: Array<BusinessSchemas["PlatformRoleOption"]>; "status"?: string; "updatedAt"?: string; "username"?: string; "version"?: number }
  "PlatformUserStatus": { "status"?: string; "version"?: number }
  "Pool": { "activeConnections"?: number; "idleConnections"?: number; "maxPoolSize"?: number; "poolName"?: string; "threadsAwaitingConnection"?: number; "totalConnections"?: number }
  "PositionInput": { "code"?: string; "name"?: string; "remark"?: string; "sortNo"?: number; "status"?: string; "version"?: number }
  "PositionOption": { "code": string; "id": string; "name": string }
  "PositionPage": { "items"?: Array<BusinessSchemas["PositionRow"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "PositionRow": { "assignedUserCount"?: number; "code"?: string; "createdAt"?: string; "id"?: string; "name"?: string; "remark"?: string; "sortNo"?: number; "status"?: string; "updatedAt"?: string; "version"?: number }
  "Preference": { "locale"?: string }
  "Preview": { "id"?: string; "invalid"?: number; "rows"?: Array<BusinessSchemas["LineView"]>; "state"?: string; "total"?: number; "valid"?: number }
  "PrintLimits": { "maxElements"?: number; "maxHeight"?: number; "maxTextLength"?: number; "maxWidth"?: number; "systemVariables"?: Array<string> }
  "ProfileInput": { "displayName"?: string; "gender"?: string; "phone"?: string }
  "Query": { "filters"?: { [key: string]: string }; "page"?: number; "pageSize"?: number }
  "ReadAll": { "category"?: "SYSTEM" | "NOTICE" | "APPROVAL" | "SECURITY" | "TENANT_EXPIRY" }
  "ReadResult": { "updatedCount"?: number }
  "RenderInput": { "datasetKey"?: string; "draft"?: boolean; "locale"?: string; "reportId"?: string; "versionId"?: string }
  "RenderResult": { "columns"?: Array<BusinessSchemas["Field"]>; "direction"?: string; "imageSources"?: { [key: string]: string }; "layout"?: BusinessSchemas["Layout"]; "locale"?: string; "rows"?: Array<{ [key: string]: unknown }>; "variables"?: { [key: string]: unknown } }
  "ReportLimits": { "defaultPageSize"?: number; "maxExportRows"?: number; "maxPageSize"?: number; "maxSourceRows"?: number }
  "Result": { "columns"?: Array<BusinessSchemas["Field"]>; "page"?: number; "pageSize"?: number; "rows"?: Array<{ [key: string]: unknown }>; "total"?: number }
  "RoleAssignedUserItem": { "admin"?: boolean; "currentUser"?: boolean; "departmentId"?: string; "departmentName"?: string; "displayName"?: string; "email"?: string; "id"?: string; "status"?: string; "username"?: string }
  "RoleCreateInput": { "code"?: string; "grantVersion"?: number; "name"?: string; "permissions"?: Array<BusinessSchemas["RolePermissionInput"]> }
  "RoleDetails": { "code"?: string; "grantVersion"?: number; "id"?: string; "name"?: string; "permissions"?: Array<BusinessSchemas["RolePermission"]>; "version"?: number }
  "RoleInput": { "code"?: string; "name"?: string; "permissionCodes"?: Array<string>; "remark"?: string; "status"?: string; "version"?: number }
  "RolePermission": { "active"?: boolean; "code"?: string; "departmentIds"?: Array<string>; "label"?: string; "moduleKey"?: string; "parentCode"?: string; "scope"?: string }
  "RolePermissionInput": { "code"?: string; "departmentIds"?: Array<string>; "scope"?: string }
  "RoleUsersInput": { "userIds"?: Array<string> }
  "RoleUsersResult": { "updatedCount"?: number }
  "SavedDefinition": { "datasetKey"?: string; "dimensions"?: Array<string>; "filters"?: { [key: string]: string }; "id"?: string; "metrics"?: Array<string>; "name"?: string; "sort"?: BusinessSchemas["Sort"] }
  "ScheduledTaskExecutionPage": { "items"?: Array<BusinessSchemas["ScheduledTaskExecutionResponse"]>; "page"?: number; "pageSize"?: number; "total"?: number }
  "ScheduledTaskExecutionResponse": { "archiveDueAt"?: string; "archivedAt"?: string; "canRetry"?: boolean; "durationMs"?: number; "errorCode"?: string; "errorSummary"?: string; "finishedAt"?: string; "id"?: string; "instanceId"?: string; "jobRunId"?: string; "requestId"?: string; "resultSummary"?: string; "retryOfId"?: string; "scheduledAt"?: string; "startedAt"?: string; "status"?: string; "taskCode"?: string; "triggerType"?: string; "triggeredAt"?: string; "triggeredById"?: string; "triggeredByType"?: string }
  "ScheduledTaskReplayResult": { "failureReason"?: string; "outcome"?: string }
  "ScheduledTaskSummary": { "code"?: string; "configVersion"?: number; "cronExpression"?: string; "durationMs"?: number; "enabled"?: boolean; "failedAt"?: string; "failureReason"?: string; "finishedAt"?: string; "instanceName"?: string; "intervalMs"?: number; "misfirePolicy"?: string; "remark"?: string; "retryable"?: boolean; "runnable"?: boolean; "scheduleMode"?: string; "startedAt"?: string; "status"?: string; "title"?: string }
  "ServerMetrics": { "collectedAt"?: string; "datasource"?: BusinessSchemas["Pool"]; "disks"?: Array<BusinessSchemas["Disk"]>; "host"?: BusinessSchemas["Host"]; "jvm"?: BusinessSchemas["Jvm"]; "sql"?: BusinessSchemas["SqlSummary"] }
  "SlowEvent": { "durationMs"?: number; "occurredAt"?: string; "operation"?: string; "requestId"?: string; "status"?: string }
  "Sort": { "direction"?: string; "key"?: string }
  "SqlSummary": { "byOperation"?: Array<BusinessSchemas["OperationCount"]>; "errorCount"?: number; "recentSlow"?: Array<BusinessSchemas["SlowEvent"]>; "slowCount"?: number; "slowThresholdMs"?: number; "totalExecuted"?: number }
  "StorageConfigInput": { "accessKey"?: string; "bucketName"?: string; "configKey"?: string; "endpoint"?: string; "isDefault"?: boolean; "name"?: string; "pathStyle"?: boolean; "prefix"?: string; "provider"?: string; "region"?: string; "remark"?: string; "secretKey"?: string; "status"?: string; "version"?: number }
  "StorageConfigItem": { "accessKeyMasked"?: string; "bucketName"?: string; "configKey"?: string; "createdAt"?: string; "endpoint"?: string; "hasAccessKey"?: boolean; "hasSecretKey"?: boolean; "id"?: string; "isDefault"?: boolean; "name"?: string; "pathStyle"?: boolean; "prefix"?: string; "provider"?: string; "region"?: string; "remark"?: string; "status"?: string; "updatedAt"?: string; "version"?: number }
  "StorageProbe": { "latencyMs"?: number; "message"?: string; "ok"?: boolean }
  "Task": { "code"?: string; "durationMs"?: number; "failureReason"?: string; "finishedAt"?: string; "startedAt"?: string; "status"?: string; "title"?: string }
  "TaskConfiguration": { "cronExpression"?: string; "enabled"?: boolean; "intervalMs"?: number; "misfirePolicy"?: string; "remark"?: string; "scheduleMode"?: string; "taskCode"?: string; "version"?: number }
  "TaskConfigurationInput": { "cronExpression"?: string; "enabled"?: boolean; "intervalMs"?: number; "misfirePolicy"?: string; "remark"?: string; "scheduleMode"?: string; "version"?: number }
  "TaskRunResult": { "message"?: string; "outcome"?: string; "taskCode"?: string }
  "Template": { "id"?: string; "layout"?: BusinessSchemas["Layout"]; "name"?: string; "publishedVersionId"?: string }
  "TemplateInput": { "layout"?: BusinessSchemas["Layout"]; "name"?: string }
  "TenantFileQuota": { "availableBytes"?: string; "limitBytes"?: string; "maxFileBytes"?: string; "previewMediaTypes"?: Array<string>; "reservedBytes"?: string; "usedBytes"?: string }
  "TenantLanguages": { "defaultLocale"?: string; "enabledLocales"?: Array<string>; "languages"?: Array<BusinessSchemas["Language"]> }
  "TenantMenuInput": { "code"?: string; "customName"?: string; "enabled"?: boolean; "externalUrl"?: string; "icon"?: string; "openMode"?: string; "parentCode"?: string; "permissionCode"?: string; "reportId"?: string; "sortNo"?: number; "type"?: string; "version"?: number; "visible"?: boolean }
  "TenantMenuNode": { "actions"?: Array<BusinessSchemas["MenuActionItem"]>; "baseMenuId"?: string; "children"?: Array<BusinessSchemas["TenantMenuNode"]>; "code"?: string; "customName"?: string; "defaultName"?: string; "effectiveName"?: string; "enabled"?: boolean; "externalUrl"?: string; "icon"?: string; "id"?: string; "openMode"?: string; "overridden"?: boolean; "parentCode"?: string; "permissionCode"?: string; "reportId"?: string; "routePath"?: string; "sortNo"?: number; "source"?: string; "translations"?: { [key: string]: string }; "type"?: string; "version"?: number; "visible"?: boolean }
  "Text": { "text"?: string }
  "UnreadCount": { "byCategory"?: { [key: string]: number }; "unreadCount"?: number }
  "Version": { "createdAt"?: string; "createdById"?: string; "id"?: string; "layout"?: BusinessSchemas["Layout"]; "version"?: number }
}

export interface BusinessOperations {
  listStorageConfigs: { response: BusinessSchemas["PageResponseStorageConfigItem"]; query: { "keyword"?: string; "page"?: number; "provider"?: string; "size"?: number; "status"?: string } }
  createStorageConfig: { response: BusinessSchemas["StorageConfigItem"]; body: BusinessSchemas["StorageConfigInput"] }
  updateStorageConfig: { response: BusinessSchemas["StorageConfigItem"]; body: BusinessSchemas["StorageConfigInput"]; path: { "id": string } }
  deleteStorageConfig: { response: void; path: { "id": string } }
  defaultStorageConfig: { response: BusinessSchemas["StorageConfigItem"]; path: { "id": string } }
  testStorageConfig: { response: BusinessSchemas["StorageProbe"]; path: { "id": string } }
  exportEmployees: { response: Blob; query: { "query": { [key: string]: string } } }
  exportTenantRoles: { response: Blob; query: { "query": { [key: string]: string } } }
  exportPositions: { response: Blob; query: { "query": { [key: string]: string } } }
  exportDepartments: { response: Blob; query: { "query": { [key: string]: string } } }
  exportDictionaryItems: { response: Blob; path: { "typeId": string }; query: { "query": { [key: string]: string } } }
  exportTenantParams: { response: Blob; query: { "query": { [key: string]: string } } }
  exportTenantDefaults: { response: Blob; query: { "query": { [key: string]: string } } }
  exportTenants: { response: Blob; query: { "query": { [key: string]: string } } }
  exportPlatformUsers: { response: Blob; query: { "query": { [key: string]: string } } }
  exportPlatformRoles: { response: Blob; query: { "query": { [key: string]: string } } }
  exportTenantPackages: { response: Blob; query: { "query": { [key: string]: string } } }
  getPlatformProfile: { response: BusinessSchemas["PersonalProfile"] }
  updatePlatformProfile: { response: BusinessSchemas["PersonalProfile"]; body: BusinessSchemas["ProfileInput"] }
  uploadPlatformAvatar: { response: BusinessSchemas["Avatar"]; multipart: { "file": File } }
  clearPlatformAvatar: { response: void }
  getPlatformUserAvatar: { response: Blob; path: { "id": string } }
  uploadPlatformUserAvatar: { response: BusinessSchemas["Avatar"]; multipart: { "file": File }; path: { "id": string } }
  clearPlatformUserAvatar: { response: void; path: { "id": string } }
  getPersonalProfile: { response: BusinessSchemas["PersonalProfile"] }
  updatePersonalProfile: { response: BusinessSchemas["PersonalProfile"]; body: BusinessSchemas["ProfileInput"] }
  uploadPersonalAvatar: { response: BusinessSchemas["Avatar"]; multipart: { "file": File } }
  clearPersonalAvatar: { response: void }
  getEmployeeAvatar: { response: Blob; path: { "id": string } }
  uploadEmployeeAvatar: { response: BusinessSchemas["Avatar"]; multipart: { "file": File }; path: { "id": string } }
  clearEmployeeAvatar: { response: void; path: { "id": string } }
  listPlatformOnlineSessions: { response: BusinessSchemas["PageResponseOnlineSessionItem"]; query: { "keyword"?: string; "page"?: number; "pageSize"?: number; "realm"?: "PLATFORM" | "TENANT"; "tenantId"?: string } }
  endPlatformOnlineSession: { response: void; path: { "sessionId": string } }
  startImpersonation: { response: BusinessSchemas["Impersonation"]; path: { "tenantId": string } }
  exitImpersonation: { response: void }
  platformInboxStream: { response: EventSource }
  tenantInboxStream: { response: EventSource }
  listPlatformMessages: { response: BusinessSchemas["PageResponseInboxMessageItem"]; query: { "category"?: "SYSTEM" | "NOTICE" | "APPROVAL" | "SECURITY" | "TENANT_EXPIRY"; "keyword"?: string; "page"?: number; "pageSize"?: number; "unreadOnly"?: boolean } }
  getPlatformUnreadCount: { response: BusinessSchemas["UnreadCount"] }
  readPlatformMessage: { response: BusinessSchemas["InboxMessageItem"]; path: { "id": string } }
  readAllPlatformMessages: { response: BusinessSchemas["ReadResult"]; body: BusinessSchemas["ReadAll"] }
  deletePlatformMessage: { response: void; path: { "id": string } }
  listTenantOnlineSessions: { response: BusinessSchemas["PageResponseOnlineSessionItem"]; query: { "departmentId"?: string; "keyword"?: string; "page"?: number; "pageSize"?: number } }
  endTenantOnlineSession: { response: void; path: { "sessionId": string } }
  listTenantMessages: { response: BusinessSchemas["PageResponseInboxMessageItem"]; query: { "category"?: "SYSTEM" | "NOTICE" | "APPROVAL" | "SECURITY" | "TENANT_EXPIRY"; "keyword"?: string; "page"?: number; "pageSize"?: number; "unreadOnly"?: boolean } }
  getTenantUnreadCount: { response: BusinessSchemas["UnreadCount"] }
  readTenantMessage: { response: BusinessSchemas["InboxMessageItem"]; path: { "id": string } }
  readAllTenantMessages: { response: BusinessSchemas["ReadResult"]; body: BusinessSchemas["ReadAll"] }
  deleteTenantMessage: { response: void; path: { "id": string } }
  listTenantPackages: { response: BusinessSchemas["PageResponsePackageRow"]; query: { "keyword"?: string; "page"?: number; "pageSize"?: number; "status"?: "ENABLED" | "DISABLED" } }
  tenantPackageOptions: { response: Array<BusinessSchemas["PackageOption"]> }
  tenantPackagePermissions: { response: Array<{ [key: string]: unknown }> }
  getTenantPackage: { response: BusinessSchemas["PackageRow"]; path: { "id": string } }
  createTenantPackage: { response: BusinessSchemas["PackageRow"]; body: BusinessSchemas["PackageInput"] }
  updateTenantPackage: { response: BusinessSchemas["PackageRow"]; body: BusinessSchemas["PackageInput"]; path: { "id": string } }
  deleteTenantPackage: { response: void; path: { "id": string } }
  syncTenantPackage: { response: BusinessSchemas["PackageSync"]; path: { "id": string } }
  platformPermissions: { response: Array<{ [key: string]: unknown }> }
  listPlatformRoles: { response: BusinessSchemas["PageResponsePlatformRoleRow"]; query: { "keyword"?: string; "page"?: number; "pageSize"?: number; "status"?: "ENABLED" | "DISABLED" } }
  platformRoleOptions: { response: Array<BusinessSchemas["PlatformRoleOption"]> }
  listPlatformRoleUsers: { response: BusinessSchemas["PageResponsePlatformRoleAssignedUserItem"]; path: { "roleId": string }; query: { "assigned"?: boolean; "keyword"?: string; "page"?: number; "size"?: number } }
  assignPlatformRoleUsers: { response: BusinessSchemas["RoleUsersResult"]; body: BusinessSchemas["RoleUsersInput"]; path: { "roleId": string } }
  revokePlatformRoleUsers: { response: BusinessSchemas["RoleUsersResult"]; body: BusinessSchemas["RoleUsersInput"]; path: { "roleId": string } }
  getPlatformRole: { response: BusinessSchemas["PlatformRoleRow"]; path: { "id": string } }
  createPlatformRole: { response: BusinessSchemas["PlatformRoleRow"]; body: BusinessSchemas["RoleInput"] }
  updatePlatformRole: { response: BusinessSchemas["PlatformRoleRow"]; body: BusinessSchemas["RoleInput"]; path: { "id": string } }
  deletePlatformRole: { response: void; path: { "id": string } }
  listPlatformUsers: { response: BusinessSchemas["PageResponsePlatformUserRow"]; query: { "keyword"?: string; "page"?: number; "pageSize"?: number; "status"?: "ENABLED" | "DISABLED" } }
  getPlatformUser: { response: BusinessSchemas["PlatformUserRow"]; path: { "id": string } }
  createPlatformUser: { response: BusinessSchemas["PlatformUserCreated"]; body: BusinessSchemas["CreatePlatformUser"] }
  updatePlatformUser: { response: BusinessSchemas["PlatformUserRow"]; body: BusinessSchemas["EditPlatformUser"]; path: { "id": string } }
  setPlatformUserStatus: { response: BusinessSchemas["PlatformUserRow"]; body: BusinessSchemas["PlatformUserStatus"]; path: { "id": string } }
  resetPlatformUserPassword: { response: BusinessSchemas["PlatformUserReset"]; path: { "id": string } }
  listPositions: { response: BusinessSchemas["PositionPage"]; query: { "keyword"?: string; "page"?: number; "pageSize"?: number; "status"?: "ENABLED" | "DISABLED" } }
  positionOptions: { response: Array<BusinessSchemas["PositionOption"]> }
  createPosition: { response: BusinessSchemas["PositionRow"]; body: BusinessSchemas["PositionInput"] }
  updatePosition: { response: BusinessSchemas["PositionRow"]; body: BusinessSchemas["PositionInput"]; path: { "id": string } }
  deletePosition: { response: void; path: { "id": string } }
  listTenantRoleUsers: { response: BusinessSchemas["PageResponseRoleAssignedUserItem"]; path: { "roleId": string }; query: { "assigned"?: boolean; "departmentId"?: string; "keyword"?: string; "page"?: number; "size"?: number } }
  assignTenantRoleUsers: { response: BusinessSchemas["RoleUsersResult"]; body: BusinessSchemas["RoleUsersInput"]; path: { "roleId": string } }
  revokeTenantRoleUsers: { response: BusinessSchemas["RoleUsersResult"]; body: BusinessSchemas["RoleUsersInput"]; path: { "roleId": string } }
  getTenantRole: { response: BusinessSchemas["RoleDetails"]; path: { "id": string } }
  createTenantRole: { response: BusinessSchemas["RoleDetails"]; body: BusinessSchemas["RoleCreateInput"] }
  updateTenantRole: { response: BusinessSchemas["RoleDetails"]; body: { "grantVersion": number; "name": string; "permissions": Array<{ "code": string; "departmentIds"?: Array<string>; "scope"?: string }>; "version": number }; path: { "id": string } }
  platformNavigation: { response: Array<BusinessSchemas["NavMenuItem"]>; query: { "locale"?: string } }
  platformMenus: { response: Array<BusinessSchemas["PlatformMenuNode"]>; query: { "realm": string } }
  createPlatformMenu: { response: BusinessSchemas["PlatformMenuNode"]; body: BusinessSchemas["PlatformMenuInput"] }
  updatePlatformMenu: { response: BusinessSchemas["PlatformMenuNode"]; body: BusinessSchemas["PlatformMenuInput"]; path: { "id": string } }
  deletePlatformMenu: { response: void; path: { "id": string } }
  createMenuAction: { response: BusinessSchemas["MenuActionItem"]; body: BusinessSchemas["MenuActionInput"]; path: { "menuId": string } }
  updateMenuAction: { response: BusinessSchemas["MenuActionItem"]; body: BusinessSchemas["MenuActionInput"]; path: { "actionId": string; "menuId": string } }
  deleteMenuAction: { response: void; path: { "actionId": string; "menuId": string } }
  platformMenuTranslations: { response: { [key: string]: string }; path: { "id": string } }
  savePlatformMenuTranslation: { response: { [key: string]: string }; body: BusinessSchemas["MenuTranslationInput"]; path: { "code": string; "id": string } }
  tenantNavigation: { response: Array<BusinessSchemas["NavMenuItem"]>; query: { "locale"?: string } }
  tenantMenus: { response: Array<BusinessSchemas["TenantMenuNode"]>; query: { "locale"?: string } }
  createTenantMenu: { response: BusinessSchemas["TenantMenuNode"]; body: BusinessSchemas["TenantMenuInput"] }
  updateTenantMenu: { response: BusinessSchemas["TenantMenuNode"]; body: BusinessSchemas["TenantMenuInput"]; path: { "id": string } }
  deleteTenantMenu: { response: void; path: { "id": string } }
  overrideTenantMenu: { response: BusinessSchemas["TenantMenuNode"]; body: BusinessSchemas["MenuOverrideInput"]; path: { "baseMenuId": string } }
  restoreTenantMenu: { response: void; path: { "baseMenuId": string } }
  tenantMenuTranslations: { response: { [key: string]: string }; path: { "id": string } }
  saveTenantMenuTranslation: { response: { [key: string]: string }; body: BusinessSchemas["MenuTranslationInput"]; path: { "code": string; "id": string } }
  platformDatasets: { response: Array<BusinessSchemas["DatasetView"]>; query: { "tenantId"?: string } }
  updateDataset: { response: BusinessSchemas["DatasetView"]; body: BusinessSchemas["DatasetUpdate"]; path: { "key": string } }
  grantDataset: { response: BusinessSchemas["DatasetView"]; body: BusinessSchemas["GrantUpdate"]; path: { "key": string; "tenantId": string } }
  tenantDatasets: { response: Array<BusinessSchemas["DatasetView"]> }
  reportLimits: { response: BusinessSchemas["ReportLimits"] }
  listReports: { response: Array<BusinessSchemas["SavedDefinition"]> }
  createReport: { response: BusinessSchemas["SavedDefinition"]; body: BusinessSchemas["Definition"] }
  getReport: { response: BusinessSchemas["SavedDefinition"]; path: { "id": string } }
  updateReport: { response: BusinessSchemas["SavedDefinition"]; body: BusinessSchemas["Definition"]; path: { "id": string } }
  deleteReport: { response: void; path: { "id": string } }
  queryReport: { response: BusinessSchemas["Result"]; body: BusinessSchemas["Query"]; path: { "id": string } }
  exportReport: { response: Blob; path: { "id": string }; query: { "query": { [key: string]: string } } }
  printTemplateLimits: { response: BusinessSchemas["PrintLimits"] }
  listPrintTemplates: { response: Array<BusinessSchemas["Template"]> }
  createPrintTemplate: { response: BusinessSchemas["Template"]; body: BusinessSchemas["TemplateInput"] }
  updatePrintTemplate: { response: BusinessSchemas["Template"]; body: BusinessSchemas["TemplateInput"]; path: { "id": string } }
  deletePrintTemplate: { response: void; path: { "id": string } }
  publishPrintTemplate: { response: BusinessSchemas["Version"]; path: { "id": string } }
  listPrintVersions: { response: Array<BusinessSchemas["Version"]>; path: { "id": string } }
  renderPrintTemplate: { response: BusinessSchemas["RenderResult"]; body: BusinessSchemas["RenderInput"]; path: { "id": string } }
  localeMeta: { response: BusinessSchemas["Meta"] }
  publishedLanguages: { response: Array<BusinessSchemas["Language"]> }
  getLocaleResource: { response: BusinessSchemas["Bundle"]; path: { "code": string } }
  platformLanguages: { response: Array<BusinessSchemas["Language"]> }
  createLanguage: { response: BusinessSchemas["Language"]; body: BusinessSchemas["Language"] }
  updateLanguage: { response: BusinessSchemas["Language"]; body: BusinessSchemas["Language"]; path: { "code": string } }
  platformTexts: { response: { [key: string]: string }; path: { "code": string } }
  savePlatformText: { response: BusinessSchemas["MessageDraft"]; body: BusinessSchemas["Text"]; path: { "code": string; "key": string } }
  publishPlatformTexts: { response: BusinessSchemas["Bundle"]; path: { "code": string } }
  tenantLanguages: { response: BusinessSchemas["TenantLanguages"] }
  tenantLanguageOptions: { response: BusinessSchemas["TenantLanguages"] }
  saveTenantLanguages: { response: BusinessSchemas["TenantLanguages"]; body: BusinessSchemas["TenantLanguages"] }
  getLocalePreference: { response: BusinessSchemas["Preference"] }
  saveLocalePreference: { response: BusinessSchemas["Preference"]; body: BusinessSchemas["Preference"] }
  getContentText: { response: BusinessSchemas["Content"]; path: { "code": string; "id": string; "type": string } }
  saveContentText: { response: BusinessSchemas["Content"]; body: BusinessSchemas["Content"]; path: { "code": string; "id": string; "type": string } }
  importLimits: { response: BusinessSchemas["OrganizationImportLimits"] }
  importTemplate: { response: Blob; path: { "kind": string } }
  importPreview: { response: BusinessSchemas["Preview"]; multipart: { "file": File }; path: { "kind": string }; query: { "mode": string } }
  importErrors: { response: Blob; path: { "id": string } }
  importCommit: { response: BusinessSchemas["Preview"]; body: BusinessSchemas["CommitInput"]; path: { "id": string } }
  codegenStatus: { response: BusinessSchemas["CodegenStatus"] }
  codegenDbTables: { response: BusinessSchemas["PageResponseDbTableItem"]; query: { "keyword"?: string; "page"?: number; "pageSize"?: number } }
  importGenTables: { response: Array<BusinessSchemas["GenTableSummary"]>; body: BusinessSchemas["ImportTables"] }
  genTables: { response: BusinessSchemas["PageResponseGenTableSummary"]; query: { "keyword"?: string; "page"?: number; "pageSize"?: number } }
  genTableDetail: { response: BusinessSchemas["GenTableDetail"]; path: { "id": string } }
  updateGenTable: { response: BusinessSchemas["GenTableDetail"]; body: BusinessSchemas["GenTableInput"]; path: { "id": string } }
  syncGenTable: { response: BusinessSchemas["GenTableDetail"]; path: { "id": string } }
  deleteGenTable: { response: void; path: { "id": string } }
  previewGeneratedCode: { response: Array<BusinessSchemas["GeneratedFile"]>; path: { "id": string } }
  downloadGeneratedCode: { response: Blob; path: { "id": string } }
  scheduledTasks: { response: Array<BusinessSchemas["ScheduledTaskSummary"]> }
  configureTask: { response: BusinessSchemas["TaskConfiguration"]; body: BusinessSchemas["TaskConfigurationInput"]; path: { "taskCode": string } }
  runTask: { response: BusinessSchemas["TaskRunResult"]; path: { "taskCode": string } }
  cacheSummary: { response: BusinessSchemas["CacheSummary"] }
  cacheKeys: { response: BusinessSchemas["CacheKeys"]; query: { "category"?: string; "keyword"?: string; "limit"?: number } }
  cacheValue: { response: BusinessSchemas["CacheValue"]; query: { "key": string } }
  clearCache: { response: BusinessSchemas["CacheDeletion"]; query: { "category"?: string; "key"?: string } }
  serverMetrics: { response: BusinessSchemas["ServerMetrics"] }
  taskExecutions: { response: BusinessSchemas["ScheduledTaskExecutionPage"]; query: { "query": { [key: string]: string } } }
  taskExecution: { response: BusinessSchemas["ScheduledTaskExecutionResponse"]; path: { "id": string }; query: { "source"?: string } }
  retryTaskExecution: { response: BusinessSchemas["ScheduledTaskExecutionResponse"]; path: { "id": string }; query: { "source"?: string } }
  retryRuntimeReplay: { response: BusinessSchemas["ScheduledTaskReplayResult"] }
  instanceStatus: { response: Array<BusinessSchemas["InstanceStatusResponse"]> }
  databaseStructure: { response: BusinessSchemas["DatabaseStructureResponse"] }
  platformLogCorrelation: { response: BusinessSchemas["LogCorrelationResponse"]; query: { "requestId": string } }
  tenantLogCorrelation: { response: BusinessSchemas["LogCorrelationResponse"]; query: { "requestId": string } }
  fileQuota: { response: BusinessSchemas["TenantFileQuota"] }
  filePreview: { response: Blob; path: { "id": string } }
  managedAttachmentPreview: { response: Blob; path: { "fileId": string; "id": string } }
  receivedAttachmentPreview: { response: Blob; path: { "fileId": string; "id": string } }
}
