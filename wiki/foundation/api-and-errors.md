---
title: 接口契约与错误体系：统一响应、错误码、验证码与认证、打印/导入导出/回调
module: foundation.api-errors
scope: fullstack
code_paths:
  - server/src/LuXiu.Core/Infrastructure/Http/
  - server/src/LuXiu.Core/Localization/
  - server/src/LuXiu.Core/Infrastructure/Captcha.cs
  - server/src/LuXiu.Core/Infrastructure/Workbooks.cs
  - server/src/LuXiu.Web.Entry/Infrastructure/Errors.cs
  - web/src/utils/apiClient.ts
updated: 2026-12-31
---

# 接口契约与错误体系：统一响应、错误码、验证码与认证、打印/导入导出/回调

业务接口位于 `/api/v1`（健康检查在 `/health*`，开放接口在 `/api/v1/open`）。常规成功响应使用 `Result<T>`，文件与流式响应按各自契约传输。业务错误返回 `ErrorBody{code,message,details,traceId}`；错误码共 242 个且全部有中英文模板与 HTTP 状态，客户端按稳定 `code` 分支、用 `traceId` 联查。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 统一成功体与基类 | `server/src/LuXiu.Core/Infrastructure/Http/Api.cs`（`Result<T>`、`Api.Send`、`Api.Done`、`CreatesResource`） |
| 错误体与异常 | `server/src/LuXiu.Core/Infrastructure/Http/ErrorBody.cs`、`server/src/LuXiu.Core/Localization/Fault.cs`、`server/src/LuXiu.Web.Entry/Infrastructure/Errors.cs` |
| 错误目录 | `server/src/LuXiu.Core/Localization/ErrorCodes.cs`（242 常量）、`ErrorCatalog.cs`（242 条状态 + 中英文）、`BuiltInErrorMessageLocalizer.cs`、`IErrorMessageLocalizer.cs` |
| 错误与标签本地化 | `server/src/LuXiu.Core/Modules/Configuration/Services/LocalizedErrorService.cs`、`server/src/LuXiu.Core/Localization/{OutputLabels,BuiltInLabels}.cs`、`Infrastructure/Http/RequestLanguage.cs` |
| 分页 | `server/src/LuXiu.Core/Infrastructure/Pagination.cs`（`Query`、`Page<T>`） |
| 权限与作用域特性 | `server/src/LuXiu.Core/Infrastructure/Http/{Permissions,OpenScopeAttribute}.cs` |
| 验证码 | `server/src/LuXiu.Core/Infrastructure/{Captcha,RequestLimits}.cs`、`Modules/Tenancy/Api/AuthController.cs` |
| 认证 | `server/src/LuXiu.Core/Modules/Tenancy/Api/{AuthController,ExternalAuthController,AuthProvidersController,ProfilesController}.cs`、`Services/{AuthService,LoginEntryService,AccountDirectoryService,SignInService,TotpService,CaptchaIssueService,ExternalAuthService,OidcService}.cs`、`Infrastructure/{Sessions,RefreshTickets}.cs` |
| 导入导出 | `server/src/LuXiu.Core/Infrastructure/Workbooks.cs`、`Modules/Organization/Services/OrganizationImportService.cs`、`Modules/Operations/Services/ManagementListService.cs`、`Api/ExportsController.cs` |
| 打印 | `server/src/LuXiu.Application/Modules/Reporting/Services/PrintTemplateService.cs`、`server/src/LuXiu.Application/Modules/Reporting/Domain/PrintDocument.cs`、`Api/PrintTemplatesController.cs` |
| 回调 | `server/src/LuXiu.Application/Modules/Oa/Services/{OaWebhookService,OaDeliveryHandler}.cs`、`server/src/LuXiu.Application/Modules/Collaboration/Services/{NotificationChannelService,WebhookChannelService}.cs` |
| 前端客户端 | `web/src/utils/apiClient.ts`、`web/src/types/v1.generated.ts` |

## 2. 接口契约概览

### 2.1 路由前缀与规模（实查）

| 事实 | 值 |
| --- | --- |
| 业务前缀 | `/api/v1`（控制器 `[Route("api/v1/...")]`；`Signed*Controller.cs` 为同域开放接口分部类，路由写绝对路径 `/api/v1/open/...`） |
| 控制器 / 动作 | 63 个 `*Controller.cs` 文件，按程序集区分同名类型并合并分部类后为 49 个控制器。481 个动作方法对应 482 个 HTTP 方法与路径组合，`EmployeeAccountController.Disconnect` 同时声明两个 DELETE 路由 |
| 生成类型 | OpenAPI 3.0.4 与 [v1.generated.ts](../../web/src/types/v1.generated.ts) 的 370 条路径、482 个操作和控制器逐项匹配。接口按 GET 216、POST 153、PUT 67、DELETE 40、PATCH 6 统计 |
| 报表来源 | `GET /api/v1/report-datasets/source-options`（`datasets.manage`）返回 `data`，`GET /api/v1/reports/options`（`report.view` 或 `report.manage`）返回 `data.sources`。两处均为 `ReportSourceOption[]`，每项含 `value`、`label`、`fields`。字段及筛选候选值见[报表目录与选项](../modules/reporting-and-datasets.md) |
| 按模块分布（文件 / 类型 / 动作） | Tenancy 11/9/84、Organization 6/4/59、Configuration 12/9/73、File 3/2/30、Operations 7/6/49、OpenApi 4/4/23、Devtools 2/2/18、Collaboration 9/6/55、Oa 4/4/57、Reporting 5/3/33 |
| 健康检查 | `GET /health`、`GET /health/live`、`GET /health/ready`（`MonitoringController`，`[AllowAnonymous]`） |
| 公共语言包 | `GET /api/v1/languages/active`、`GET /api/v1/languages/{code}/bundle`（`[AllowAnonymous]`） |
| 实时 | `/hubs/realtime`（SignalR） |
| 接口文档 | [Program.cs](../../server/src/LuXiu.Web.Entry/Program.cs) 提供 `/swagger` 与 `/swagger/v1/swagger.json`。Development 和 Testing 另挂载 `/scalar`，Scalar.AspNetCore 3.6.0 读取同一份 v1 JSON，关闭 Agent 与遥测。文档页面及 SignalR 不计入控制器操作 |

### 2.2 统一成功响应

```csharp
public record Result<T>(T Data, string TraceId, string Code = "OK", string Message = "success");
```

- `Api.Send(data)`：POST 且 `CreatesResource(path)` 为真时返回 **201**，否则 200；`TraceId` 取 `Activity.Current?.Id ?? HttpContext.TraceIdentifier`。
- `Api.Done()`：返回 `Result<bool>`（`data: true`）。
- [Api.CreatesResource](../../server/src/LuXiu.Core/Infrastructure/Http/Api.cs) 排除认证、账号验密、开放用户批量调动和开放公告动作，也排除审批任务与实例、角色、导出、通知、公告、组织导入等路径下的动作。以 `/reset`、`/restore`、`/test`、`/preview`、`/query`、`/export` 等结尾的操作同样返回 200。路径和后缀的完整判断见该方法。

### 2.3 分页与主键

| 规则 | 实现 |
| --- | --- |
| 请求 | `Query`：`page`（从 1 开始）、`pageSize`、`keyword`、`sortBy`、`sortOrder`（`asc`/`desc`）、`status` |
| 生效容量 | `ApiGuard` 对每个 `Query` 参数调用 `page.ConfigureSize(parameters, parameters.MaximumPageSize)`：未显式指定时用当前租户 `pagination.defaultSize`，上限为 `pagination.max_size`（内置 100）；越界抛 `PAGE_SIZE_INVALID`（`details.min`、`details.max`） |
| 响应 | `Page<T>(items, total, page, pageSize)`；`page` 字段序列化为 `page` |
| 排序 | `Query.Read` 只接受映射到真实列且未标 `[JsonIgnore]` 的属性，否则 `SORT_FIELD_INVALID`；非主键排序追加 `id` 同向排序保证稳定 |
| 导出 | `ExportAll = true` 时忽略分页，最多 10000 行，超出抛 `EXPORT_LIMIT_EXCEEDED` |
| 主键 | `long` 主键以十进制字符串传输，Swagger 将 `long` 映射为 `string`。宿主域标识为 `"0"`。OA 表单的 [validId](../../web/src/modules/oa/model/formModel.ts) 只接受正整数形式的关联标识，不能用来判断宿主域 |

### 2.4 企业配置恢复默认

以下 12 个 POST 操作都不发送请求体，成功状态码为 200。路径标识和查询参数见下表，成功后读取 `data` 并刷新对应视图。页面使用查询结果中的稳定 ID 或编码，按 `canReset` 和管理权限展示操作。单键恢复另看 `overriddenKeys`。审计列按 [logPresentation.ts](../../web/src/modules/operations/model/logPresentation.ts) 中的资源名与动作联合解释，区分配置恢复、密码重置和文件还原。

| 方法与路径 | 所需权限 | `data` 类型 | 审计映射 | 作用范围 |
| --- | --- | --- | --- | --- |
| `POST /api/v1/dict-items/{id}/reset` | `dict.manage` | `DictItem` | `Dict.RESETITEM` | 移除当前企业的选项覆盖，保留同组其他自建项 |
| `POST /api/v1/parameters/{id}/reset` | `settings.manage` | `Parameter` | `Parameters.RESET` | 仅可恢复企业可覆盖的参数。审批扫描间隔与任务联动 |
| `POST /api/v1/languages/{id}/reset` | `languages.manage` | `Language` | `Languages.RESET` | 恢复语种目录配置，独立于界面词条内容 |
| `POST /api/v1/languages/{code}/bundle/reset` | `languages.manage` | `LanguageBundle` | `Languages.RESTORE` | 可带查询参数 `key` 与草稿 `version`。不传键恢复整包，指定键时同步恢复草稿与发布值 |
| `POST /api/v1/regions/reset` | `settings.manage` | `Boolean` | `Regions.RESET` | 移除本企业区划并重新使用全局区划 |
| `POST /api/v1/notification-rules/{businessType}/reset` | `settings.manage` | `NotificationRuleView` | `NotificationRules.RESET` | 仅移除当前企业该业务规则覆盖，返回最新全局值，剔除宿主 Webhook 地址及开关 |
| `POST /api/v1/notification-templates/{id}/reset` | `settings.manage` | `NotificationTemplateView` | `NotificationTemplates.RESET` | 按业务类型、渠道和语种恢复模板 |
| `POST /api/v1/report-datasets/{id}/reset` | `datasets.manage` | `ReportDataset` | `ReportDatasets.RESET` | 恢复内置数据集并清除当前企业对此数据集的授权增量 |
| `POST /api/v1/open-api/settings/{code}/reset` | `settings.manage` | `EndpointPolicy` | `OpenPolicies.RESET` | 恢复企业域端点的策略 |
| `POST /api/v1/open-api/defaults/reset` | `settings.manage` | `OpenDefaults` | `OpenPolicies.RESETDEFAULTS` | 恢复开放应用的默认策略 |
| `POST /api/v1/audit/archive-settings/reset` | `ops.manage` | `LogArchiveSetting` | `Archive.RESET` | 恢复归档策略及关联任务 |
| `POST /api/v1/ops/tasks/{id}/reset` | `ops.manage` | `ScheduledTask` | `Operations.RESETTASK` | 恢复业务任务，按任务类型联动归档策略或审批扫描参数 |

### 2.5 业务译文与表结构

- `GET /api/v1/lang-texts/menu-options` 需要 `languages.manage`，返回扁平树节点 `{id,parentId,title,sortNo}[]`。维护译文无需菜单管理权限。列表 `GET /api/v1/lang-texts` 和详情 `GET /api/v1/lang-texts/{id}` 均由服务端填充只读 `targetLabel`。
- `DELETE /api/v1/lang-texts/{id}` 需要 `languages.manage`。删除企业覆盖时回到全局译文，自建记录按本域删除。其与界面语言包恢复是独立操作，详见[语言与词条](../modules/system-config.md)。
- `GET /api/v1/operations/schema/tables` 需要 `ops.view`，可用 `keyword` 过滤。返回 `TableDiff[]`，包括 `tableName`、`entity`、`exists`、`columns`、`missingColumns`、`extraColumns`、`relations`。结构浏览只查询，详见[运维与审计](../modules/ops-and-audit.md)。

## 3. 统一错误体系

```mermaid
flowchart LR
  A["业务代码 throw new Fault(code, details)"] --> B["Errors 中间件 catch"]
  C["模型校验失败"] --> D["InvalidModelStateResponseFactory → RequestLanguage.Validation"] --> B
  E["框架返回 4xx/5xx（/api 路径，响应未开始）"] --> B
  B --> F["Errors.Convert：Fault 原样；唯一约束 → DUPLICATE；BadHttpRequestException → Fault.Http；其他 → INTERNAL_ERROR"]
  F --> G["Errors.Body：Cache-Control: no-store；details.retryAfter → Retry-After；IErrorMessageLocalizer.Localize；Content-Language"]
  G --> H["ErrorBody { code, message, details, traceId }"]
```

| 组成 | 事实 |
| --- | --- |
| `ErrorBody` | `record ErrorBody(string Code, string Message, object Details, string TraceId)` |
| `Fault` | `Status` 取自 `ErrorCatalog.All[code].Status`；快捷构造 `Denied()`（`FORBIDDEN`）、`Login()`（`UNAUTHORIZED`）、`Missing()`（`NOT_FOUND`）、`Conflict()`（`VERSION_CONFLICT`）、`Duplicate()`（`DUPLICATE`）、`Http(status)`（401/403/404/405/415/429/5xx 映射） |
| 目录规模 | `ErrorCodes` 242 个常量 ↔ `ErrorCatalog` 242 条 `ErrorDefinition(Status, Chinese, English)` |
| 错误翻译候选 | `GET /api/v1/lang-texts/error-options` 需 `languages.manage`。`LanguageTextsController.ErrorOptions` 将 `ErrorCatalog.All` 的 242 项按错误码（`StringComparer.Ordinal`）排序，返回 `TranslationErrorOption[]`，`value` 为错误码，`label` 为请求语言对应的英文或中文内置提示。 |
| 状态分布示例 | 400 参数/业务校验（`OA_FLOW_INVALID`、`FIELD_TOO_LONG` 等）、401 认证（`UNAUTHORIZED`、`EXTERNAL_AUTH_FAILED`）、403 权限（`FORBIDDEN`、`OA_ACTION_DISABLED`、`EXTERNAL_IDENTITY_UNBOUND`）、404（`NOT_FOUND`、`ENDPOINT_NOT_FOUND`）、409 并发与状态（`VERSION_CONFLICT`、`OA_INSTANCE_CLOSED`、`OA_TASK_CLOSED`、`OA_DEFINITION_UNAVAILABLE`、`MIGRATION_CONFLICT`）、429 限流（`TOO_MANY_REQUESTS`、`OA_REMIND_LIMITED`）、502 外部依赖（`REGION_AMAP_REJECTED`、`REGION_AMAP_FAILED`）、500（`INTERNAL_ERROR`） |
| 动态参数 | 模板参数放 `details`（如 `FIELD_TOO_LONG` 带 `field`/`max`；`MODEL_VALIDATION_FAILED` 带 `details.fields` 字段名数组；租户到期带字符串 `details.tenantId`）；**不回传绑定器原始消息或用户提交的值** |
| 模型校验 | `RequestLanguage.Validation` 只暴露公开参数/属性名（驼峰），无字段名时返回 `REQUEST_BODY_INVALID` |
| 数据库译文 | `LocalizedErrorService` 优先查 `SysErrorCode`（实体 ID `0` + 大写错误码）的译文，查无或服务不可用时回退内置双语目录，并回写 `Content-Language` |
| 语言选择 | `RequestLanguage.Resolve` 按 `Accept-Language` 权重匹配启用语种（精确优先，其次同主语言），无匹配优先 `zh-CN`；响应加 `Vary: Accept-Language` |
| 前端处理 | `apiClient.ts` 导出的 `ApiError` 暴露 `status`/`body`/`retryAfterSeconds`/`code`；`resolveApiErrorMessage` 优先同语种业务译文，过滤含堆栈/网络诊断的消息 |

## 4. 验证码与认证流程

### 4.1 验证码（`Captchas` + `RequestLimits`）

| 模式（`captcha.mode`） | 签发与校验 |
| --- | --- |
| `ARITHMETIC`（内置初值） | `GET /api/v1/auth/captcha` 返回动态 GIF 个位数加减算式，填写结果（最多两位数） |
| `ANIMATED` | 四位动态 GIF，答案不区分大小写 |
| `ALTCHA` | `GET /api/v1/auth/captcha` 返回 `mode`、`captchaId`、`expiresIn`、`challenge`，`imageBase64` 为空。客户端将签名挑战原样交给本地组件，向 `POST /api/v1/auth/captcha/verify` 提交 `{captchaId, payload}`。`payload` 是组件输出的完整 Base64 字符串，最多 16 384 字符，请求体上限 20 KiB |
| `TURNSTILE` | 使用 Cloudflare 组件；须先保存 `captcha.site_key`、`captcha.secret`（`captcha.verify_url` 默认官方地址），登录时提交 `challengeResponse` |

| 规则 | 值 / 实现 |
| --- | --- |
| 开关与时效 | `captcha.enabled` 初值 1；`captcha.ttl_seconds` 默认 120 秒 |
| 签发限流 | [CaptchaIssueService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/CaptchaIssueService.cs) 在生成验证码前按工作域和直连来源 IP 分区，代理共用出口时注意共享额度。`captcha.issue_window_seconds` 和 `captcha.issue_limit` 初值均为 60 |
| 原子消费 | `ISessions` 分别保存图形答案摘要、受保护的 ALTCHA 验证材料及通行码摘要。ALTCHA 先消费挑战再校验，失败需重新签发。成功返回 `CaptchaPass{captchaId,captchaCode,expiresIn}`，有效期为 `min(60, captcha.ttl_seconds)` 秒，只用于一次登录 |
| 工作域隔离 | 图形答案与通行码键为 `{tenantId}:captcha:{id}`，签名材料键为 `{tenantId}:captcha:altcha:{id}`。签发、校验和登录使用同一域名与挑战上下文。统一登录不传企业参数，未绑定域名时使用宿主挑战策略。显式按编码限定时，相应请求使用一致的 `tenantCode` |
| 离线资源 | `CaptchaRenderer` 使用 Lazy.Captcha.Core 的内置字体。[AltchaVerificationDialog](../../web/src/modules/tenancy/components/AltchaVerificationDialog.vue) 通过同源 PBKDF2 Worker 求解，不加载外网脚本。Turnstile 另走外部服务 |

[RequestLimits](../../server/src/LuXiu.Core/Infrastructure/RequestLimits.cs) 按工作域、用途、窗口、额度与资源摘要区分分区。验证码签发、找回密码、邮箱和外部授权使用固定窗口。TOTP 按域、账号和用途使用 60 秒固定窗口，次数取本域登录限制，开放应用与端点使用 60 秒滑动窗口。多节点通过 RedisRateLimiting 共享计数。超限返回 HTTP 429、`Retry-After`、`RateLimit-Limit`、`RateLimit-Remaining` 和 `RateLimit-Reset`（距离恢复的秒数）。

### 4.2 认证接口与令牌

`SignInResult` 有三个互斥的下一步。下图省略公共前缀 `/api/v1`，选企和二次验证均按返回标志决定是否进入。

```mermaid
sequenceDiagram
  participant W as 登录页
  participant A as AuthController
  participant D as 账号目录和归属库
  participant S as SignInService
  W->>A: GET /auth/tenant-branding
  A-->>W: 品牌、背景与挑战策略
  opt 需要图形验证码或 ALTCHA
    W->>A: GET /auth/captcha
    A-->>W: 图形或本地挑战
    opt ALTCHA 校验
      W->>A: POST /auth/captcha/verify
      A-->>W: 单次通行码
    end
  end
  W->>A: POST /auth/login
  A->>S: 经入口策略校验后验密
  S->>D: 按账号或邮箱定位，核对候选
  D-->>S: 验证通过的归属
  opt 多个不同工作域通过
    S-->>W: requiresTenantSelection、selectionToken、tenantChoices
    W->>A: POST /auth/login/select-tenant
    A->>S: 一次性选企凭证与 tenantId
  end
  opt 账号已启用动态口令
    S-->>W: requiresTwoFactor、twoFactorToken
    W->>A: POST /auth/login/verify-totp
    A->>S: 一次性凭证与六位 code
  end
  S-->>W: 正式令牌对与 user
  W->>A: GET /auth/me
  W->>A: POST /auth/refresh
  A-->>W: 轮换后的令牌对
  W->>A: POST /auth/logout
```

| 接口 | 输入、状态与边界 |
| --- | --- |
| `POST /api/v1/auth/login` | `account` 为账号或邮箱，另传 `password` 和挑战结果。统一登录页不预选企业。客户端可用 `tenantId` 或 `tenantCode` 限定工作域，两者须一致且符合绑定域名。`GET /api/v1/auth/tenant-branding` 只提供当前域名的品牌与策略 |
| `POST /api/v1/auth/login/select-tenant` | `requiresTenantSelection=true` 时提交 `selectionToken` 与 `tenantChoices[]` 中的 `tenantId`。候选含 `tenantId`、`code`、`name`，仅来自已验密归属 |
| `POST /api/v1/auth/login/verify-totp` | `requiresTwoFactor=true` 时提交 `twoFactorToken` 与 `code`（六位数字字符串，保留前导零）。LDAP 和 OAuth 登录亦可能返回该挑战 |
| `GET /api/v1/account/totp` | 查询本人 `enabled`。仅原始工作域本人可管理，代管时拒绝 |
| `POST /api/v1/account/totp/setup` | 无请求体，返回 `secret`、`otpauthUri`、`issuer`、`accountName`。五分钟内在当前会话完成绑定，敏感材料不得写入日志或持久化缓存 |
| `POST /api/v1/account/totp/enable`、`POST /api/v1/account/totp/disable` | 均提交 `currentPassword` 与 `code`，响应为 `TotpStatus`。启用时通过密码验证后消费绑定材料，口令不符需重新获取。无效口令与设置过期分别见 `details.reason` 的 `TOTP_INVALID`、`TOTP_SETUP_EXPIRED` |

[认证请求与返回类型](../../server/src/LuXiu.Core/Modules/Tenancy/Dto/AuthDtos.cs)及[动态口令类型](../../server/src/LuXiu.Core/Modules/Tenancy/Dto/TotpDtos.cs)区分临时凭证和正式令牌。两个阶段的凭证各 120 秒、一次性，绑定客户端和身份状态。中间响应不含有效会话，最终成功才读取 `accessToken`、`refreshToken`、`expiresIn`、`refreshExpiresIn` 和 `user`。`GET /api/v1/auth/me` 获取身份与权限，`POST /api/v1/auth/refresh` 轮换令牌对，旧刷新令牌重放会撤销会话。`POST /api/v1/auth/logout` 的 `mode` 受 `auth.logout_mode` 约束。

| 规则 | 实现 |
| --- | --- |
| 域名定位 | 域名命中时锁定企业，企业编码或标识冲突返回 `TENANT_HOST_MISMATCH`。统一入口通过 `sys_account_directory` 查找账号或邮箱后在归属库验密，联系电话不作登录标识 |
| 切换工作域 | `GET /api/v1/tenants/switchable` 列出可进入的真实企业。`POST /api/v1/auth/change-tenant` 提交 `tenantId`，超管传目标企业 ID 切入、传 `"0"` 返回。`isSuperAdmin` 保持为真，`originTenantId` 与 `actingTenant` 区分操作人来源和当前企业。详见[身份与审计](../modules/iam-and-tenant.md) |
| 强制改密 | 本人或原账号处于 `mustChangePassword` 状态时，受保护接口限于 `GET /auth/me`、`POST /auth/logout`、`PUT /account/password` 和 `GET /account/profile`。更新资料等其他操作返回 `PASSWORD_CHANGE_REQUIRED` |
| 登录锁定 | 租户参数 `login.maxAttempts`（默认 5）、`login.lockMinutes`（默认 15）；锁定按已配置的规则通知管理员（`AccountLockService` + `ILockNotification`） |
| 会话上限与时限 | `auth.session_limit`（初值 0 不限）、`auth.session_idle_minutes`（60）、`auth.session_max_minutes`（720）、`auth.session_limit_apply`、`auth.session_time_apply` |
| 一次性凭据 | `auth.credential_delivery`（MANUAL/EMAIL）、`auth.temporary_minutes`（30）；创建/重置密码仅一次返回初始密码 |
| 账号找回 | `POST /api/v1/auth/forgot` 接收 `account`，可选 `tenantId` 只收窄范围。唯一有效企业账号还须符合[邮件找回条件](../modules/iam-and-tenant.md)，匿名应答不透露结果。`POST /api/v1/auth/recover` 使用链接重设密码。`PUT /api/v1/account/email` → `POST /api/v1/auth/confirm-email` 确认邮箱。链接有效期 `ParameterSeed.AccountLinkMinutes = 30` 分钟 |
| 外部认证 | `GET /auth/providers?tenantCode=`。OAuth 通过 `POST /auth/oauth/{providerId}/authorize` 发起，state 5 分钟单次使用。LDAP 登录用 `POST /auth/ldap`，已登录本人绑定用 `POST /account/bindings/ldap`。本人可用 `GET /account/bindings` 查询、`DELETE /account/bindings/{id}` 解绑。未绑定登录返回 403 `EXTERNAL_IDENTITY_UNBOUND`，同名账号不自动关联 |
| 绑定姓名 | `POST /api/v1/auth/oauth/{providerId}/callback` 绑定成功时读取 `data.binding.externalName`。LDAP 绑定读取 `data.externalName`，本人绑定列表读取 `data[].externalName`。缺少有效姓名时均返回空字符串，见[认证集成](../modules/iam-and-tenant.md) |

## 5. 通用集成机制

### 5.1 打印（hiprint 模板）

| 环节 | 规则 |
| --- | --- |
| 模板 | `GET /api/v1/print-templates`、`POST /api/v1/print-templates`、`PUT /api/v1/print-templates/{id}`、`DELETE /api/v1/print-templates/{id}`；`POST /api/v1/print-templates/{id}/publish` 生成 `sys_print_template_version` 快照；`GET /api/v1/print-templates/{id}/versions`；`POST /api/v1/print-templates/{id}/preview`；`POST /api/v1/print-templates/{id}/render`；`POST /api/v1/print-templates/{id}/retire`（退役后仅查看与样例预览） |
| 绑定 | `GET /print-templates/bindings` 返回业务源（`user`/`org`/`notice`/`file`/`report`）与 OA 审批源（需 `oa.instance.print`；可按已发布流程列出字段）；`binding.type = oa` 时可指定 `definitionId` |
| 业务记录候选 | `GET /api/v1/print-templates/{id}/record-options` 要求 `print.view` 和来源读取权限，按 `keyword` 分页搜索，返回 `Page<PrintRecordOption>`。`value` 是字符串主键，`label` 是可读名称。省略 `versionId` 时取草稿绑定，传入时使用本模板的发布快照。无绑定或报表绑定返回空页。见[五类来源与可见范围](../modules/reporting-and-datasets.md) |
| 限额 | `GET /print-templates/limits` 返回 `print.max_width`（2000）、`print.max_height`（3000）、`print.max_elements`（100）、`print.max_text_length`（2000）与系统变量 `tenant.name`/`actor.name`/`system.date`；企业可调低 |
| 布局校验 | `PrintDocument.Validate`：仅接受静态选项（拒绝 `on*`、`formatter`、`styler`、`callback`、`script`、`handler`、`function`、`renderer`、`html`、`href`、`url`、`events`、`tid` 等键），文本拒绝 `<>`、`javascript:`、`url(`、`@import`、`=>`、`function(` 等；元素类型仅 `text/longText/table/image/hline/vline/rect/oval/barcode/qrcode`；面板 1–100 个、布局 ≤ 1,000,000 字符、深度 ≤ 16；内联图片仅 PNG/JPEG/WebP data URL 且需通过内容探测 |
| OA 打印 | `GET /api/v1/oa/instances/{id}/print`（`oa.instance.print`）按查看人权限重新裁剪字段，输出 `process.*`、`form.*`、`records.*`（含手写签名与佐证附件名） |
| 前端 | `web/src/modules/reporting/model/hiprint.ts` 在 CSP 受限 iframe 中加载 `vue-plugin-hiprint`（替换其 `eval` 页码模板）、jQuery、JsBarcode、minicolors、bwip-js；`HiprintFrame.vue` 提供设计器与预览 |

### 5.2 导入导出

| 能力 | 规则 |
| --- | --- |
| 导出 | `POST /api/v1/exports/{resource}`，资源：`users`、`roles`、`orgs`、`positions`、`tenants`、`tenant-packages`、`dict-items`、`parameters`、`audit-logs`；默认 xlsx，可 `format=csv`；表头按请求语言，业务状态/枚举用租户字典译文；忽略分页、上限 10000 行；文本单元格防公式注入（`=`/`+`/`-`/`@`/控制字符前缀加 `'`）；表头重名自动去重；另有 `POST /api/v1/audit/logs/export`（`audit.view`，完整 IP 需 `audit.ip`） |
| 组织导入 | `GET /api/v1/org-imports/template?kind=orgs`（`kind` 也支持 `users`，可选 `format=xlsx`）；`POST /org-imports/preview`（multipart `kind`/`file`/`mode`，默认 ≤5 MiB、≤500 行，预检令牌 15 分钟、绑定租户与操作人）；`POST /org-imports/commit`（必须携带相同 `mode`、`importToken` 与 `skipErrors`）；`GET /org-imports/limits`；`POST /org-imports/errors` 导出错误回执 |
| 格式校验 | XLSX 由 `Workbooks.Import` 校验 ZIP 条目（最多 512）、总长（最多 32 MB）、公式与表头，禁止 DTD。CSV 经 [OrganizationImportService](../../server/src/LuXiu.Core/Modules/Organization/Services/OrganizationImportService.cs) 用 CsvHelper 34.1.0 严格读取 UTF-8（可含 BOM），固定逗号分隔，支持引号转义和字段内换行。列数错误按源文件行号反馈，非法编码或引号错误整批拒绝。其他扩展名返回 `IMPORT_FORMAT_INVALID` |
| 必填列 | 组织：`code,name,parentCode,orgType,sortNo,remark,status`；账号：`account,realName,orgCode,posCode,phone,email,employeeStatus,employmentType,status`（新增与更新均须填写类型/排序/状态等必填项） |

### 5.3 回调（Webhook）

| 能力 | 规则 |
| --- | --- |
| OA 回调 | 流程定义可配置 `webhook{url, secret, events}`；URL 必须为**公网 HTTPS**（禁回环、禁内网 IP、禁 userinfo/query/fragment），密钥 16–256 字符且仅写入（`OaWebhookService` + 数据保护按 `oa:webhook:{tenant}:{definitionId}` 加密）；事件白名单：`START`、`ARRIVE`、`APPROVE`、`REJECT`、`RETURN`、`WITHDRAW`、`TIMEOUT`、`APPROVED`、`REJECTED`、`TERMINATED` |
| 请求 | `OaWebhookService.Enqueue` 与流转同事务记录 `oa_process_delivery` 和 CAP 消息。只发关联标识与状态，不含表单、评论、签名或人员资料。`OaDeliveryHandler` 对同域同投递加锁，核对终态与已完成尝试数。每次发送从原发布版本读取配置，重算 `X-LuXiu-Timestamp` 和 `X-LuXiu-Signature: sha256=<hex>`，签名原文为 `timestamp + "." + payload`，算法 HMAC-SHA256。接收方按稳定的 `X-LuXiu-Event-Id` 去重 |
| 重试 | HTTP POST 不在传输层自动重放。失败后按约 10 秒起步、指数增长并加入 ±20% 抖动、最多 3600 秒安排 CAP 延迟消息。`oa.webhook_retries` 初值为 4，耗尽后标记 `FAILED`。历史只记 HTTP 状态码或 `TIMEOUT`、`TRANSPORT`、`CONFIG`，不保存响应正文 |
| 通知回调 | `WebhookChannelService` 按租户与业务类型加密地址；仅允许 `notification.allowed_webhook_origins` 中精确来源（逗号分隔、含协议与非默认端口），留空禁止外发，不跟随重定向 |
| 投递日志 | `GET /api/v1/oa/definitions/{id}/deliveries`（`oa.definition.manage` / `oa.monitor`）查看状态与脱敏尝试历史 |

### 5.4 其他通用机制

| 机制 | 规则 |
| --- | --- |
| 文件预览 | `FilePreviewService.Inline`：按 `file.preview_media_types` 白名单（空串禁用）、实际内容类型、`X-Content-Type-Options: nosniff` 与沙箱响应头；文本仅按 UTF-8 纯文本处理 |
| 实时推送 | `/hubs/realtime`：连接校验 JWT 与有效会话；客户端处理 `forceLogout`、`notificationChanged`、`pendingChanged`，重连后重新拉取未读数与待办 |
| 幂等 | 开放接口写操作要求 `Idempotency-Key`（8–128 位 `[a-zA-Z0-9._:-]`），成功复用返回 `Idempotency-Replayed: true` |
| 追踪 | 统一响应包含 `traceId`，用于关联审计、开放调用与任务记录。文件流等非 JSON 响应按各自媒体类型读取 |

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **错误码必须成对登记**：新增错误时在 `ErrorCodes.cs` 与 `ErrorCatalog.cs` 同步常量、HTTP 状态与中英文同名占位符；`Fault.Details` 只放公开元数据。
2. **禁止回显底层异常**：第三方响应与异常文本可能含凭证，`OaDeliveryHandler`、通知渠道与 `Errors` 均不写入日志或返回给调用方。
3. **必填字段严格校验**（二.2）：必填业务字段前后端均拦截，缺填返回 400；布尔与排序允许显式 `false`/`0`，缺失即报错。
4. **禁止在界面上裸露雪花 ID 与内部枚举码**（一.7）：接口层已把 `long` 映射为字符串并由 `OaReadService.Names`、`OutputLabels`、`actionLabel` 等映射为可读名称，前端不得再直接展示 ID 或未翻译枚举。
5. **打印模板不得执行代码**：`PrintDocument` 只接受静态选项，新增元素类型或选项需同步更新白名单与前端工具箱。
6. **导入模板列顺序固定**：工作簿禁止公式，提交前必须先预检；存在异常行时须显式传 `skipErrors=true`。
