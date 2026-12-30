---
title: 文件与对象存储（补充模块）：文件资料、存储配置、回收站与预览
module: modules.file-storage
scope: fullstack
code_paths:
  - server/src/LuXiu.Core/Modules/File/
  - server/src/LuXiu.Core/Infrastructure/StoragePaths.cs
  - web/src/modules/file/
  - web/src/modules/settings/SettingsPage.vue
updated: 2026-12-31
---

# 文件与对象存储（补充模块）：文件资料、存储配置、回收站与预览

**一句话结论**：文件模块以 `sys_file_object`（元数据 + 业务归属 + 可见范围 + 回收站）为核心，配 `sys_storage_config`（本地 / OSS / MINIO / S3 / 腾讯云 COS 配置、加密凭据与探活）；当前实现对所有 provider 都写入本地对象并保留上传时的存储键，远端配置仅保存、加密与探活。

> 本篇为实查后补充的独立核心模块文档（负责人确认的 5 个模块之外）。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 接口 | `server/src/LuXiu.Core/Modules/File/Api/{FilesController,StorageController,SignedFilesController}.cs` |
| 业务服务 | `Services/TenantFiles.cs`、`Services/FilePreviews.cs`、`Services/StorageConfigs.cs`、`Services/LocalFiles.cs`、`Services/IFileReference.cs` |
| 领域规则 | `Domain/FilePreview.cs`（预览类型、白名单解析与文件头签名）、`Domain/StorageRules.cs`（端点校验） |
| 实体与契约 | `Entity/{FileObject,StorageConfig}.cs`、`Dto/{FileInputs,StorageInput,StorageProbe}.cs` |
| 路径与目录 | `server/src/LuXiu.Core/Infrastructure/StoragePaths.cs`（`Storage:Directory`、`Files:Root` 解析） |
| 引用保护实现 | `server/src/LuXiu.Application/Modules/Collaboration/Services/NoticeFiles.cs`（公告附件）、`server/src/LuXiu.Application/Modules/Oa/Services/OaEvidence.cs`（审批佐证） |
| 前端 | `web/src/modules/file/{components/FileAccess,components/FileDetails,components/FilePreviewDialog,components/FileTrash,components/UploadPolicy}.vue`、`filePreview.ts`、`uploadPolicy.ts`；文件资料与对象存储页面由 `web/src/modules/settings/SettingsPage.vue`（`resource: files` / `storage-configs`）承载 |

`components/FileTrash.vue` 使用 `PageDialog`、`AdaptiveTable` 和 `ListPagination`。按关键词请求 `GET /api/v1/files/trash`，紧凑记录表在弹窗内滚动，分页贴底。

## 2. 文件对象模型（`sys_file_object`）

| 字段 | 说明 |
| --- | --- |
| `storage_config_id` / `stored_key` | 上传时的默认存储配置与对象键（`{租户ID}/{配置相对根}/{GUID}`），**更换默认配置后仍按原键读取** |
| `original_name` / `content_type` / `size_bytes` / `sha256` | 原始文件名、媒体类型、字节数、内容 SHA-256 |
| `biz_type` / `biz_id` | 业务分类与业务标识（`AVATAR`、`SITE_LOGO`、`SITE_BACKGROUND`、`OA_EVIDENCE` 为内部专用，禁止通过公共上传接口伪造） |
| 上传弹窗 | `settings.ts` 的文件表单仅保留 `bizType`，`SettingsPage.vue` 不再要求手工输入业务 ID。`uploadPolicy.ts` 仍允许业务调用方传入 `bizId`。`FileDetails.vue` 通过 `SysDict` 读取 `file_visibility` |
| `org_id` / `owner_user_id` | 组织归属与所有者。所有者为空时按创建人判断归属 |
| `description` / `tags` | 说明与标签数组 |
| `visibility` | `SCOPE`（数据范围）/ `ORG`（本组织）/ `PRIVATE`（仅本人）；为空按 `SCOPE` 处理 |
| `trashed_at` / `purge_at` | 移入回收站时间与按删除时保留期计算的清除时间 |
| `preview_type` / `canPreview`（接口） | 上传时按内容识别的预览格式与当前是否可预览 |

## 3. 可见范围与权限

```mermaid
flowchart TB
  A["TenantFiles.Visible(action, trash)"] --> B["排除内部专用类型：AVATAR / SITE_LOGO / SITE_BACKGROUND / OA_EVIDENCE"]
  B --> C{"trash?"}
  C -- 是 --> D["仅 trashed_at 非空"]
  C -- 否 --> E["仅 trashed_at 为空"]
  D --> F{"数据范围 VisibleOrgs(action)"}
  E --> F
  F -- 受限 --> G["org_id 在范围内 或 所有者为本人（IncludesSelf）"]
  F -- 不受限 --> H["全部"]
  G --> I{"管理员?"}
  H --> I
  I -- 否 --> J["visibility 为空或 SCOPE，或本人所有，或 ORG 且同组织（PRIVATE 仅本人）"]
  I -- 是 --> K["不再收窄"]
```

| 权限码 | 用途 |
| --- | --- |
| `file.view` | 列表、详情、回收站查看、下载兜底（`file.download` 缺失时） |
| `file.upload` | 上传（同时校验 `CheckRow`） |
| `file.download` | 下载与预览 |
| `file.manage` | 编辑元数据或使用管理权限执行文件操作（`TenantFiles.Action` 在缺少具体权限时回退到 `file.manage`） |
| `file.delete` / `file.restore` / `file.purge` / `file.transfer` | 移入回收站、恢复、彻底删除、转交 |

`Access.Implies(子权限, 父权限)` 在授权加载时补父级。`file.upload`、`file.download`、`file.transfer`、`file.delete`、`file.restore`、`file.purge` 可补 `file.view`，`file.manage` 通过通用规则补查看。仅授予查看不会授予写权限。`TenantFiles.Action` 缺少具体操作码时检查 `file.manage`。下载优先检查 `file.download`，否则须直接授予 `file.view` 或 `file.manage`，仅推导出的查看权不足以下载或库选。

## 4. 上传、下载、预览与生命周期

| 环节 | 规则 |
| --- | --- |
| 列表与详情 | `GET /api/v1/files`、`GET /api/v1/files/{id}` 需 `file.view`，另按数据范围、可见性与回收状态检查 |
| 上传入口 | `POST /api/v1/files/upload` 需 `file.upload` 或 `file.manage`，提交文件及允许的归属字段 |
| 限额 | `GET /api/v1/files/limits` 返回 `FileLimits`：单文件上限取「请求体限制（`Multipart:MaxFileSize`）与租户参数 `file.maxUploadMB`（默认 10 MiB）较小者」、允许/禁止扩展名、可用预览类型、回收站保留天数 |
| 扩展名 | `file.blocked_extensions` 优先于 `file.allowed_extensions`；命中禁止或不在允许列表即 `FILE_NAME_INVALID` |
| 文件名 | 非空、≤255、不含 `..`、不以 `.` 结尾、不含控制字符与 `<>:"/\|?*` |
| 写入 | 先落本地对象（`FileMode.CreateNew`，64 KiB 缓冲流式写入并同时计算 SHA-256），超限即中止并删除临时文件；随后探测 `preview_type` 并写元数据；失败时回滚文件 |
| 存储配置 | 必须存在启用且为默认的配置，否则 `STORAGE_UNAVAILABLE`。`StorageSeed` 为宿主初始化本地配置，新企业开户单独创建本域本地配置。当前所有提供方的实际文件都由 `TenantFiles.SaveObject` 写入本地对象目录 |
| 文件隔离 | `Files:Root` 未配置时使用 `Storage:Directory` 下的 `files`。对象键为 `{tenantId}/{相对目录}/{无连字符 GUID}`，相对目录可空。`LocalFiles.Resolve` 核对首段与当前租户、末段 GUID 及路径安全性，拒绝跨域访问和重解析点 |
| 下载 | `GET /api/v1/files/{id}/download`（`file.view`/`file.download`）；`Download` 优先使用 `file.download`，缺失时要求直接授予 `file.view` 或 `file.manage` |
| 预览 | `GET /api/v1/files/{id}/preview` → `FilePreviews.Inline`：按 `file.preview_media_types` 白名单（空串禁用）、实际内容类型、`nosniff` 与沙箱响应头；文本仅按 UTF-8 纯文本；回收站文件不可预览 |
| 元数据 | `PUT /api/v1/files/{id}`（`file.manage`） |
| 转交 | `PUT /api/v1/files/{id}/transfer`（`file.transfer` 或 `file.manage`）：校验来源与目标归属、目标组织必须启用且在可见范围内，保留创建者；`GET /api/v1/files/transfer-options` 提供最小可选用户与组织 |
| 移入回收站 | `DELETE /api/v1/files/{id}`（`file.delete` 或 `file.manage`）：仅登记 `trashed_at` 与 `purge_at`（按删除时 `file.recycle_days`，默认 30 天），保留原对象与业务属性；被业务引用时拒绝（`FILE_REFERENCED`） |
| 恢复 | `POST /api/v1/files/{id}/restore`、`POST /api/v1/files/trash/restore`（`file.restore` 或 `file.manage`）：单批 1–100 条；超过 `purge_at` 或对象已不存在则拒绝（`FILE_TRASH_EXPIRED` / `NOT_FOUND`） |
| 彻底删除 | `DELETE /api/v1/files/{id}/purge`、`DELETE /api/v1/files/trash/purge`（`file.purge` 或 `file.manage`）：事务内先加行锁、把对象改名为 `.deleting`、删除元数据，失败回滚改名，成功后删除临时文件 |
| 自动清理 | 任务 `file_purge`（`Files:CleanupIntervalMs`，默认 15000ms）→ `TenantFiles.PurgeDue` 按 ID 顺序每批 100 条清理到期回收站对象（排除头像） |
| 公告附件 | 公告受众经公告专属地址下载，不需要文件中心查看权限；`CheckAttachment` 区分「文件库选择（`LIBRARY`）」与「作者直传（`DIRECT`）」并逐操作校验数据范围 |
| 头像 | 使用个人资料的独立对象清理逻辑（`RemoveObject`），不在文件库显示 |

## 5. 存储配置（`sys_storage_config`）

| 字段 | 说明 |
| --- | --- |
| `code` / `name` / `provider` | 编码（租户内唯一，创建后不可改）、名称、类型（字典 `storage_provider`：`LOCAL`、`OSS`、`MINIO`、`S3`、`TENCENT_COS`） |
| `endpoint` / `bucket` / `region` / `base_path` / `path_style` | 端点、桶、区域、基础路径（`LocalFiles.Validate` 校验安全相对目录）、路径风格 |
| `access_key` / `secret_key` | 加密存储（`storage:access:` / `storage:secret:` + 租户与编码），接口返回掩码 `******`；编辑留空保留原密文 |
| `is_default` / `status` | 默认项与启停 |

| 规则 | 说明 |
| --- | --- |
| 接口 | `GET /api/v1/storage-configs`、`GET /api/v1/storage-configs/{id}` 需 `settings.view` 或 `settings.manage` |
| 维护 | `POST /api/v1/storage-configs`、`PUT /api/v1/storage-configs/{id}`、`DELETE /api/v1/storage-configs/{id}`、`PUT /api/v1/storage-configs/{id}/default`、`POST /api/v1/storage-configs/{id}/test` 需 `settings.manage` |
| 默认项 | 同一作用域内仅一个默认项；切换前加锁；默认项不可停用或取消默认（`STORAGE_DEFAULT_PROTECTED`）；停用配置不可设为默认 |
| 删除 | 默认项不可删；删除时清空凭据并把编码改为 `#deleted-<id>` 保留占用 |
| 探活 | `LOCAL`：在配置目录创建并自动删除探测文件；云存储：校验端点格式并做 TCP 连通性测试（超时 `file.probe_timeout_ms`，默认 3000ms），**不验证云端鉴权、不向远端传输文件**；返回 `StorageProbe`（可达、provider、本地化说明、检查时间、延迟、端点/桶/区域/路径风格） |
| 切换影响 | 切换默认存储只影响当前域的新上传；文件在上传时确定存储，头像在上传时确定存储；停用旧配置仍允许历史对象按原位置读取与清理 |

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **禁止写死业务数据**（二.1）：扩展名、预览类型、上限与保留期全部来自租户参数，前端 `uploadPolicy.ts` 只做展示与预检。
2. **禁止裸露雪花 ID**（一.7）：文件列表和 `FileDetails.vue` 使用文件名、组织和所有者可读名称。详情不渲染文件主键，人员和组织名称不可用时显示 `—`，不以 ID 补位。
3. **默认按钮常显置灰**（一.5）：批量恢复、彻底删除、转交等按钮在未勾选时常显 `disabled`。
4. **列表与分页**（一.4）：文件资料与回收站统一使用公共分页组件，主容器铺满、内容区内部滚动。
5. **敏感信息不外泄**：存储凭据、对象键（`stored_key`）不返回给前端；下载使用 `Content-Disposition` 文件名并过滤非法字符。
6. **回收站不可逆**：超过保留期的对象禁止恢复；彻底删除前确认业务引用（公告附件、审批佐证）已解除。
7. **多节点**：本地存储需要各实例的 `Files:Root`（或 `Storage:Directory/files`）指向同一私有文件卷；云存储配置需各实例共享同一数据保护密钥环。
