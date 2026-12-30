---
title: 开放接口网关（补充模块）：应用与密钥、签名认证、幂等与重放、调用记录
module: modules.open-api-gateway
scope: fullstack
code_paths:
  - server/src/LuXiu.Core/Modules/OpenApi/
  - server/src/LuXiu.Web.Entry/Infrastructure/SignatureGateway.cs
  - server/src/LuXiu.Core/Infrastructure/Access.cs
  - web/src/modules/openapi/
updated: 2026-12-29
---

# 开放接口网关（补充模块）：应用与密钥、签名认证、幂等与重放、调用记录

**一句话结论**：开放接口通过 `SignatureGateway` 中间件在模型绑定前完成「限流 → 原始正文摘要 → HMAC 验签 → 端点策略 → 幂等认领」，业务入口统一在 `/api/v1/open/`；目录共 72 个端点，默认仅启用 3 个，其余由平台按需开启。

> 本篇为实查后补充的独立核心模块文档（负责人确认的 5 个模块之外）。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 网关中间件 | `server/src/LuXiu.Web.Entry/Infrastructure/SignatureGateway.cs` |
| 签名与时效 | `server/src/LuXiu.Core/Modules/OpenApi/Domain/SignatureRules.cs`、`Services/SignatureAuth.cs` |
| 目录与策略 | `Services/OpenCatalog.cs`（72 端点）、`Services/OpenGovernance.cs`、`Entity/{EndpointPolicy,OpenDefaults}.cs` |
| 应用与密钥 | `Services/OpenApps.cs`、`Entity/{OpenApiApp,ApplicationKey}.cs`、`Dto/AppInput.cs` |
| 幂等与日志 | `Services/OpenExecution.cs`、`Entity/{OpenRequest,OpenApiCallLog,OpenCallItem}.cs`、`Services/RequestWindow.cs` |
| 管理接口 | `Api/{OpenAppsController,OpenDirectoryController,OpenPoliciesController,OpenGatewayController}.cs` |
| 身份绑定 | `server/src/LuXiu.Core/Infrastructure/Access.cs`（`LoadApplication`） |
| 前端 | `web/src/modules/openapi/{AppCatalog,AppKeys,CallRecords,CallTimeline,EndpointGrants,OpenPolicies}.vue`、`governance.ts` |

## 2. 端点目录（`OpenCatalog` 实查 72 个）

| 维度 | 分布 |
| --- | --- |
| 域 | `PLATFORM` 11 个（平台运营、平台审计）｜`TENANT` 61 个（组织、账号、角色、字典、参数、公告、文件、审计、报表、打印、菜单、语种、消息） |
| 载荷类型 | `READ` 32｜`WRITE` 32｜`ISSUE` 2（开户、账号创建）｜`UPLOAD` 2（文件、公告附件）｜`BINARY` 4（文件下载、公告附件下载、审计导出 ×2） |
| 初始启用 | 仅 `orgs.read`、`users.read`、`notices.write`（`OpenCatalog.Seed`），其余端点策略 `Enabled=false`，由平台在 `PUT /api/v1/open-api/settings/{code}` 逐一开启 |
| 目录项 | `code`、`method`、`path`、中英文描述、`realm`、`payload`、关联权限码（部分为空，如 `menus.read`、`languages.read`、`messages.read`） |
| 策略 | `sys_open_api_endpoint`：`enabled`、`maintenance`、`rate_limit_per_min`（可为 null 表示不单独限流）、`record_mode`（`SUMMARY` / `METADATA`） |
| 记录模式选项 | `OpenPolicies.vue` 使用会话字典 `open_record_mode` 的 `value` 和 `label`，不自动选中首项 |
| 默认额度 | `sys_open_api_defaults`：每分钟 300 次、密钥有效期 90 天、幂等窗口 1440 分钟、重试上限 3、批次上限 100（可由 `PUT /api/v1/open-api/defaults` 调整，范围校验见 `OpenGovernance.Update`） |

### 签名范围、请求方法与路径

下表取自 `OpenCatalog.All`。末列为目录关联的权限码，空值不表示免签。授权范围还受应用和策略限制。

| 域 | 范围码 | 请求 | 载荷 | 关联权限 |
| --- | --- | --- | --- | --- |
| TENANT | `orgs.read` | `GET /api/v1/open/orgs` | READ | `dept.view` |
| TENANT | `users.read` | `GET /api/v1/open/users` | READ | `user.view` |
| TENANT | `notices.write` | `POST /api/v1/open/notices` | WRITE | `notice.create` |
| PLATFORM | `platform.tenant.overview` | `GET /api/v1/open/platform/overview` | READ | `platform.tenants.view` |
| PLATFORM | `platform.tenant.list` | `GET /api/v1/open/platform/tenants` | READ | `platform.tenants.view` |
| PLATFORM | `platform.tenant.detail` | `GET /api/v1/open/platform/tenants/{id}` | READ | `platform.tenants.view` |
| PLATFORM | `platform.tenant.create` | `POST /api/v1/open/platform/tenants` | ISSUE | `platform.tenants.manage` |
| PLATFORM | `platform.tenant.update` | `PATCH /api/v1/open/platform/tenants/{id}` | WRITE | `platform.tenants.manage` |
| PLATFORM | `platform.tenant.status` | `PUT /api/v1/open/platform/tenants/{id}/status` | WRITE | `platform.tenants.manage` |
| PLATFORM | `platform.tenant.grants.read` | `GET /api/v1/open/platform/tenants/{id}/grants` | READ | `platform.tenants.view` |
| PLATFORM | `platform.tenant.grants.write` | `PUT /api/v1/open/platform/tenants/{id}/grants` | WRITE | `platform.tenants.manage` |
| PLATFORM | `platform.tenant.grants.history` | `GET /api/v1/open/platform/tenants/{id}/grant-changes` | READ | `platform.tenants.view` |
| PLATFORM | `platform.log.login.list` | `GET /api/v1/open/platform/logs/login` | READ | `audit.view` |
| PLATFORM | `platform.log.operation.list` | `GET /api/v1/open/platform/logs/operations` | READ | `audit.view` |
| TENANT | `tenant.department.create` | `POST /api/v1/open/orgs` | WRITE | `dept.manage` |
| TENANT | `tenant.department.update` | `PATCH /api/v1/open/orgs/{id}` | WRITE | `dept.manage` |
| TENANT | `tenant.department.status` | `PUT /api/v1/open/orgs/{id}/status` | WRITE | `dept.manage` |
| TENANT | `tenant.department.merge` | `POST /api/v1/open/orgs/{id}/merge` | WRITE | `dept.manage` |
| TENANT | `tenant.department.delete` | `DELETE /api/v1/open/orgs/{id}` | WRITE | `dept.manage` |
| TENANT | `tenant.employee.detail` | `GET /api/v1/open/users/{id}` | READ | `user.view` |
| TENANT | `tenant.employee.create` | `POST /api/v1/open/users` | ISSUE | `user.manage` |
| TENANT | `tenant.employee.update` | `PATCH /api/v1/open/users/{id}` | WRITE | `user.manage` |
| TENANT | `tenant.employee.status` | `PUT /api/v1/open/users/{id}/status` | WRITE | `user.manage` |
| TENANT | `tenant.employee.batch-transfer` | `POST /api/v1/open/users/batch-transfer` | WRITE | `user.manage` |
| TENANT | `tenant.role.list` | `GET /api/v1/open/roles` | READ | `role.view` |
| TENANT | `tenant.role.detail` | `GET /api/v1/open/roles/{id}` | READ | `role.view` |
| TENANT | `tenant.role.create` | `POST /api/v1/open/roles` | WRITE | `role.manage` |
| TENANT | `tenant.role.update` | `PUT /api/v1/open/roles/{id}` | WRITE | `role.manage` |
| TENANT | `tenant.role.delete` | `DELETE /api/v1/open/roles/{id}` | WRITE | `role.manage` |
| TENANT | `tenant.dictionary.list` | `GET /api/v1/open/dict-types` | READ | `dict.view` |
| TENANT | `tenant.dictionary.detail` | `GET /api/v1/open/dict-types/{typeId}` | READ | `dict.view` |
| TENANT | `tenant.dictionary.create` | `POST /api/v1/open/dict-types` | WRITE | `dict.manage` |
| TENANT | `tenant.dictionary.update` | `PATCH /api/v1/open/dict-types/{typeId}` | WRITE | `dict.manage` |
| TENANT | `tenant.dictionary.delete` | `DELETE /api/v1/open/dict-types/{typeId}` | WRITE | `dict.manage` |
| TENANT | `tenant.dictionary.item.list` | `GET /api/v1/open/dict-types/{typeId}/items` | READ | `dict.view` |
| TENANT | `tenant.dictionary.item.create` | `POST /api/v1/open/dict-types/{typeId}/items` | WRITE | `dict.manage` |
| TENANT | `tenant.dictionary.item.update` | `PATCH /api/v1/open/dict-types/{typeId}/items/{id}` | WRITE | `dict.manage` |
| TENANT | `tenant.dictionary.item.delete` | `DELETE /api/v1/open/dict-types/{typeId}/items/{id}` | WRITE | `dict.manage` |
| TENANT | `tenant.parameter.list` | `GET /api/v1/open/params` | READ | `settings.view` |
| TENANT | `tenant.parameter.update` | `PUT /api/v1/open/params/{code}` | WRITE | `settings.manage` |
| TENANT | `tenant.notice.manage.list` | `GET /api/v1/open/notices` | READ | `notice.view` |
| TENANT | `tenant.notice.manage.detail` | `GET /api/v1/open/notices/{id}` | READ | `notice.view` |
| TENANT | `tenant.notice.update` | `PATCH /api/v1/open/notices/{id}` | WRITE | `notice.edit` |
| TENANT | `tenant.notice.publish` | `POST /api/v1/open/notices/{id}/publish` | WRITE | `notice.publish` |
| TENANT | `tenant.notice.schedule` | `POST /api/v1/open/notices/{id}/schedule` | WRITE | `notice.publish` |
| TENANT | `tenant.notice.cancel` | `POST /api/v1/open/notices/{id}/cancel-schedule` | WRITE | `notice.publish` |
| TENANT | `tenant.notice.withdraw` | `POST /api/v1/open/notices/{id}/withdraw` | WRITE | `notice.withdraw` |
| TENANT | `tenant.notice.delete` | `DELETE /api/v1/open/notices/{id}` | WRITE | `notice.edit` |
| TENANT | `tenant.notice.receipts` | `GET /api/v1/open/notices/{id}/receipts` | READ | `notice.receipts.view` |
| TENANT | `tenant.notice.upload` | `POST /api/v1/open/notices/{id}/attachment-files` | UPLOAD | `notice.edit` |
| TENANT | `tenant.file.list` | `GET /api/v1/open/files` | READ | `file.view` |
| TENANT | `tenant.file.trash` | `GET /api/v1/open/files/trash` | READ | `file.view` |
| TENANT | `tenant.file.upload` | `POST /api/v1/open/files` | UPLOAD | `file.upload` |
| TENANT | `tenant.file.download` | `GET /api/v1/open/files/{id}/download` | BINARY | `file.download` |
| TENANT | `tenant.file.transfer` | `PUT /api/v1/open/files/{id}/department` | WRITE | `file.transfer` |
| TENANT | `tenant.file.remove` | `DELETE /api/v1/open/files/{id}` | WRITE | `file.delete` |
| TENANT | `tenant.file.restore` | `POST /api/v1/open/files/{id}/restore` | WRITE | `file.restore` |
| TENANT | `tenant.file.purge` | `DELETE /api/v1/open/files/{id}/purge` | WRITE | `file.purge` |
| TENANT | `tenant.audit.login.list` | `GET /api/v1/open/logs/login` | READ | `audit.view` |
| TENANT | `tenant.audit.operation.list` | `GET /api/v1/open/logs/operations` | READ | `audit.view` |
| TENANT | `tenant.audit.login.detail` | `GET /api/v1/open/logs/login/{id}` | READ | `audit.view` |
| TENANT | `tenant.audit.operation.detail` | `GET /api/v1/open/logs/operations/{id}` | READ | `audit.view` |
| TENANT | `tenant.notice.attachment.download` | `GET /api/v1/open/inbox/notices/{id}/attachments/{fileId}/download` | BINARY | `notice.view` |
| TENANT | `tenant.audit.login.export` | `POST /api/v1/open/logs/login/export` | BINARY | `audit.view` |
| TENANT | `tenant.audit.operation.export` | `POST /api/v1/open/logs/operations/export` | BINARY | `audit.view` |
| TENANT | `positions.read` | `GET /api/v1/open/positions` | READ | `position.view` |
| TENANT | `dicts.read` | `GET /api/v1/open/dicts/all` | READ | `dict.view` |
| TENANT | `reports.query` | `POST /api/v1/open/reports/{id}/query` | READ | `report.view` |
| TENANT | `menus.read` | `GET /api/v1/open/menus` | READ | — |
| TENANT | `languages.read` | `GET /api/v1/open/languages` | READ | — |
| TENANT | `prints.render` | `POST /api/v1/open/print-templates/{id}/render` | READ | `print.view` |
| TENANT | `messages.read` | `GET /api/v1/open/messages` | READ | — |

## 3. 签名认证流程

```mermaid
sequenceDiagram
  participant C as 开放应用
  participant G as SignatureGateway
  participant A as SignatureAuth
  participant W as RequestWindow
  participant E as OpenExecution
  participant B as 业务控制器（OpenScope）
  C->>G: 请求 /api/v1/open/* + X-App-Key / X-Timestamp / X-Nonce / X-Signature [/ X-Key-Id]
  G->>G: 校验正文大小（普通 1 MiB；表单用 Multipart:MaxRequestSize）并流式计算 SHA-256
  G->>A: Verify(key, method, rawTarget, timestamp, nonce, bodyHash, signature, scopeCode, keyId)
  A->>A: SignatureRules.Validate（时间戳 ±300 秒；随机串 1–128 可打印 ASCII 且不含逗号）
  A->>A: 按 AppKey 解析租户（48 位十六进制前 16 位为租户 ID；兼容 32 位旧标识）
  A->>A: 取密钥（默认主密钥或 X-Key-Id 指定），DataProtection 解密
  A->>A: SignatureRules.Matches（固定时间比较 HMAC-SHA256）
  A->>A: 校验应用启用与有效期、AllowedScopes 含该端点、端点域与租户一致、端点策略启用且非维护
  A->>W: 按应用与（可选）端点限流（60 秒窗口）
  A->>A: Access.LoadApplication（绑定租户、审计主体 OPEN_API、按目录授权计算权限）
  G->>E: 写操作：Begin(Idempotency-Key, target, bodyHash, log)
  E-->>G: 命中已完成请求 → 直接回放（Idempotency-Replayed: true）
  G->>B: 执行业务（响应体缓冲后写回）
  G->>E: Complete(status, body) + Log(call)
```

| 规则 | 说明 |
| --- | --- |
| 签名原文 | `HTTP 方法` + `带查询串的原始路径` + `时间戳` + `随机串` + `原始正文 SHA-256 小写十六进制`，以 LF 连接、末尾无换行；签名值为 HMAC-SHA256 小写十六进制（64 位） |
| 代理要求 | 需保留原始路径、查询串顺序与编码 |
| 密钥 | `sys_open_api_key`：密文（DataProtection `LuXiu.OpenApp.v1` + AppKey）、是否主密钥、过期时间、吊销时间；创建与轮换时**仅一次**返回明文密钥 |
| 轮换 | `POST /api/v1/open-api/apps/{id}/rotate-secret`（`graceMinutes` 0–10080，0 表示立即撤销旧密钥）；可并行签发（`POST /api/v1/open-api/apps/{id}/keys`）与独立吊销（`POST /api/v1/open-api/apps/{id}/keys/{keyId}/revoke`）；仅有摘要的旧应用返回 `requiresRotation` |
| 应用标识 | 新建应用 `AppKey = {租户ID:x16}{GUID:N}`（48 位十六进制） |
| 授权范围 | `allowedScopes` 必须属于本域目录；`grants` 按目录项指定 `tenantIds`（平台应用，最多 500 且必须存在）或 `orgIds`（租户应用，最多 500 且必须启用），二者互斥且端点需支持对应范围 |
| 身份绑定 | `Access.LoadApplication`：不授予员工或管理员角色；权限来自目录项关联的菜单权限码；`tenant.notice.upload` 额外要求 `file.upload` 并授予 `notice.view`；组合操作不能扩大底层数据权限 |
| 错误码 | `OPEN_API_SIGNATURE_INVALID`、`OPEN_API_TIMESTAMP_INVALID`、`OPEN_API_SCOPE_FORBIDDEN`、`OPEN_API_SCOPE_INVALID`、`OPEN_API_APP_INACTIVE`、`OPEN_API_SECRET_ROTATION_REQUIRED`、`OPEN_API_BODY_TOO_LARGE`、`OPEN_API_RATE_LIMITED`、`OPEN_DISABLED`、`OPEN_MAINTENANCE`、`OPEN_POLICY_INVALID`、`OPEN_API_LIMIT_INVALID` |

## 4. 幂等、重试与批次

| 规则 | 实现（`OpenExecution`） |
| --- | --- |
| 幂等键 | 写、签发与上传须传 `Idempotency-Key`（`\A[a-zA-Z0-9._:-]{8,128}\z`）；缺失返回 `OPEN_IDEMPOTENCY_REQUIRED`；`SignatureGateway` 仅为现有 `notices.write` 保留省略分支，新增端点不得照搬（用 `X-Nonce` 摘要代替） |
| 指纹与身份 | `fingerprint = SHA256(key)`；`identity = SHA256(端点码\n原始路径\n应用版本\n正文摘要)`；同一指纹下身份不一致返回 `OPEN_REQUEST_CONFLICT` |
| 认领 | 分布式锁 `request:{appId}:{fingerprint}`；记录状态 `RUNNING` → `DONE`（可回放）/`FAILED`/`ISSUED`（一次性口令类，不回放）；窗口过期后重新登记 |
| 回放 | `DONE` 状态直接返回加密保存的响应体并置 `Idempotency-Replayed: true`；**一次性口令不重发**；批量调岗回放时补齐批次明细 |
| 重试 | 重试时保持路径、请求体与业务键不变，重新生成随机串与签名；超过 `RetryLimit` 返回 `OPEN_RETRY_LIMIT` |
| 批次 | `Batch(userIds)` 校验 1–`BatchLimit` 条；逐项结果写入 `sys_open_api_call_item` |
| 记录 | 调用与批次明细同事务落库；`record_mode=SUMMARY` 时只记录状态码、错误码、批次数、是否复用、响应字节数与数字资源编号，**不记录原始正文**；主密钥与幂等结果使用 Data Protection 加密 |

## 5. 管理接口与调用记录

| 接口 | 权限 |
| --- | --- |
| `GET /api/v1/open-api/apps`、`GET /api/v1/open-api/apps/{id}` | `openapi.view` |
| `POST /api/v1/open-api/apps`、`PUT /api/v1/open-api/apps/{id}`、`DELETE /api/v1/open-api/apps/{id}` | `openapi.manage` |
| `POST /api/v1/open-api/apps/{id}/rotate-secret`、`GET /api/v1/open-api/apps/{id}/keys`、`POST /api/v1/open-api/apps/{id}/keys`、`POST /api/v1/open-api/apps/{id}/keys/{keyId}/revoke` | `openapi.manage`（列表为 `openapi.view`） |
| `GET /api/v1/open-api/endpoints` | `openapi.view`（返回本域可授权目录及当前策略） |
| `GET /api/v1/open-api/calls`、`GET /api/v1/open-api/calls/{id}`、`GET /api/v1/open-api/calls/{id}/attempts`、`GET /api/v1/open-api/calls/{id}/items`、`GET /api/v1/open-api/batches` | `openapi.view` |
| `GET /api/v1/open-api/settings`、`GET /api/v1/open-api/defaults` | `settings.view` 或 `settings.manage` |
| `PUT /api/v1/open-api/settings/{code}`、`PUT /api/v1/open-api/defaults` | `settings.manage` |
| 直达配置页 | `SettingsPage.vue`、`AppCatalog.vue` 进入 `/open-api/settings`，前端需 `settings.manage`。读取策略的 GET 接口也接受 `settings.view` |
| 密钥标签 | `GET /api/v1/open-api/apps/{id}/keys` 返回 `keyLabel`（创建时间和八位十六进制短标记）。`AppKeys.vue` 在列表和吊销确认中使用标签。`AppCatalog.vue` 不展示应用或密钥数字主键 |
| 批次资源 | `GET /api/v1/open-api/calls/{id}/items` 需 `openapi.view`。当前用户批处理返回本地化 `resourceType` 和可空 `resourceName`。仅有 `user.view` 且 `users.Visible()` 组织范围内可见时才补真实姓名。`CallTimeline.vue` 无名称显示 `—`，不回退 `resourceId` |
| 弹窗与分页 | `AppKeys.vue` 的密钥列表与 `CallRecords.vue` 中的 `CallTimeline.vue` 使用 `AdaptiveTable` 和 `ListPagination`，弹窗限高、表格内部滚动，分页贴底 |

调用记录（`sys_open_api_call_log`）：调用时间、HTTP 方法、端点路径、范围码、`traceId`、来源 IP（列表与详情统一遮蔽）、验签耗时、总耗时、状态码、错误码、请求/响应摘要、关联幂等请求编号、第几次尝试、是否复用、批次数、应用与密钥标识；支持 `source=LIVE`、`ARCHIVE` 或 `ALL` 与归档联查，`traceId` 可与审计、任务日志联查。

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **禁止在文档、日志或代码中写入真实密钥**：`AppKey`、应用密钥、幂等结果密文均属敏感信息；密钥仅在创建/轮换时返回一次。
2. **禁止裸露雪花 ID**（一.7）：调用记录与授权界面展示应用名、端点描述与范围码，不直接展示内部 ID。
3. **默认按钮常显置灰**（一.5）：密钥吊销、端点开关等操作在条件不满足时常显 `disabled`。
4. **无代码默认值**（二.2）：应用必须显式提交状态、每分钟请求上限与授权范围；端点策略更新须提交 `rateLimitPerMin`（显式 `null` 取消单端点上限）。
5. **生产前置**：多节点必须共享 Data Protection 密钥环与 Redis 命名空间；时间戳允许 ±300 秒，客户端时钟需同步。
6. **最小授权**：新端点默认关闭，需平台逐一开启；应用授权不得超出目录项声明的权限与数据范围。
7. **Git 纪律**（三.4）：未经负责人明确指示，禁止 `git commit` / `git push`。
