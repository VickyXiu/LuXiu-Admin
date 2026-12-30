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
updated: 2026-12-29
---

# 接口契约与错误体系：统一响应、错误码、验证码与认证、打印/导入导出/回调

**一句话结论**：所有业务接口位于 `/api/v1`（健康检查在 `/health*`，开放接口在 `/api/v1/open`），成功统一返回 `Result<T>`，失败统一返回 `ErrorBody{code,message,details,traceId}`；错误码共 244 个且全部有中英文模板与 HTTP 状态，客户端按稳定 `code` 分支、用 `traceId` 联查。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 统一成功体与基类 | `server/src/LuXiu.Core/Infrastructure/Http/Api.cs`（`Result<T>`、`Api.Send/Done`、`CreatesResource`） |
| 错误体与异常 | `server/src/LuXiu.Core/Infrastructure/Http/ErrorBody.cs`、`server/src/LuXiu.Core/Localization/Fault.cs`、`server/src/LuXiu.Web.Entry/Infrastructure/Errors.cs` |
| 错误目录 | `server/src/LuXiu.Core/Localization/ErrorCodes.cs`（244 常量）、`ErrorCatalog.cs`（244 条状态 + 中英文）、`BuiltInErrorMessageLocalizer.cs`、`IErrorMessageLocalizer.cs` |
| 错误与标签本地化 | `server/src/LuXiu.Core/Modules/Configuration/Services/LocalizedErrors.cs`、`server/src/LuXiu.Core/Localization/{OutputLabels,BuiltInLabels}.cs`、`Infrastructure/Http/RequestLanguage.cs` |
| 分页 | `server/src/LuXiu.Core/Infrastructure/Pagination.cs`（`Query`、`Page<T>`） |
| 权限与作用域特性 | `server/src/LuXiu.Core/Infrastructure/Http/{Permissions,OpenScopeAttribute}.cs` |
| 验证码 | `server/src/LuXiu.Core/Infrastructure/{Captcha,CaptchaWindow}.cs`、`Modules/Tenancy/Api/AuthController.cs` |
| 认证 | `server/src/LuXiu.Core/Modules/Tenancy/Api/AuthController.cs`、`Services/AuthService.cs`、`Infrastructure/{Sessions,RefreshTickets}.cs`、`Api/ExternalAuthController.cs`、`Api/AuthProvidersController.cs` |
| 导入导出 | `server/src/LuXiu.Core/Infrastructure/Workbooks.cs`、`Modules/Organization/Services/OrganizationImports.cs`、`Modules/Operations/Services/ManagementLists.cs`、`Api/ExportsController.cs` |
| 打印 | `server/src/LuXiu.Application/Modules/Reporting/{Services/Templates,Services/PrintRendering,Services/PrintRecordOptions,Services/ApprovalPrinting,Domain/PrintDocument}.cs`、`Api/PrintTemplatesController.cs` |
| 回调 | `server/src/LuXiu.Application/Modules/Oa/Services/{OaHooks,OaDispatcher}.cs`、`Collaboration/Services/NotificationChannels.cs` |
| 前端客户端 | `web/src/utils/apiClient.ts`、`web/src/types/v1.generated.ts` |

## 2. 接口契约概览

### 2.1 路由前缀与规模（实查）

| 事实 | 值 |
| --- | --- |
| 业务前缀 | `/api/v1`（控制器 `[Route("api/v1/...")]`；`Signed*Controller.cs` 为同域开放接口分部类，路由写绝对路径 `/api/v1/open/...`） |
| 控制器 / 动作 | 63 个 `*Controller.cs` 文件合并分部类后为 49 个控制器类型。461 个动作方法对应 462 个 HTTP 方法与路径组合，`EmployeeAccountController.Disconnect` 同时声明两个 DELETE 路由 |
| 生成类型对照 | `v1.generated.ts` 的 350 条路径共 462 个操作，与控制器逐项匹配。错误翻译和审批条件以 `{value,label}[]` 返回选项，打印记录则返回同结构的分页项，权限按各接口单独检查 |
| 报表来源 | `GET /api/v1/report-datasets/source-options`（`datasets.manage`）返回 `data`，`GET /api/v1/reports/options`（`report.view` 或 `report.manage`）返回 `data.sources`。两处均为 `ReportSourceOption[]`，每项含 `value`、`label`、`fields`。字段及筛选候选值见[报表目录与选项](../modules/reporting-and-datasets.md) |
| 按模块分布（文件 / 类型 / 动作） | Tenancy 11/9/78、Organization 6/4/59、Configuration 12/9/67、File 3/2/30、Operations 7/6/46、OpenApi 4/4/21、Devtools 2/2/18、Collaboration 9/6/53、Oa 4/4/57、Reporting 5/3/32 |
| 健康检查 | `GET /health`、`GET /health/live`、`GET /health/ready`（`MonitoringController`，`[AllowAnonymous]`） |
| 公共语言包 | `GET /api/v1/languages/active`、`GET /api/v1/languages/{code}/bundle`（`[AllowAnonymous]`） |
| 实时 | `/hubs/realtime`（SignalR） |
| 接口文档 | `/swagger`、`/swagger/v1/swagger.json` |

### 2.2 统一成功响应

```csharp
public record Result<T>(T Data, string TraceId, string Code = "OK", string Message = "success");
```

- `Api.Send(data)`：POST 且 `CreatesResource(path)` 为真时返回 **201**，否则 200；`TraceId` 取 `Activity.Current?.Id ?? HttpContext.TraceIdentifier`。
- `Api.Done()`：返回 `Result<bool>`（`data: true`）。
- `CreatesResource` 明确排除：认证相关路径、`/api/v1/oa/tasks/*` 与 `/api/v1/oa/instances/*` 下动作、`/api/v1/roles/*`、`/api/v1/exports/*`、`/api/v1/notifications/*`、`/api/v1/notices/*`、`/api/v1/org-imports/*`、以及以 `/revoke`、`/ip`、`/retry`、`/render`、`/retire`、`/restore`、`/sync`、`/sync-amap`、`/merge`、`/transfer`、`/reset-admin-password`、`/preview`、`/preview-route`、`/publish`、`/query`、`/export`、`/kick`、`/unlock`、`/run`、`/clear`、`/avatar`、`/trigger`、`/rotate-secret`、`/test`、`/reset-password` 结尾的路径。

### 2.3 分页与主键

| 规则 | 实现 |
| --- | --- |
| 请求 | `Query`：`page`（从 1 开始）、`pageSize`、`keyword`、`sortBy`、`sortOrder`（`asc`/`desc`）、`status` |
| 生效容量 | `ApiGuard` 对每个 `Query` 参数调用 `page.ConfigureSize(parameters, parameters.MaximumPageSize)`：未显式指定时用当前租户 `pagination.defaultSize`，上限为 `pagination.max_size`（内置 100）；越界抛 `PAGE_SIZE_INVALID`（`details.min/max`） |
| 响应 | `Page<T>(items, total, page, pageSize)`；`page` 字段序列化为 `page` |
| 排序 | `Query.Read` 只接受映射到真实列且未标 `[JsonIgnore]` 的属性，否则 `SORT_FIELD_INVALID`；非主键排序追加 `id` 同向排序保证稳定 |
| 导出 | `ExportAll = true` 时忽略分页，最多 10000 行，超出抛 `EXPORT_LIMIT_EXCEEDED` |
| 主键 | `long` 雪花 ID，**接口以十进制字符串传输**（Swagger `MapType<long>` → `string`，前端 `validId` 校验） |

## 3. 统一错误体系

```mermaid
flowchart LR
  A["业务代码 throw new Fault(code, details)"] --> B["Errors 中间件 catch"]
  C["模型校验失败"] --> D["InvalidModelStateResponseFactory → RequestLanguage.Validation"] --> B
  E["框架返回 4xx/5xx（/api 路径，响应未开始）"] --> B
  B --> F["Errors.Convert：Fault 原样；唯一约束 → DUPLICATE；BadHttpRequest → Fault.Http；其他 → INTERNAL_ERROR"]
  F --> G["Errors.Body：Cache-Control: no-store；details.retryAfter → Retry-After；IErrorMessageLocalizer.Localize；Content-Language"]
  G --> H["ErrorBody { code, message, details, traceId }"]
```

| 组成 | 事实 |
| --- | --- |
| `ErrorBody` | `record ErrorBody(string Code, string Message, object Details, string TraceId)` |
| `Fault` | `Status` 取自 `ErrorCatalog.All[code].Status`；快捷构造 `Denied()`（`FORBIDDEN`）、`Login()`（`UNAUTHORIZED`）、`Missing()`（`NOT_FOUND`）、`Conflict()`（`VERSION_CONFLICT`）、`Duplicate()`（`DUPLICATE`）、`Http(status)`（401/403/404/405/415/429/5xx 映射） |
| 目录规模 | `ErrorCodes` 244 个常量 ↔ `ErrorCatalog` 244 条 `ErrorDefinition(Status, Chinese, English)` |
| 错误翻译候选 | `GET /api/v1/lang-texts/error-options` 需 `languages.manage`。`LanguageTextsController.ErrorOptions` 将 `ErrorCatalog.All` 的 244 项按错误码（`StringComparer.Ordinal`）排序，返回 `TranslationErrorOption[]`，`value` 为错误码，`label` 为请求语言对应的英文或中文内置提示。 |
| 状态分布示例 | 400 参数/业务校验（`OA_FLOW_INVALID`、`FIELD_TOO_LONG` 等）、401 认证（`UNAUTHORIZED`、`EXTERNAL_AUTH_FAILED`）、403 权限（`FORBIDDEN`、`OA_ACTION_DISABLED`、`EXTERNAL_IDENTITY_UNBOUND`）、404（`NOT_FOUND`、`ENDPOINT_NOT_FOUND`）、409 并发与状态（`VERSION_CONFLICT`、`OA_INSTANCE_CLOSED`、`OA_TASK_CLOSED`、`OA_DEFINITION_UNAVAILABLE`、`MIGRATION_CONFLICT`）、429 限流（`TOO_MANY_REQUESTS`、`OA_REMIND_LIMITED`）、502 外部依赖（`REGION_AMAP_REJECTED`、`REGION_AMAP_FAILED`）、500（`INTERNAL_ERROR`） |
| 动态参数 | 模板参数放 `details`（如 `FIELD_TOO_LONG` 带 `field`/`max`；`MODEL_VALIDATION_FAILED` 带 `details.fields` 字段名数组；租户到期带字符串 `details.tenantId`）；**不回传绑定器原始消息或用户提交的值** |
| 模型校验 | `RequestLanguage.Validation` 只暴露公开参数/属性名（驼峰），无字段名时返回 `REQUEST_BODY_INVALID` |
| 数据库译文 | `LocalizedErrors` 优先查 `SysErrorCode`（实体 ID `0` + 大写错误码）的译文，查无或服务不可用时回退内置双语目录，并回写 `Content-Language` |
| 语言选择 | `RequestLanguage.Resolve` 按 `Accept-Language` 权重匹配启用语种（精确优先，其次同主语言），无匹配优先 `zh-CN`；响应加 `Vary: Accept-Language` |
| 前端处理 | `apiClient.ApiError` 暴露 `status`/`body`/`retryAfterSeconds`/`code`；`resolveApiErrorMessage` 优先同语种业务译文，过滤含堆栈/网络诊断的消息 |

## 4. 验证码与认证流程

### 4.1 验证码（`Captchas` + `CaptchaWindow`）

| 模式（`captcha.mode`） | 签发与校验 |
| --- | --- |
| `ARITHMETIC`（内置初值） | `GET /api/v1/auth/captcha?tenantCode=` 返回动态 GIF 个位数加减算式，填写结果（最多两位数） |
| `ANIMATED` | 四位动态 GIF，答案不区分大小写 |
| `SLIDE` | 返回背景图、拼块与 `sliderY`；`POST /api/v1/auth/captcha/verify` 提交 `{captchaId, tracks:[{x,y,t}]}`：以按下为原点的整数像素位移与相对毫秒，10～1200 点、时长 ≥300ms，**仅一次校验机会** |
| `TURNSTILE` | 使用 Cloudflare 组件；须先保存 `captcha.site_key`、`captcha.secret`（`captcha.verify_url` 默认官方地址），登录时提交 `challengeResponse` |

| 规则 | 值 / 实现 |
| --- | --- |
| 开关与时效 | `captcha.enabled` 初值 1；`captcha.ttl_seconds` 默认 120 秒 |
| 签发限流 | `captcha.issue_window_seconds` 默认 60、`captcha.issue_limit` 默认 60，按直连来源 IP 计数（Redis Lua `INCR`+`EXPIRE`，内存模式进程内），超限 429；反向代理下同出口共享额度 |
| 原子消费 | 挑战摘要存 `ISessions`（Redis 用 `GETDEL`，需 Redis ≥ 6.2），通行凭证 `CaptchaPass{captchaId, captchaCode}` 最多 60 秒且仅可消费一次 |
| 租户隔离 | 键前缀 `{tenantId}:captcha:{id}`；滑块拼图位置仅存服务端 |
| 渲染 | `CaptchaRenderer` 使用内置字体离线生成（`SkiaSharp`），滑块用 `Lazy.SlideCaptcha.Core` + `CaptchaBackgrounds/*.jpg` |

### 4.2 认证接口与令牌

```mermaid
sequenceDiagram
  participant W as 前端
  participant A as AuthController
  participant S as AuthService / Sessions
  W->>A: GET /auth/tenant-branding?host&tenantCode
  A-->>W: 品牌 · 验证码开关/模式 · siteKey · 登录背景 · 可选租户列表
  W->>A: GET /auth/captcha?tenantCode
  A-->>W: captchaId + 图片 Data URL + expiresIn
  opt 滑块模式
    W->>A: POST /auth/captcha/verify {captchaId, tracks}
    A-->>W: CaptchaPass {captchaId, captchaCode}
  end
  W->>A: POST /auth/login {account, password, captchaId, captchaCode, tenantId?}
  A-->>W: accessToken(2h) + refreshToken(7d) + user + 租户与权限
  W->>A: GET /auth/me
  A-->>W: 当前用户 · 租户 · 权限码 · siteTitle · 分页 · 水印配置
  W->>A: POST /auth/refresh {refreshToken}
  A-->>W: 新令牌对（刷新令牌轮换，重复使用旧令牌将吊销会话）
  W->>A: POST /auth/change-tenant {tenantId}
  A-->>W: 新令牌对（新会话编号）
  W->>A: POST /auth/logout {mode?}
  A-->>W: 撤销会话（mode 受 auth.logout_mode：CURRENT/ALL/BOTH）
```

| 规则 | 实现 |
| --- | --- |
| 域名定位 | `Tenant.Host` 精确匹配（去端口、小写）；`tenantCode` 与域名冲突抛 `TENANT_HOST_MISMATCH`；未匹配使用 `tenantId` 或平台租户 |
| 切换租户 | 先 `GET /api/v1/tenants/switchable` 读取候选，再 `POST /api/v1/auth/change-tenant` 提交 `tenantId`。 `Access.CanSwitch`（超管或配置 `Memberships:{原用户ID}:{目标租户ID}`）与 `CanEnter`；普通账号不会凭相同用户名获得其他租户权限 |
| 强制改密 | `mustChangePassword` 时仅允许 `auth/me`、`auth/logout`、`account/password`、`account/profile`（PUT 也会被拦截），其余返回 `PASSWORD_CHANGE_REQUIRED` |
| 登录锁定 | 租户参数 `login.maxAttempts`（默认 5）、`login.lockMinutes`（默认 15）；锁定按已配置的规则通知管理员（`AccountLocks` + `ILockNotification`） |
| 会话上限与时限 | `auth.session_limit`（初值 0 不限）、`auth.session_idle_minutes`（60）、`auth.session_max_minutes`（720）、`auth.session_limit_apply`、`auth.session_time_apply` |
| 一次性凭据 | `auth.credential_delivery`（MANUAL/EMAIL）、`auth.temporary_minutes`（30）；创建/重置密码仅一次返回初始密码 |
| 账号找回 | `auth.recovery_mode`（ADMIN/EMAIL）；`POST /auth/forgot` → `POST /auth/recover`；邮箱确认 `PUT /account/email` → `POST /auth/confirm-email`；链接有效期 `ParameterSeed.AccountLinkMinutes = 30` |
| 外部认证 | `GET /auth/providers?tenantCode=`；OAuth state 5 分钟单次使用；LDAP 走 `POST /account/bindings/ldap`；`GET /account/bindings`、`DELETE /account/bindings/{id}`；**未绑定身份一律 403 `EXTERNAL_IDENTITY_UNBOUND`，同名账号不自动关联** |
| 绑定姓名 | `POST /api/v1/auth/oauth/{providerId}/callback` 绑定成功时读取 `data.binding.externalName`。LDAP 绑定读取 `data.externalName`，本人绑定列表读取 `data[].externalName`。缺少有效姓名时均返回空字符串，见[认证集成](../modules/iam-and-tenant.md) |

## 5. 通用集成机制

### 5.1 打印（hiprint 模板）

| 环节 | 规则 |
| --- | --- |
| 模板 | `GET /api/v1/print-templates`、`POST /api/v1/print-templates`、`PUT /api/v1/print-templates/{id}`、`DELETE /api/v1/print-templates/{id}`；`POST /api/v1/print-templates/{id}/publish` 生成 `sys_print_template_version` 快照；`GET /api/v1/print-templates/{id}/versions`；`POST /api/v1/print-templates/{id}/preview`；`POST /api/v1/print-templates/{id}/render`；`POST /api/v1/print-templates/{id}/retire`（退役后仅查看与样例预览） |
| 绑定 | `GET /print-templates/bindings` 返回业务源（`user`/`org`/`notice`/`file`/`report`）与 OA 审批源（需 `oa.instance.print`；可按已发布流程列出字段）；`binding.type = oa` 时可指定 `definitionId` |
| 业务记录候选 | `GET /api/v1/print-templates/{id}/record-options` 要求 `print.view` 和来源读取权限，按 `keyword` 分页搜索，返回 `Page<PrintRecordOption>`。`value` 是字符串主键，`label` 是可读名称。省略 `versionId` 时取草稿绑定，传入时使用本模板的发布快照。无绑定或报表绑定返回空页。 见[五类来源与可见范围](../modules/reporting-and-datasets.md) |
| 限额 | `GET /print-templates/limits` 返回 `print.max_width`（2000）、`print.max_height`（3000）、`print.max_elements`（100）、`print.max_text_length`（2000）与系统变量 `tenant.name`/`actor.name`/`system.date`；企业可调低 |
| 布局校验 | `PrintDocument.Validate`：仅接受静态选项（拒绝 `on*`、`formatter`、`styler`、`callback`、`script`、`handler`、`function`、`renderer`、`html`、`href`、`url`、`events`、`tid` 等键），文本拒绝 `<>`、`javascript:`、`url(`、`@import`、`=>`、`function(` 等；元素类型仅 `text/longText/table/image/hline/vline/rect/oval/barcode/qrcode`；面板 1–100 个、布局 ≤ 1,000,000 字符、深度 ≤ 16；内联图片仅 PNG/JPEG/WebP data URL 且需通过内容探测 |
| OA 打印 | `GET /api/v1/oa/instances/{id}/print`（`oa.instance.print`）按查看人权限重新裁剪字段，输出 `process.*`、`form.*`、`records.*`（含手写签名与佐证附件名） |
| 前端 | `web/src/modules/printing/hiprint.ts` 在 CSP 受限 iframe 中加载 `vue-plugin-hiprint`（替换其 `eval` 页码模板）、jQuery、JsBarcode、minicolors、bwip-js；`HiprintFrame.vue` 提供设计器与预览 |

### 5.2 导入导出

| 能力 | 规则 |
| --- | --- |
| 导出 | `POST /api/v1/exports/{resource}`，资源：`users`、`roles`、`orgs`、`positions`、`tenants`、`tenant-packages`、`dict-items`、`parameters`、`audit-logs`；默认 xlsx，可 `format=csv`；表头按请求语言，业务状态/枚举用租户字典译文；忽略分页、上限 10000 行；文本单元格防公式注入（`=`/`+`/`-`/`@`/控制字符前缀加 `'`）；表头重名自动去重；另有 `POST /api/v1/audit/logs/export`（`audit.view`，完整 IP 需 `audit.ip`） |
| 组织导入 | `GET /api/v1/org-imports/template?kind=orgs`（`kind` 也支持 `users`，可选 `format=xlsx`）；`POST /org-imports/preview`（multipart `kind`/`file`/`mode`，默认 ≤5 MiB、≤500 行，预检令牌 15 分钟、绑定租户与操作人）；`POST /org-imports/commit`（必须携带相同 `mode`、`importToken` 与 `skipErrors`）；`GET /org-imports/limits`；`POST /org-imports/errors` 导出错误回执 |
| 格式校验 | xlsx：`Workbooks.Import` 检查 zip 条目 ≤512、总长 ≤32MB、禁止公式（`<f>`）、`DtdProcessing.Prohibit`、列数与表头必须与模板一致；csv：`TextFieldParser` + UTF-8 严格解码；其他扩展名 `IMPORT_FORMAT_INVALID` |
| 必填列 | 组织：`code,name,parentCode,orgType,sortNo,remark,status`；账号：`account,realName,orgCode,posCode,phone,email,employeeStatus,employmentType,status`（新增与更新均须填写类型/排序/状态等必填项） |

### 5.3 回调（Webhook）

| 能力 | 规则 |
| --- | --- |
| OA 回调 | 流程定义可配置 `webhook{url, secret, events}`；URL 必须为**公网 HTTPS**（禁回环、禁内网 IP、禁 userinfo/query/fragment），密钥 16–256 字符且仅写入（`OaHooks` + 数据保护按 `oa:webhook:{tenant}:{definitionId}` 加密）；事件白名单：`START`、`ARRIVE`、`APPROVE`、`REJECT`、`RETURN`、`WITHDRAW`、`TIMEOUT`、`APPROVED`、`REJECTED`、`TERMINATED` |
| 投递 | 与流转同事务写入 `oa_process_delivery`（`OaHooks.Enqueue`），事件正文只含关联标识与状态（不含表单字段、评论、签名、人员资料）；`OaDispatcher` 短事务认领（`SENDING` + 1 分钟租约）、网络请求不占事务；请求头 `X-LuXiu-Event-Id`、`X-LuXiu-Timestamp`、`X-LuXiu-Signature: sha256=<hex>`，签名原文 `timestamp + "." + payload` 的 HMAC-SHA256；失败按 `10 * 2^(attempts-1)` 秒退避（上限 3600），超过 `oa.webhook_retries`（默认 4）置 `FAILED`；只记录 HTTP 状态码或 `TIMEOUT`/`TRANSPORT`/`CONFIG`，不存响应正文 |
| 通知回调 | `WebhookChannelSender` 按租户与业务类型加密地址；仅允许 `notification.allowed_webhook_origins` 中精确来源（逗号分隔、含协议与非默认端口），留空禁止外发，不跟随重定向 |
| 投递日志 | `GET /api/v1/oa/definitions/{id}/deliveries`（`oa.definition.manage` / `oa.monitor`）查看状态与脱敏尝试历史 |

### 5.4 其他通用机制

| 机制 | 规则 |
| --- | --- |
| 文件预览 | `FilePreview.Inline`：按 `file.preview_media_types` 白名单（空串禁用）、实际内容类型、`X-Content-Type-Options: nosniff` 与沙箱响应头；文本仅按 UTF-8 纯文本处理 |
| 实时推送 | `/hubs/realtime`：连接校验 JWT 与有效会话；客户端处理 `forceLogout`、`notificationChanged`、`pendingChanged`，重连后重新拉取未读数与待办 |
| 幂等 | 开放接口写操作要求 `Idempotency-Key`（8–128 位 `[a-zA-Z0-9._:-]`），成功复用返回 `Idempotency-Replayed: true` |
| 追踪 | 每次响应带 `traceId`；审计、开放调用与任务日志均可按 `traceId` 联查 |

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **错误码必须成对登记**：新增错误时在 `ErrorCodes.cs` 与 `ErrorCatalog.cs` 同步常量、HTTP 状态与中英文同名占位符；`Fault.Details` 只放公开元数据。
2. **禁止回显底层异常**：第三方响应与异常文本可能含凭证，`OaDispatcher`、通知渠道与 `Errors` 均不写入日志或返回给调用方。
3. **必填字段严格校验**（二.2）：必填业务字段前后端均拦截，缺填返回 400；布尔与排序允许显式 `false`/`0`，缺失即报错。
4. **禁止在界面上裸露雪花 ID 与内部枚举码**（一.7）：接口层已把 `long` 映射为字符串并由 `OaReader.Names`、`OutputLabels`、`actionLabel` 等映射为可读名称，前端不得再直接展示 ID 或未翻译枚举。
5. **打印模板不得执行代码**：`PrintDocument` 只接受静态选项，新增元素类型或选项需同步更新白名单与前端工具箱。
6. **导入模板列顺序固定**：工作簿禁止公式，提交前必须先预检；存在异常行时须显式传 `skipErrors=true`。
7. **Git 纪律**（三.4）：未经负责人明确指示，禁止 `git commit` / `git push`。
