namespace LuXiu.Core;

/// <summary>接口统一使用的业务错误码常量。</summary>
public static class ErrorCodes
{
    /// <summary>请检查流程绑定模式、表单或业务类型、业务标识与站内详情路径。</summary>
    public const string OaBindingInvalid = "OA_BINDING_INVALID";
    /// <summary>请检查子流程的发布版本、引用层级及表单映射，不能循环引用。</summary>
    public const string OaSubprocessInvalid = "OA_SUBPROCESS_INVALID";
    /// <summary>请检查节点时限、超时动作和升级接收人。</summary>
    public const string OaSlaInvalid = "OA_SLA_INVALID";
    /// <summary>请检查回调地址、签名密钥和订阅事件，仅支持安全的 HTTPS 地址。</summary>
    public const string OaWebhookInvalid = "OA_WEBHOOK_INVALID";
    /// <summary>当前节点未开放该操作。</summary>
    public const string OaActionDisabled = "OA_ACTION_DISABLED";
    /// <summary>请提供本人上传的有效签名图片。</summary>
    public const string OaSignatureRequired = "OA_SIGNATURE_REQUIRED";
    /// <summary>请检查审批附件的访问权限、数量和文件状态。</summary>
    public const string OaAttachmentInvalid = "OA_ATTACHMENT_INVALID";
    /// <summary>请检查候选任务的签收状态并刷新待办。</summary>
    public const string OaClaimInvalid = "OA_CLAIM_INVALID";
    /// <summary>请提交一至一百条不重复的待办及其版本。</summary>
    public const string OaBatchInvalid = "OA_BATCH_INVALID";
    /// <summary>只能提醒本审批单的有效参与人。</summary>
    public const string OaMentionInvalid = "OA_MENTION_INVALID";
    /// <summary>请填写干预原因并检查目标节点或办理任务。</summary>
    public const string OaInterventionInvalid = "OA_INTERVENTION_INVALID";
    /// <summary>请检查流程定义文件的格式与引用，导入时须使用新的流程编码。</summary>
    public const string OaTransferInvalid = "OA_TRANSFER_INVALID";
    /// <summary>请选择已启用的审批分类。</summary>
    public const string OaCategoryInvalid = "OA_CATEGORY_INVALID";
    /// <summary>请检查流程起止节点、节点标识及分支结构。</summary>
    public const string OaFlowInvalid = "OA_FLOW_INVALID";
    /// <summary>请绑定已启用、已发布且结构有效的表单。</summary>
    public const string OaFormInvalid = "OA_FORM_INVALID";
    /// <summary>请绑定已启用且已发布的打印模板。</summary>
    public const string OaPrintInvalid = "OA_PRINT_INVALID";
    /// <summary>请检查表单字段、必填项与节点字段权限。</summary>
    public const string OaFieldInvalid = "OA_FIELD_INVALID";
    /// <summary>请检查办理人、选人规则及空人处理策略。</summary>
    public const string OaAssigneeInvalid = "OA_ASSIGNEE_INVALID";
    /// <summary>请检查分支条件、优先级和兜底分支。</summary>
    public const string OaConditionInvalid = "OA_CONDITION_INVALID";
    /// <summary>流程未启用、未发布或版本已变化，请刷新后重试。</summary>
    public const string OaDefinitionUnavailable = "OA_DEFINITION_UNAVAILABLE";
    /// <summary>该流程仍有未办结申请，无法删除。</summary>
    public const string OaDefinitionInUse = "OA_DEFINITION_IN_USE";
    /// <summary>当前申请状态不允许该操作。</summary>
    public const string OaInstanceClosed = "OA_INSTANCE_CLOSED";
    /// <summary>该审批任务已处理或已失效，请刷新待办。</summary>
    public const string OaTaskClosed = "OA_TASK_CLOSED";
    /// <summary>只能退回发起人或本轮已经过的审批节点。</summary>
    public const string OaReturnInvalid = "OA_RETURN_INVALID";
    /// <summary>请检查加减签对象和当前审批顺序。</summary>
    public const string OaSignInvalid = "OA_SIGN_INVALID";
    /// <summary>请检查代理人和生效时间，不能向本人或循环代理。</summary>
    public const string OaDelegateInvalid = "OA_DELEGATE_INVALID";
    /// <summary>该时段已存在生效的代理设置。</summary>
    public const string OaDelegateOverlap = "OA_DELEGATE_OVERLAP";
    /// <summary>催办过于频繁，请稍后再试。</summary>
    public const string OaRemindLimited = "OA_REMIND_LIMITED";
    /// <summary>认证源配置不完整或地址不安全。</summary>
    public const string ProviderConfigInvalid = "AUTH_PROVIDER_CONFIG_INVALID";
    /// <summary>认证源不存在或未启用。</summary>
    public const string ProviderUnavailable = "AUTH_PROVIDER_UNAVAILABLE";
    /// <summary>认证源仍有绑定，不能删除或更换身份来源。</summary>
    public const string ProviderInUse = "AUTH_PROVIDER_IN_USE";
    /// <summary>外部身份验证失败。</summary>
    public const string ExternalAuthFailed = "EXTERNAL_AUTH_FAILED";
    /// <summary>该外部身份尚未绑定，请先登录后绑定。</summary>
    public const string ExternalUnbound = "EXTERNAL_IDENTITY_UNBOUND";
    /// <summary>该账号或外部身份已有绑定。</summary>
    public const string ExternalBound = "EXTERNAL_IDENTITY_CONFLICT";
    /// <summary>授权状态无效或已过期，请重新发起。</summary>
    public const string OAuthStateInvalid = "OAUTH_STATE_INVALID";

    /// <summary>请先配置高德地图 Web 服务 Key。</summary>
    public const string RegionAmapKeyMissing = "REGION_AMAP_KEY_MISSING";
    /// <summary>请选择三级或四级行政区划。</summary>
    public const string RegionAmapLevelInvalid = "REGION_AMAP_LEVEL_INVALID";
    /// <summary>当前租户正在同步行政区划，请稍后再试。</summary>
    public const string RegionAmapBusy = "REGION_AMAP_BUSY";
    /// <summary>高德地图拒绝了请求，请检查 Key、服务权限和配额。</summary>
    public const string RegionAmapRejected = "REGION_AMAP_REJECTED";
    /// <summary>行政区划同步失败，请稍后重试。</summary>
    public const string RegionAmapFailed = "REGION_AMAP_FAILED";
    /// <summary>行政区划父级成环。</summary>
    public const string RegionCycle = "REGION_CYCLE";
    /// <summary>模板含无效占位符。</summary>
    public const string TemplateVariableInvalid = "NOTIFICATION_TEMPLATE_VARIABLE_INVALID";
    /// <summary>报表超出查询或导出上限，请缩小筛选范围。</summary>
    public const string ReportBudget = "REPORT_BUDGET_EXCEEDED";
    /// <summary>导出超过 10000 行，请缩小筛选范围。</summary>
    public const string ExportLimit = "EXPORT_LIMIT_EXCEEDED";
    /// <summary>文件格式或工作表内容不正确。</summary>
    public const string SheetInvalid = "SPREADSHEET_INVALID";
    /// <summary>此缓存分组不允许清理。</summary>
    public const string CacheProtected = "CACHE_GROUP_PROTECTED";
    /// <summary>日志保留天数应为 1 到 3650。</summary>
    public const string ArchiveInvalid = "LOG_RETENTION_INVALID";
    /// <summary>文件仍被公告或头像使用。</summary>
    public const string FileReferenced = "FILE_REFERENCED";
    /// <summary>邮箱地址格式无效。</summary>
    public const string ProfileInvalid = "PROFILE_EMAIL_INVALID";
    /// <summary>请上传有效的 PNG、JPEG 或 WebP 头像。</summary>
    public const string AvatarInvalid = "AVATAR_INVALID";
    /// <summary>请选择 1 到 100 名成员。</summary>
    public const string MembersInvalid = "ROLE_MEMBERS_INVALID";
    /// <summary>登录已锁定，请在 {retryAfter} 秒后重试。</summary>
    public const string AccountLocked = "ACCOUNT_LOCKED";
    /// <summary>请指定套餐或功能菜单。</summary>
    public const string FeatureInvalid = "TENANT_FEATURE_INVALID";
    /// <summary>请选择已启用的套餐。</summary>
    public const string PackageInactive = "TENANT_PACKAGE_INACTIVE";
    /// <summary>请先解除企业与套餐的关联。</summary>
    public const string PackageInUse = "TENANT_PACKAGE_IN_USE";
    /// <summary>请输入不带身份信息的有效 HTTP 或 HTTPS 通知地址。</summary>
    public const string RuleWebhookInvalid = "NOTIFICATION_WEBHOOK_INVALID";
    /// <summary>时区无效。</summary>
    public const string RuleZoneInvalid = "NOTIFICATION_TIME_ZONE_INVALID";
    /// <summary>催办间隔应为 30 至 1440 分钟，每日上限应为 1 至 10 次。</summary>
    public const string RuleReminderInvalid = "NOTIFICATION_REMINDER_INVALID";
    /// <summary>工作时段应在 0 到 24 点之间，结束时间应晚于开始时间。</summary>
    public const string RuleHoursInvalid = "NOTIFICATION_HOURS_INVALID";
    /// <summary>请至少选择一个通知渠道。</summary>
    public const string RuleChannelRequired = "NOTIFICATION_CHANNEL_REQUIRED";
    /// <summary>通知业务类型无效。</summary>
    public const string RuleTypeInvalid = "NOTIFICATION_RULE_TYPE_INVALID";
    /// <summary>签名请求的正文超过上限。</summary>
    public const string OpenSize = "OPEN_API_BODY_TOO_LARGE";
    /// <summary>请先轮换应用密钥再进行签名调用。</summary>
    public const string OpenRotate = "OPEN_API_SECRET_ROTATION_REQUIRED";
    /// <summary>开放应用请求频率超限。</summary>
    public const string OpenLimited = "OPEN_API_RATE_LIMITED";
    /// <summary>开放应用未获得此接口的权限。</summary>
    public const string OpenScope = "OPEN_API_SCOPE_FORBIDDEN";
    /// <summary>开放应用已停用或到期。</summary>
    public const string OpenInactive = "OPEN_API_APP_INACTIVE";
    /// <summary>请求随机串已使用。</summary>
    public const string OpenReplay = "OPEN_API_REPLAY";
    /// <summary>请求时间戳无效或超出五分钟。</summary>
    public const string OpenTimestamp = "OPEN_API_TIMESTAMP_INVALID";
    /// <summary>开放应用身份或签名无效。</summary>
    public const string OpenInvalid = "OPEN_API_SIGNATURE_INVALID";
    /// <summary>当前通知状态不允许此操作。</summary>
    public const string NotificationTransitionInvalid = "NOTIFICATION_TRANSITION_INVALID";
    /// <summary>任务锁暂时不可用，请稍后重试。</summary>
    public const string TaskLockUnavailable = "TASK_LOCK_UNAVAILABLE";
    /// <summary>数据库迁移版本或校验和不匹配。</summary>
    public const string MigrationConflict = "MIGRATION_CONFLICT";
    /// <summary>语种代码、方向或每周首日无效。</summary>
    public const string LanguageInvalid = "LANGUAGE_INVALID";
    /// <summary>不能删除内置语种或修改语种代码。</summary>
    public const string LanguageProtected = "LANGUAGE_PROTECTED";
    /// <summary>请至少保留一种启用的语言。</summary>
    public const string LanguageLastActive = "LANGUAGE_LAST_ACTIVE";
    /// <summary>请先移除该语种的翻译词条。</summary>
    public const string LanguageInUse = "LANGUAGE_IN_USE";
    /// <summary>翻译对象、字段或语种无效。</summary>
    public const string TranslationInvalid = "TRANSLATION_INVALID";
    /// <summary>同一批次不能重复指定语种。</summary>
    public const string TranslationDuplicate = "TRANSLATION_DUPLICATE";
    /// <summary>参数类型或参数值无效。</summary>
    public const string ParameterInvalid = "PARAMETER_INVALID";
    /// <summary>不能删除内置参数或修改受保护的参数属性。</summary>
    public const string ParameterProtected = "PARAMETER_PROTECTED";
    /// <summary>此参数不允许企业覆盖。</summary>
    public const string ParameterOverrideForbidden = "PARAMETER_OVERRIDE_FORBIDDEN";
    /// <summary>存储类型或配置无效。</summary>
    public const string StorageProviderInvalid = "STORAGE_PROVIDER_INVALID";
    /// <summary>请选择安全的相对存储目录。</summary>
    public const string StoragePathInvalid = "STORAGE_PATH_INVALID";
    /// <summary>存储服务地址无效。</summary>
    public const string StorageEndpointInvalid = "STORAGE_ENDPOINT_INVALID";
    /// <summary>当前默认存储不可停用或删除，请先切换默认存储。</summary>
    public const string StorageDefaultProtected = "STORAGE_DEFAULT_PROTECTED";
    /// <summary>文件存储暂不可用。</summary>
    public const string StorageUnavailable = "STORAGE_UNAVAILABLE";
    /// <summary>请选择非空文件。</summary>
    public const string FileEmpty = "FILE_EMPTY";
    /// <summary>文件大小超过限制（{max} 字节）。</summary>
    public const string FileTooLarge = "FILE_TOO_LARGE";
    /// <summary>文件名无效，请移除路径或特殊字符。</summary>
    public const string FileNameInvalid = "FILE_NAME_INVALID";
    /// <summary>请选择账号或组织导入。</summary>
    public const string ImportKindInvalid = "IMPORT_KIND_INVALID";
    /// <summary>请按模板提交有效的 UTF-8 CSV 文件。</summary>
    public const string ImportFormatInvalid = "IMPORT_FORMAT_INVALID";
    /// <summary>导入行数应为 1 至 {max}。</summary>
    public const string ImportRowsInvalid = "IMPORT_ROWS_INVALID";
    /// <summary>文件内有重复的编码或账号。</summary>
    public const string ImportDuplicate = "IMPORT_DUPLICATE";
    /// <summary>组织或岗位不存在、已停用或不可用。</summary>
    public const string ImportReferenceInvalid = "IMPORT_REFERENCE_INVALID";
    /// <summary>请修正异常行或确认跳过。</summary>
    public const string ImportHasErrors = "IMPORT_HAS_ERRORS";
    /// <summary>预检已过期或已提交，请重新预检。</summary>
    public const string ImportTokenInvalid = "IMPORT_TOKEN_INVALID";
    /// <summary>预检后数据已变化，请重新预检。</summary>
    public const string ImportChanged = "IMPORT_CHANGED";
    /// <summary>内置数据集不可删除或修改编码。</summary>
    public const string DatasetProtected = "DATASET_PROTECTED";
    /// <summary>数据集未授权或已停用。</summary>
    public const string DatasetUnavailable = "DATASET_UNAVAILABLE";
    /// <summary>授权列表中存在无效的客户租户。</summary>
    public const string DatasetGrantInvalid = "DATASET_GRANT_INVALID";
    /// <summary>当前数据集未配置可执行的报表来源。</summary>
    public const string DatasetSourceUnsupported = "DATASET_SOURCE_UNSUPPORTED";
    /// <summary>报表已停用。</summary>
    public const string ReportDisabled = "REPORT_DISABLED";
    /// <summary>{field} 必须是有效的 JSON 对象或数组。</summary>
    public const string DocumentInvalid = "DOCUMENT_INVALID";
    /// <summary>纸张方向无效。</summary>
    public const string PrintOrientationInvalid = "PRINT_ORIENTATION_INVALID";
    /// <summary>不能结束当前会话。</summary>
    public const string OpsSelfKick = "OPS_SELF_KICK";
    /// <summary>任务正在运行，请稍后重试。</summary>
    public const string TaskRunning = "TASK_RUNNING";
    /// <summary>未注册此任务。</summary>
    public const string TaskUnsupported = "TASK_UNSUPPORTED";
    /// <summary>日志类别或时间范围无效。</summary>
    public const string AuditFilterInvalid = "AUDIT_FILTER_INVALID";
    /// <summary>授权范围包含未知端点。</summary>
    public const string OpenApiScopeInvalid = "OPEN_API_SCOPE_INVALID";
    /// <summary>每分钟调用上限必须是正整数。</summary>
    public const string OpenApiLimitInvalid = "OPEN_API_LIMIT_INVALID";
    /// <summary>请选择主库中的有效表。</summary>
    public const string CodegenTableInvalid = "CODEGEN_TABLE_INVALID";
    /// <summary>代码生成名称或列配置无效。</summary>
    public const string CodegenFieldInvalid = "CODEGEN_FIELD_INVALID";
    /// <summary>到期筛选范围无效。</summary>
    public const string ExpiryBucketInvalid = "EXPIRY_BUCKET_INVALID";
    /// <summary>常用应用不存在或无权访问。</summary>
    public const string ShortcutInvalid = "SHORTCUT_INVALID";
    /// <summary>公告选项 {field} 无效。</summary>
    public const string NoticeOptionInvalid = "NOTICE_OPTION_INVALID";
    /// <summary>请选择有效的公告受众。</summary>
    public const string NoticeAudienceInvalid = "NOTICE_AUDIENCE_INVALID";
    /// <summary>当前没有可接收公告的人员，请重新核对受众。</summary>
    public const string NoticeAudienceEmpty = "NOTICE_AUDIENCE_EMPTY";
    /// <summary>公告状态已变化或不允许此操作，请刷新。</summary>
    public const string NoticeStateInvalid = "NOTICE_STATE_INVALID";
    /// <summary>请提供公告版本信息。</summary>
    public const string NoticeVersionRequired = "NOTICE_VERSION_REQUIRED";
    /// <summary>公告内容已更新，请核对最新版本。</summary>
    public const string NoticeContentConflict = "NOTICE_CONTENT_CONFLICT";
    /// <summary>预约时间必须晚于当前时间。</summary>
    public const string NoticeScheduleInvalid = "NOTICE_SCHEDULE_INVALID";
    /// <summary>通知筛选条件无效。</summary>
    public const string NotificationFilterInvalid = "NOTIFICATION_FILTER_INVALID";
    /// <summary>通知跳转地址无效。</summary>
    public const string NotificationTargetInvalid = "NOTIFICATION_TARGET_INVALID";
    /// <summary>请输入图形验证码。</summary>
    public const string CaptchaRequired = "CAPTCHA_REQUIRED";
    /// <summary>验证码错误，请换一张重试。</summary>
    public const string CaptchaInvalid = "CAPTCHA_INVALID";
    /// <summary>验证码已过期或已使用，请换一张。</summary>
    public const string CaptchaExpired = "CAPTCHA_EXPIRED";
    /// <summary>请提供刷新令牌。</summary>
    public const string RefreshTokenRequired = "REFRESH_TOKEN_REQUIRED";
    /// <summary>刷新令牌无效，请重新登录。</summary>
    public const string RefreshTokenInvalid = "REFRESH_TOKEN_INVALID";
    /// <summary>刷新令牌已过期，请重新登录。</summary>
    public const string RefreshTokenExpired = "REFRESH_TOKEN_EXPIRED";
    /// <summary>请填写 {field}。</summary>
    public const string FieldRequired = "FIELD_REQUIRED";
    /// <summary>{field} 最多允许 {max} 个字符。</summary>
    public const string FieldTooLong = "FIELD_TOO_LONG";
    /// <summary>{field} 格式不正确。</summary>
    public const string FieldFormatInvalid = "FIELD_FORMAT_INVALID";
    /// <summary>请检查请求字段的类型和必填项。</summary>
    public const string ModelValidationFailed = "MODEL_VALIDATION_FAILED";
    /// <summary>请提交格式正确的 JSON 请求体。</summary>
    public const string RequestBodyInvalid = "REQUEST_BODY_INVALID";
    /// <summary>页码应在 {min} 到 {max} 之间。</summary>
    public const string PageInvalid = "PAGE_INVALID";
    /// <summary>每页条数应在 {min} 到 {max} 之间。</summary>
    public const string PageSizeInvalid = "PAGE_SIZE_INVALID";
    /// <summary>排序方向必须为 asc 或 desc。</summary>
    public const string SortOrderInvalid = "SORT_ORDER_INVALID";
    /// <summary>不支持按该字段排序。</summary>
    public const string SortFieldInvalid = "SORT_FIELD_INVALID";
    /// <summary>请选择启用或停用。</summary>
    public const string StatusInvalid = "STATUS_INVALID";
    /// <summary>标记必须为 Y 或 N。</summary>
    public const string FlagInvalid = "FLAG_INVALID";
    /// <summary>密码长度应为 {min} 到 {max} 位。</summary>
    public const string PasswordLengthInvalid = "PASSWORD_LENGTH_INVALID";
    /// <summary>当前密码不正确。</summary>
    public const string CurrentPasswordInvalid = "CURRENT_PASSWORD_INVALID";
    /// <summary>此账号未设置本地密码，请重新登录。</summary>
    public const string LocalPasswordUnavailable = "LOCAL_PASSWORD_UNAVAILABLE";
    /// <summary>请填写新密码。</summary>
    public const string NewPasswordRequired = "NEW_PASSWORD_REQUIRED";
    /// <summary>新密码不能与当前密码相同。</summary>
    public const string PasswordUnchanged = "PASSWORD_UNCHANGED";
    /// <summary>请选择共享库或独立库。</summary>
    public const string TenantTypeInvalid = "TENANT_TYPE_INVALID";
    /// <summary>租户绑定域名无效。</summary>
    public const string TenantHostInvalid = "TENANT_HOST_INVALID";
    /// <summary>切换隔离模式需先迁移租户数据。</summary>
    public const string TenantIsolationChangeNotAllowed = "TENANT_ISOLATION_CHANGE_NOT_ALLOWED";
    /// <summary>数据库标识仅允许字母、数字、下划线和连字符，不能使用主库标识。</summary>
    public const string TenantConfigIdInvalid = "TENANT_CONFIG_ID_INVALID";
    /// <summary>数据库标识和数据库类型不可变更。</summary>
    public const string TenantConfigIdImmutable = "TENANT_CONFIG_ID_IMMUTABLE";
    /// <summary>不支持该数据库类型。</summary>
    public const string TenantDbTypeInvalid = "TENANT_DB_TYPE_INVALID";
    /// <summary>SQLite 独立库文件名须与配置标识一致。</summary>
    public const string TenantSqlitePathInvalid = "TENANT_SQLITE_PATH_INVALID";
    /// <summary>请指定数据库连接。</summary>
    public const string TenantConnectionRequired = "TENANT_CONNECTION_REQUIRED";
    /// <summary>从库连接须为 JSON 字符串数组，且不得包含空项。</summary>
    public const string TenantSlaveConnectionsInvalid = "TENANT_SLAVE_CONNECTIONS_INVALID";
    /// <summary>SQLite 不支持从库。</summary>
    public const string TenantSqliteReplicasUnsupported = "TENANT_SQLITE_REPLICAS_UNSUPPORTED";
    /// <summary>续期须同时提供到期时间和版本号。</summary>
    public const string TenantRenewalInvalid = "TENANT_RENEWAL_INVALID";
    /// <summary>上级组织不能是本组织或其下级。</summary>
    public const string OrgParentCycle = "ORG_PARENT_CYCLE";
    /// <summary>组织类型无效。</summary>
    public const string OrgTypeInvalid = "ORG_TYPE_INVALID";
    /// <summary>菜单类型无效。</summary>
    public const string MenuTypeInvalid = "MENU_TYPE_INVALID";
    /// <summary>菜单作用域无效。</summary>
    public const string MenuScopeInvalid = "MENU_SCOPE_INVALID";
    /// <summary>上级菜单不能是本菜单或其下级。</summary>
    public const string MenuParentCycle = "MENU_PARENT_CYCLE";
    /// <summary>上级菜单不存在、类型不符或不在同一作用域。</summary>
    public const string MenuParentInvalid = "MENU_PARENT_INVALID";
    /// <summary>请输入有效的站内菜单路径。</summary>
    public const string MenuRouteInvalid = "MENU_ROUTE_INVALID";
    /// <summary>外部链接仅支持 HTTPS 地址，且不能包含用户信息或回环地址。</summary>
    public const string MenuExternalUrlInvalid = "MENU_EXTERNAL_URL_INVALID";
    /// <summary>数据范围应在 {min} 到 {max} 之间。</summary>
    public const string RoleScopeInvalid = "ROLE_SCOPE_INVALID";
    /// <summary>自定义数据范围须选择至少一个组织。</summary>
    public const string RoleCustomOrgsRequired = "ROLE_CUSTOM_ORGS_REQUIRED";
    /// <summary>授权组织不存在或已停用。</summary>
    public const string RoleOrgInvalid = "ROLE_ORG_INVALID";
    /// <summary>角色已停用。</summary>
    public const string RoleDisabled = "ROLE_DISABLED";
    /// <summary>权限码不能为空。</summary>
    public const string RolePermissionEmpty = "ROLE_PERMISSION_EMPTY";
    /// <summary>手机号格式无效。</summary>
    public const string UserPhoneInvalid = "USER_PHONE_INVALID";
    /// <summary>性别选项无效。</summary>
    public const string UserGenderInvalid = "USER_GENDER_INVALID";
    /// <summary>所选组织已停用。</summary>
    public const string UserOrgDisabled = "USER_ORG_DISABLED";
    /// <summary>所选岗位已停用。</summary>
    public const string UserPositionDisabled = "USER_POSITION_DISABLED";
    /// <summary>员工状态无效。</summary>
    public const string UserEmployeeStatusInvalid = "USER_EMPLOYEE_STATUS_INVALID";
    /// <summary>用工性质无效。</summary>
    public const string UserEmploymentTypeInvalid = "USER_EMPLOYMENT_TYPE_INVALID";
    /// <summary>字典项归属仅允许系统公共或企业私有，且须与当前空间匹配。</summary>
    public const string DictOwnerInvalid = "DICT_OWNER_INVALID";
    /// <summary>字典扩展数据必须是有效的 JSON。</summary>
    public const string DictExtDataInvalid = "DICT_EXT_DATA_INVALID";
    /// <summary>登录信息无效或已失效。</summary>
    public const string Unauthorized = "UNAUTHORIZED";
    /// <summary>账号或密码不正确。</summary>
    public const string LoginFailed = "LOGIN_FAILED";
    /// <summary>无权执行此操作。</summary>
    public const string Forbidden = "FORBIDDEN";
    /// <summary>请先修改初始密码。</summary>
    public const string PasswordChangeRequired = "PASSWORD_CHANGE_REQUIRED";
    /// <summary>当前租户服务已到期，请联系平台运营人员。</summary>
    public const string TenantExpired = "TENANT_EXPIRED";
    /// <summary>当前租户已停用。</summary>
    public const string TenantDisabled = "TENANT_DISABLED";
    /// <summary>无权切换至该租户。</summary>
    public const string TenantSwitchForbidden = "TENANT_SWITCH_FORBIDDEN";
    /// <summary>所选租户与当前域名不匹配。</summary>
    public const string TenantHostMismatch = "TENANT_HOST_MISMATCH";
    /// <summary>不能授予超出当前权限的菜单或权限码。</summary>
    public const string RoleGrantForbidden = "ROLE_GRANT_FORBIDDEN";
    /// <summary>授权的数据范围超出了当前权限。</summary>
    public const string RoleScopeForbidden = "ROLE_SCOPE_FORBIDDEN";
    /// <summary>不能修改自己所属的角色。</summary>
    public const string RoleSelfEditForbidden = "ROLE_SELF_EDIT_FORBIDDEN";
    /// <summary>不能通过此操作修改管理员或本人账号。</summary>
    public const string UserProtected = "USER_PROTECTED";
    /// <summary>不允许设置该账号类型。</summary>
    public const string UserAccountTypeForbidden = "USER_ACCOUNT_TYPE_FORBIDDEN";
    /// <summary>仅平台超级管理员可维护系统字典。</summary>
    public const string DictSystemForbidden = "DICT_SYSTEM_FORBIDDEN";
    /// <summary>当前租户无权维护此字典。</summary>
    public const string DictTenantForbidden = "DICT_TENANT_FORBIDDEN";
    /// <summary>不能更改字典项的类型或归属。</summary>
    public const string DictOwnerImmutable = "DICT_OWNER_IMMUTABLE";
    /// <summary>记录不存在。</summary>
    public const string NotFound = "NOT_FOUND";
    /// <summary>请求的接口不存在。</summary>
    public const string EndpointNotFound = "ENDPOINT_NOT_FOUND";
    /// <summary>此接口不支持该请求方法。</summary>
    public const string MethodNotAllowed = "METHOD_NOT_ALLOWED";
    /// <summary>记录已变更，请刷新。</summary>
    public const string VersionConflict = "VERSION_CONFLICT";
    /// <summary>编码或值已存在。</summary>
    public const string Duplicate = "DUPLICATE";
    /// <summary>租户编码或绑定域名已存在。</summary>
    public const string TenantDuplicate = "TENANT_DUPLICATE";
    /// <summary>数据库标识已存在。</summary>
    public const string TenantConfigIdDuplicate = "TENANT_CONFIG_ID_DUPLICATE";
    /// <summary>默认平台租户不可停用、删除或更改核心设置。</summary>
    public const string PlatformTenantProtected = "PLATFORM_TENANT_PROTECTED";
    /// <summary>系统内置字典不可删除、停用或更改关键属性。</summary>
    public const string DictTypeProtected = "DICT_TYPE_PROTECTED";
    /// <summary>枚举字典为只读。</summary>
    public const string DictEnumReadOnly = "DICT_ENUM_READ_ONLY";
    /// <summary>请先移除该类型下的字典项。</summary>
    public const string DictTypeInUse = "DICT_TYPE_IN_USE";
    /// <summary>系统必需的字典值不可更改、停用或删除。</summary>
    public const string DictItemProtected = "DICT_ITEM_PROTECTED";
    /// <summary>该字典值正在使用。</summary>
    public const string DictItemInUse = "DICT_ITEM_IN_USE";
    /// <summary>不可删除内置菜单或修改受保护的菜单属性。</summary>
    public const string MenuProtected = "MENU_PROTECTED";
    /// <summary>请先移除下级菜单。</summary>
    public const string MenuHasChildren = "MENU_HAS_CHILDREN";
    /// <summary>组织仍有下级、账号或角色授权引用。</summary>
    public const string OrgInUse = "ORG_IN_USE";
    /// <summary>岗位仍有账号使用。</summary>
    public const string PositionInUse = "POSITION_IN_USE";
    /// <summary>角色仍有账号使用。</summary>
    public const string RoleInUse = "ROLE_IN_USE";
    /// <summary>不支持该请求内容类型。</summary>
    public const string UnsupportedMediaType = "UNSUPPORTED_MEDIA_TYPE";
    /// <summary>请求过于频繁，请稍后再试。</summary>
    public const string TooManyRequests = "TOO_MANY_REQUESTS";
    /// <summary>操作失败，请联系管理员。</summary>
    public const string InternalError = "INTERNAL_ERROR";
    /// <summary>请求无效。</summary>
    public const string RequestError = "REQUEST_ERROR";
    /// <summary>根组织不可停用、删除或合并。</summary>
    public const string OrgRootProtected = "ORG_ROOT_PROTECTED";
    /// <summary>菜单仍被授权或引用。</summary>
    public const string MenuInUse = "MENU_IN_USE";
    /// <summary>授权范围已变化，请重新预演并确认。</summary>
    public const string GrantReviewRequired = "GRANT_REVIEW_REQUIRED";
    /// <summary>链接无效或已过期。</summary>
    public const string LinkInvalid = "LINK_INVALID";
    /// <summary>邮件服务暂不可用。</summary>
    public const string MailUnavailable = "MAIL_UNAVAILABLE";
    /// <summary>当前会话管理策略不允许此操作。</summary>
    public const string SessionPolicyDenied = "SESSION_POLICY_DENIED";
    /// <summary>外部验证服务暂不可用。</summary>
    public const string ExternalChallengeUnavailable = "EXTERNAL_CHALLENGE_UNAVAILABLE";
    /// <summary>请稍候再尝试登录。</summary>
    public const string LoginWait = "LOGIN_WAIT";
    /// <summary>临时密码已过期，请联系管理员。</summary>
    public const string TemporaryExpired = "TEMPORARY_EXPIRED";
    /// <summary>密码强度至少需要 {min} 分。</summary>
    public const string PasswordScoreInvalid = "PASSWORD_SCORE_INVALID";
    /// <summary>该文件不支持在线预览。</summary>
    public const string FilePreviewUnsupported = "FILE_PREVIEW_UNSUPPORTED";
    /// <summary>请选择有效的接收人或组织。</summary>
    public const string FileTransferInvalid = "FILE_TRANSFER_INVALID";
    /// <summary>文件已超过回收站保留期。</summary>
    public const string FileTrashExpired = "FILE_TRASH_EXPIRED";
    /// <summary>文件可见范围无效。</summary>
    public const string FileVisibilityInvalid = "FILE_VISIBILITY_INVALID";
    /// <summary>请检查报表字段、筛选条件、排序或聚合方式。</summary>
    public const string ReportDefinitionInvalid = "REPORT_DEFINITION_INVALID";
    /// <summary>请检查打印绑定、布局或业务记录 ID。</summary>
    public const string PrintBindingInvalid = "PRINT_BINDING_INVALID";
    /// <summary>该模板已退役，仅可查看。</summary>
    public const string PrintRetired = "PRINT_RETIRED";
    /// <summary>请先发布并启用打印模板。</summary>
    public const string PrintNotPublished = "PRINT_NOT_PUBLISHED";
    /// <summary>调度表达式、间隔或错过策略无效。</summary>
    public const string TaskScheduleInvalid = "TASK_SCHEDULE_INVALID";
    /// <summary>该执行不允许重试或已重试。</summary>
    public const string TaskRetryDenied = "TASK_RETRY_DENIED";
    /// <summary>任务已禁用，不能手动执行。</summary>
    public const string TaskDisabled = "TASK_DISABLED";
    /// <summary>请先解除主子表关联。</summary>
    public const string GeneratorReference = "GENERATOR_REFERENCE";
    /// <summary>开放策略参数无效。</summary>
    public const string OpenPolicyInvalid = "OPEN_POLICY_INVALID";
    /// <summary>开放端点未启用。</summary>
    public const string OpenDisabled = "OPEN_DISABLED";
    /// <summary>开放端点维护中。</summary>
    public const string OpenMaintenance = "OPEN_MAINTENANCE";
    /// <summary>请提供有效的幂等键。</summary>
    public const string OpenIdempotencyRequired = "OPEN_IDEMPOTENCY_REQUIRED";
    /// <summary>幂等键冲突、已签发或请求仍在处理。</summary>
    public const string OpenRequestConflict = "OPEN_REQUEST_CONFLICT";
    /// <summary>该批次已达到重试上限。</summary>
    public const string OpenRetryLimit = "OPEN_RETRY_LIMIT";
    /// <summary>请求项数超过批次上限。</summary>
    public const string OpenBatchLimit = "OPEN_BATCH_LIMIT";
}
