---
title: 文件与对象存储：文件资料、存储配置、回收站与预览
module: modules.file-storage
scope: fullstack
code_paths:
  - server/src/LuXiu.Core/Modules/File/
  - server/src/LuXiu.Core/Infrastructure/StoragePaths.cs
  - web/src/modules/file/
  - web/src/modules/configuration/pages/SettingsPage.vue
updated: 2026-12-31
---

# 文件与对象存储：文件资料、存储配置、回收站与预览

`sys_file_object` 保存文件归属、可见性、存储配置和对象键。`sys_storage_config` 由当前工作域维护。`LOCAL` 写入私有文件卷，`S3`、`MINIO`、`OSS` 与 `TENCENT_COS` 通过 AWSSDK.S3 读写兼容对象存储。选用云端时须确认桶支持 S3 接口、签名区域和所选寻址方式。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 接口 | `server/src/LuXiu.Core/Modules/File/Api/{FilesController,StorageController,SignedFilesController}.cs` |
| 业务服务 | `Services/{FileService,FilePreviewService,StorageConfigService,LocalFileService,S3ObjectService,RemoveStoredObjectHandler,IFileReference}.cs` |
| 领域规则 | `Domain/FilePreview.cs`（预览类型、白名单解析与文件头签名）、`Domain/StorageRules.cs`（端点校验） |
| 实体与契约 | `Entity/{FileObject,StorageConfig}.cs`、`Dto/{FileDtos,StorageConfigDtos}.cs` |
| 路径与目录 | `server/src/LuXiu.Core/Infrastructure/StoragePaths.cs`（`Storage:Directory`、`Files:Root` 解析） |
| 引用保护实现 | `server/src/LuXiu.Application/Modules/Collaboration/Services/NoticeFileReferenceService.cs`（公告附件）、`server/src/LuXiu.Application/Modules/Oa/Services/OaEvidenceService.cs`（审批佐证） |
| 前端 | `web/src/modules/file/components/{FileAccess,FileDetails,FilePreviewDialog,FileTrash,UploadPolicy}.vue`、`filePreview.ts`、`useUploadPolicy.ts`；文件资料与对象存储页面由 `web/src/modules/configuration/pages/SettingsPage.vue`（`resource: files` / `storage-configs`）承载 |

`components/FileTrash.vue` 使用 `PageDialog`、`AdaptiveTable` 和 `ListPagination`。按关键词请求 `GET /api/v1/files/trash`，紧凑记录表在弹窗内滚动，分页贴底。

## 2. 文件对象模型（`sys_file_object`）

| 字段 | 说明 |
| --- | --- |
| `storage_config_id` / `stored_key` | 上传时的默认存储配置与对象键（`{租户ID}/{配置相对根}/{GUID}`），**更换默认配置后仍按原键读取** |
| `original_name` / `content_type` / `size_bytes` / `sha256` | 原始文件名、媒体类型、字节数、内容 SHA-256 |
| `biz_type` / `biz_id` | 业务分类与业务标识（`AVATAR`、`SITE_LOGO`、`SITE_BACKGROUND`、`OA_EVIDENCE` 为内部专用，禁止通过公共上传接口伪造） |
| 上传弹窗 | `settings.ts` 的文件表单仅保留 `bizType`，`SettingsPage.vue` 不再要求手工输入业务 ID。`useUploadPolicy.ts` 仍允许业务调用方传入 `bizId`。`FileDetails.vue` 通过 `SysDict` 读取 `file_visibility` |
| `org_id` / `owner_user_id` | 组织归属与所有者。所有者为空时按创建人判断归属 |
| `description` / `tags` | 说明与标签数组 |
| `visibility` | `SCOPE`（数据范围）/ `ORG`（本组织）/ `PRIVATE`（仅本人）；为空按 `SCOPE` 处理 |
| `trashed_at` / `purge_at` | 移入回收站时间与按删除时保留期计算的清除时间 |
| `preview_type` / `canPreview`（接口） | 上传时按内容识别的预览格式与当前是否可预览 |

## 3. 可见范围与权限

```mermaid
flowchart TB
  A["FileService.Visible(action, trash)"] --> B["排除内部专用类型：AVATAR / SITE_LOGO / SITE_BACKGROUND / OA_EVIDENCE"]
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
| `file.manage` | 编辑元数据或使用管理权限执行文件操作（`FileService.Action` 在缺少具体权限时回退到 `file.manage`） |
| `file.delete` / `file.restore` / `file.purge` / `file.transfer` | 移入回收站、恢复、彻底删除、转交 |

`Access.Implies(子权限, 父权限)` 在授权加载时补父级。`file.upload`、`file.download`、`file.transfer`、`file.delete`、`file.restore`、`file.purge` 可补 `file.view`，`file.manage` 通过通用规则补查看。仅授予查看不会授予写权限。`FileService.Action` 缺少具体操作码时检查 `file.manage`。下载优先检查 `file.download`，否则须直接授予 `file.view` 或 `file.manage`，仅推导出的查看权不足以下载或库选。

## 4. 上传、下载、预览与生命周期

| 环节 | 规则 |
| --- | --- |
| 列表与详情 | `GET /api/v1/files`、`GET /api/v1/files/{id}` 需 `file.view`，另按数据范围、可见性与回收状态检查 |
| 上传入口 | `POST /api/v1/files/upload` 需 `file.upload` 或 `file.manage`，提交文件及允许的归属字段 |
| 限额 | `GET /api/v1/files/limits` 返回 `FileLimits`：单文件上限取「请求体限制（`Multipart:MaxFileSize`）与租户参数 `file.maxUploadMB`（默认 10 MiB）较小者」、允许/禁止扩展名、可用预览类型、回收站保留天数 |
| 扩展名 | `file.blocked_extensions` 优先于 `file.allowed_extensions`；命中禁止或不在允许列表即 `FILE_NAME_INVALID` |
| 文件名 | 非空、≤255、不含 `..`、不以 `.` 结尾、不含控制字符与 `<>:"/\|?*` |
| 内容检查 | `FileService.SaveObject` 校验非空、长度上限、SHA-256 和预览格式。无法定位的输入流由框架限长缓冲，内存阈值 64 KiB |
| 写入与补偿 | 本地以 `FileMode.CreateNew` 写入，云端用 `PutObject`。上传完成后在元数据事务内锁定并复核配置版本与启用状态。已创建对象但元数据提交失败时按原位置执行补偿删除 |
| 存储配置 | 必须存在启用且为默认的配置，否则 `STORAGE_UNAVAILABLE`。`StorageSeed` 为宿主初始化本地配置，企业开户创建本域本地配置。云对象键使用租户、上传时的 `basePath` 与 GUID，本地键还可包含桶目录 |
| 文件隔离 | `Files:Root` 未配置时使用 `Storage:Directory` 下的 `files`。对象键为 `{tenantId}/{相对目录}/{无连字符 GUID}`，相对目录可空。`LocalFileService.Resolve` 核对首段与当前租户、末段 GUID 及路径安全性，拒绝跨域访问和重解析点 |
| 下载 | `GET /api/v1/files/{id}/download` 优先取 `file.download`，缺失时要求直接授予 `file.view` 或 `file.manage`。云端调用 `GetObject`，先核对响应长度再按流传输。预览、签名或打印等要求回读的场景另做限长缓冲并比对摘要 |
| 预览 | `GET /api/v1/files/{id}/preview` → `FilePreviewService.Inline`：按 `file.preview_media_types` 白名单（空串禁用）、实际内容类型、`nosniff` 与沙箱响应头；文本仅按 UTF-8 纯文本；回收站文件不可预览 |
| 元数据 | `PUT /api/v1/files/{id}`（`file.manage`） |
| 转交 | `PUT /api/v1/files/{id}/transfer`（`file.transfer` 或 `file.manage`）：校验来源与目标归属、目标组织必须启用且在可见范围内，保留创建者；`GET /api/v1/files/transfer-options` 提供最小可选用户与组织 |
| 移入回收站 | `DELETE /api/v1/files/{id}`（`file.delete` 或 `file.manage`）：仅登记 `trashed_at` 与 `purge_at`（按删除时 `file.recycle_days`，默认 30 天），保留原对象与业务属性；被业务引用时拒绝（`FILE_REFERENCED`） |
| 恢复 | `POST /api/v1/files/{id}/restore`、`POST /api/v1/files/trash/restore`（`file.restore` 或 `file.manage`），批量 1–100 条。先查保留期，再检查本地文件或云端对象元数据。对象有效时只清空回收标记。过期或对象不存在时拒绝恢复 |
| 彻底删除 | `DELETE /api/v1/files/{id}/purge`、`DELETE /api/v1/files/trash/purge`（`file.purge` 或 `file.manage`）。锁定对象并重新检查引用。本地文件临时改名为 `.deleting`，数据库回滚时还原，提交后清理 |
| 云端物理删除 | `FileService.QueueRemoteDelete` 在事务内软删除元数据并发布 CAP 消息。提交后 [RemoveStoredObjectHandler](../../server/src/LuXiu.Core/Modules/File/Services/RemoveStoredObjectHandler.cs) 按工作域检查已删除记录和对象键，执行 `DeleteObject` 后清除记录。任务提交成功不保证远端已立即删除 |
| 自动清理 | 任务 `file_purge`（`Files:CleanupIntervalMs`，默认 15000ms）→ `FileService.PurgeDue` 按 ID 顺序每批 100 条清理到期回收站对象（排除头像） |
| 公告附件 | 公告受众经公告专属地址下载，不需要文件中心查看权限；`CheckAttachment` 区分「文件库选择（`LIBRARY`）」与「作者直传（`DIRECT`）」并逐操作校验数据范围 |
| 头像 | 使用个人资料的独立对象清理逻辑（`RemoveObject`），不在文件库显示 |

### 图像处理与文件预览的边界

[ProfileService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/ProfileService.cs) 与 [SiteSettingService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/SiteSettingService.cs) 调用 [ImageProcessingService](../../server/src/LuXiu.Core/Modules/File/Services/ImageProcessingService.cs) 校验上传。头像和标志上限 2 MiB，登录背景上限 5 MiB。服务使用 SkiaSharp 核对 PNG、JPEG、WebP 编码及媒体类型，限制压缩内容最多 16 MiB、单边最多 8192 像素且像素总数最多 16,777,216，再完整解码。`Thumbnail` 等比缩小，`Reencode` 负责重编码。普通附件仍按文件中心的上传和预览策略处理。

前端 [VideoPlayer](../../web/src/components/VideoPlayer.vue) 提供 xgplayer 的按需加载能力，媒体与封面由已授权调用方提供。组件仅接受同源地址或同源 Blob，不能据此扩大文件中心预览白名单。

## 5. 存储配置（`sys_storage_config`）

| 字段 | 说明 |
| --- | --- |
| `code` / `name` / `provider` | 编码（租户内唯一，创建后不可改）、名称、类型（字典 `storage_provider`：`LOCAL`、`OSS`、`MINIO`、`S3`、`TENCENT_COS`） |
| `endpoint` / `bucket` / `region` / `base_path` / `path_style` | 端点、桶、区域、基础路径（`LocalFileService.Validate` 校验安全相对目录）、路径风格 |
| `access_key` / `secret_key` | 加密存储（`storage:access:` / `storage:secret:` + 租户与编码），接口返回掩码 `******`；编辑留空保留原密文 |
| `is_default` / `status` | 默认项与启停 |

| 规则 | 说明 |
| --- | --- |
| 接口 | `GET /api/v1/storage-configs`、`GET /api/v1/storage-configs/{id}` 需 `settings.view` 或 `settings.manage` |
| 维护 | `POST /api/v1/storage-configs`、`PUT /api/v1/storage-configs/{id}`、`DELETE /api/v1/storage-configs/{id}`、`PUT /api/v1/storage-configs/{id}/default`、`POST /api/v1/storage-configs/{id}/test` 需 `settings.manage` |
| 默认项 | 同一作用域内仅一个默认项；切换前加锁；默认项不可停用或取消默认（`STORAGE_DEFAULT_PROTECTED`）；停用配置不可设为默认 |
| 配置保护 | 默认配置不可删除。已有文件、回收站文件或待确认删除的远端对象仍引用配置时，禁止更改提供方、端点、桶或删除配置。可轮换密钥及更改新上传使用的前缀。变更远端服务时禁止沿用原服务的受保护凭据 |
| 删除 | 可删除的配置清除凭据，编码改为 `#deleted-<id>` 后软删除 |
| 端点 | [StorageRules](../../server/src/LuXiu.Core/Modules/File/Domain/StorageRules.cs) 要求 HTTPS，HTTP 仅放行 `127.0.0.1` 和 `localhost`。端点仅填来源，不带用户信息、子路径、查询或片段。桶单独填写，区域用于签名，`pathStyle` 决定路径寻址 |
| 探活 | `LOCAL` 在存储目录创建并删除探测文件。云端由 [S3ObjectService](../../server/src/LuXiu.Core/Modules/File/Services/S3ObjectService.cs) 对桶发起已签名的 `HeadBucket` 请求，使用当前配置的凭据，不读取宿主环境凭据。超时参数 `file.probe_timeout_ms` 初值 3000 毫秒。探活成功后另验对象上传、回读和清理权限 |
| 切换影响 | 切换默认存储只影响当前域的新上传；文件在上传时确定存储，头像在上传时确定存储；停用旧配置仍允许历史对象按原位置读取与清理 |

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **禁止写死业务数据**（二.1）：扩展名、预览类型、上限与保留期全部来自租户参数，前端 `useUploadPolicy.ts` 只做展示与预检。
2. **禁止裸露雪花 ID**（一.7）：文件列表和 `FileDetails.vue` 使用文件名、组织和所有者可读名称。详情不渲染文件主键，人员和组织名称不可用时显示 `—`，不以 ID 补位。
3. **默认按钮常显置灰**（一.5）：批量恢复、彻底删除、转交等按钮在未勾选时常显 `disabled`。
4. **列表与分页**（一.4）：文件资料与回收站统一使用公共分页组件，主容器铺满、内容区内部滚动。
5. **敏感信息不外泄**：存储凭据、对象键（`stored_key`）不返回给前端；下载使用 `Content-Disposition` 文件名并过滤非法字符。
6. **回收站不可逆**：超过保留期的对象禁止恢复；彻底删除前确认业务引用（公告附件、审批佐证）已解除。
7. **多节点**：本地存储需要各实例的 `Files:Root`（或 `Storage:Directory/files`）指向同一私有文件卷；云存储配置需各实例共享同一数据保护密钥环。
