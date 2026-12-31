---
title: LuXiu 知识库总索引（AI 速查）
module: index
scope: fullstack
code_paths:
  - AGENTS.md
  - server/LuXiu.sln
  - web/package.json
updated: 2026-12-31
---

# LuXiu 知识库总索引（AI 速查）

从主题表进入业务规则和源码。项目运行在 .NET 10 与 Vue 3 上，宿主超管管理真实企业，主库维护全局基线，企业只保存差异。首次部署先读[部署与恢复](../ops/部署与恢复.md)。

## 1. 主题 / 模块 ↔ 文档 ↔ 真实代码目录速查表

### 1.1 工程底座（`wiki/foundation/`）

| 主题 | wiki 文档 | 后端真实代码 | 前端真实代码 | 一句话摘要 |
| --- | --- | --- | --- | --- |
| 系统架构 / 多租户 / 认证与 RBAC | [系统总体架构](./foundation/architecture.md) | `server/src/LuXiu.Core/Infrastructure/`（`Access.cs`、`Sessions.cs`、`Database.cs`）、`server/src/LuXiu.Core/SqlSugar/Store.cs` | `web/src/router/`、`web/src/modules/tenancy/composables/sessionStore.ts` | 共享库按 `tenant_id` 过滤 + 独立库物理隔离；JWT + Redis 会话；菜单即权限码，角色叠加数据范围 |
| 后端分层 / 自动结构同步 / OpenAPI / 回归测试 | [后端与数据底座](./foundation/backend-and-data.md) | `server/src/LuXiu.Core`、`server/src/LuXiu.Application`、`server/src/LuXiu.Web.Entry`、`server/tests/LuXiu.Tests` | — | 程序集扫描、SqlSugar CodeFirst、主库种子、隔离宿主和契约导出 |
| 前端结构 / 路由与 KeepAlive / UI 规范 / i18n / Vitest | [前端与 UI 底座](./foundation/frontend-and-ui.md) | — | `web/src/`（`layout/`、`components/`、`hooks/`、`modules/`、`appearance/`、`assets/`） | 单页工作台 + 页签 KeepAlive；TDesign Vue Next + Tailwind CSS v4 + 离线图标；24 栅格表单；三端双语目录 3221 键对齐 |
| 接口契约 / 统一响应与错误码 / 验证码 / 打印与导入导出 | [接口契约与错误体系](./foundation/api-and-errors.md) | `server/src/LuXiu.Core/Infrastructure/Http/`、`server/src/LuXiu.Core/Localization/`、`server/src/LuXiu.Web.Entry/Infrastructure/` | `web/src/utils/apiClient.ts`、`web/src/types/v1.generated.ts` | 全部业务接口在 `/api/v1`；`Result<T>` 统一成功体 + `ErrorBody` 语义错误码（242 个）；openapi-fetch 类型化客户端 |
| 本地环境 / 构建校验 / 脱敏配置 / 部署与红线 | [开发与运维](./foundation/dev-and-ops.md) | `server/src/LuXiu.Web.Entry/appsettings*.json`、`server/README.md`、`server/配置迁移对照.md` | `web/public/config/.env*`、`web/package.json`、`web/vite.config.ts` | 服务端口 5180 / 8180 / 9180，发布和恢复按 [运维手册](../ops/部署与恢复.md)，定向验收按 [检查清单](../ops/工程对照与验收.md) |

### 1.2 业务模块（`wiki/modules/`）

| 业务模块 | wiki 文档 | 后端真实代码 | 前端真实代码 | 一句话摘要 |
| --- | --- | --- | --- | --- |
| 工作台 `/home` 与全局 UX | [工作台与全局 UX](./modules/home-workspace.md) | `server/src/LuXiu.Application/Modules/Collaboration/Services/Workbench*.cs`、`Api/WorkbenchController.cs` | `web/src/modules/collaboration/pages/HomePage.vue`、`web/src/modules/collaboration/components/WorkbenchCharts.vue`、`web/src/layout/` | 双栏办事区、待办与公告、任务健康度、快捷报表和近七日活跃趋势的接口口径 |
| 多租户 / 组织 / 用户岗位角色 / 菜单权限矩阵 | [身份、组织与租户](./modules/iam-and-tenant.md) | `server/src/LuXiu.Core/Modules/Tenancy/`、`server/src/LuXiu.Core/Modules/Organization/` | `web/src/modules/organization/`、`web/src/modules/tenancy/`、`web/src/modules/configuration/pages/AuthProvidersPage.vue` | 账号自动路由、选企与 TOTP、企业开户与套餐授权、组织岗位和角色、5 种数据范围 |
| 字典 / 系统参数 / 行政区划 / 三端双语 | [系统配置与本地化](./modules/system-config.md) | `server/src/LuXiu.Core/Modules/Configuration/` | `web/src/modules/configuration/` | 80 组字典、102 个参数、高德区划同步、语种与词条发布、Vue I18n 资源切换 |
| OA 审批 / 24 栅格表单 / 流程引擎 / hiprint 打印 | [OA 审批与流程引擎](./modules/oa-workflow.md) | `server/src/LuXiu.Application/Modules/Oa/`、`server/src/LuXiu.Core/Modules/Devtools/Entity/FormSchema.cs`、`server/src/LuXiu.Application/Modules/Reporting/`（打印） | `web/src/modules/oa/`、`web/src/modules/devtools/pages/FormBuilderPage.vue`、`web/src/modules/reporting/` | Elsa Workflows 3 执行 8 类业务节点+ 子流程/SLA/回调/代理/候选池/监控干预/统计/JSON 导入导出 + hiprint 模板发布快照 |
| 定时任务 / 审计 / 运行监控 / 通知公告 | [运维、审计与通知](./modules/ops-and-audit.md) | `server/src/LuXiu.Core/Modules/Operations/`、`server/src/LuXiu.Application/Modules/Collaboration/`（公告与通知） | `web/src/modules/operations/`、`web/src/modules/collaboration/` | Quartz.NET 调度 9 个内置任务、审计三分类与 `tenantName` 联查、健康与缓存、在线 IP 脱敏与授权查看、公告与回执 |
| 开放接口网关 | [开放接口网关](./modules/open-api-gateway.md) | `server/src/LuXiu.Core/Modules/OpenApi/`、`server/src/LuXiu.Web.Entry/Infrastructure/SignatureGateway.cs` | `web/src/modules/openapi/` | 72 个目录端点、HMAC-SHA256 签名、幂等键与重放、调用记录与尝试明细 |
| 文件与对象存储 | [文件与对象存储](./modules/file-and-storage.md) | `server/src/LuXiu.Core/Modules/File/` | `web/src/modules/file/`、`web/src/modules/configuration/pages/SettingsPage.vue`（文件资料） | 本地卷与 AWSSDK.S3 多云读写、签名探测、可见范围收窄、回收站与清理任务、沙箱预览 |
| 报表数据集与统计报表 | [报表与数据集](./modules/reporting-and-datasets.md) | `server/src/LuXiu.Application/Modules/Reporting/` | `web/src/modules/reporting/` | 全局内置数据集、企业覆盖与授权、字段白名单查询/导出、预算参数、打印模板版本与渲染 |
| 开发工具 | [开发工具](./modules/devtools.md) | `server/src/LuXiu.Core/Modules/Devtools/` | `web/src/modules/devtools/` | Scriban 代码生成与 ZIP、form-create 表单构建器、离线图标库 |

## 2. 源码与契约统计

| 范围 | 实测结果 | 统计口径 |
| --- | --- | --- |
| 后端源文件 | 465 个 C# 文件 | `server/src` 下 Core 327、Application 116、Web.Entry 22，排除 `bin` 和 `obj` |
| 模块服务 | 140 个 `Services/` 文件，其中 109 个服务与映射配置、16 个接口、7 个 Job、4 个 Handler、4 个 Seed | 按模块目录和声明职责分组，`IImageProcessingService` 计入接口。46 个 `*Dtos.cs` 声明 274 个类型，另有 26 个 `Domain/` 文件，见[工程分层](../server/README.md) |
| 控制器 | 63 个 `*Controller.cs` 文件、49 个控制器类型、481 个动作、482 个 HTTP 方法与路径组合 | 成对的分部类按程序集和类型合并。两个程序集各有一个 `OpenGatewayController`。`EmployeeAccountController.Disconnect` 声明两个 DELETE 路由 |
| 前端契约 | OpenAPI 3.0.4，370 条路径、482 个操作 | [生成类型](../web/src/types/v1.generated.ts)与控制器逐项匹配。GET 216、POST 153、PUT 67、DELETE 40、PATCH 6，不计 `?: never` |
| 权限与错误 | 65 个不同的控制器权限码，242 个语义错误码 | 展开 `RequirePermission` 引用的常量与多参数。错误码核对 `ErrorCodes` 和 `ErrorCatalog.All` |
| 表与索引 | 主库 71 表、82 个声明索引，独立库 61 表、70 个声明索引 | 各域 `Entity/` 共 74 个文件。按 [EntitySchemaPlan](../server/src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs) 扫描 `SugarTable` 实体，包含 [EventReceipt](../server/src/LuXiu.Core/EventBus/EventReceipt.cs)。独立库取 `ITenantIdFilter` 子集，CAP 自建表另计 |
| 内置种子 | 主库按顺序执行 11 个模块，含 3 个 `ISqlSugarEntitySeedData<T>` 实现 | [反射发现与全局种子](./foundation/backend-and-data.md)说明十类配置的继承和恢复边界 |
| 全局菜单 | 93 个节点，含 10 个分组、40 条路由、43 个按钮 | `ModuleMenuSeed` 与 `MenuSeed`。全局菜单按[授权规则](./modules/iam-and-tenant.md)实时过滤 |
| 字典与参数 | 80 组、309 项，含 68 组只读枚举和 12 组非枚举。102 个参数，数值 60、选项 42 | [字典和参数](./modules/system-config.md)按分组、枚举元数据及 `ParameterSeed` 统计 |
| 双语目录 | 每种语言 3221 键 | `localeTexts.ts` 和 `englishFallbacks.ts` 分别与 `InterfaceTexts.json` 的 `zh-CN`、`en-US` 逐键逐值比对。企业包另存增量 |
| 通知与调度 | 5 条全局通知规则、20 份模板、9 个任务 | [通知与调度](./modules/ops-and-audit.md)按 5 类业务、2 渠道、2 语种生成模板。企业不继承宿主 Webhook。5 个任务仅在宿主调度，4 个业务任务按企业调度 |
| 报表 | 4 个内置数据集 | [目录预选列](./modules/reporting-and-datasets.md)按组织与账号、公告与阅读、文件与存储、组织人员汇总分别为 9、9、7、7 列 |
| 开放策略 | 72 项，其中 `SYSTEM` 11 项、`TENANT` 61 项 | [开放目录](./modules/open-api-gateway.md)含 READ 32、WRITE 32、ISSUE 2、UPLOAD 2、BINARY 4 |
| 前端源文件 | `web/src` 共 314 个文件。194 个 Vue、106 个 TypeScript，合计 300 个，另有 12 个 CSS、1 个 SVG、1 个 Markdown | [十个领域目录与公共层](../web/README.md)。41 个 Vue 组件使用 [useRecordAction](../web/src/hooks/useRecordAction.ts)，`perform` 用 `busy` 防止重入并保护页签 |
| 测试声明 | 后端 72 个 C# 文件，71 个有声明，共 368 处（273 个 `[Fact]`、95 个 `[Theory]`）。前端 58 个测试文件，共 833 处（682 个 `it`、151 个 `it.each`） | 统计 `server/tests/LuXiu.Tests` 与 `web/tests` 的测试声明。参数化、循环展开后的执行数以对应运行报告为准 |

## 3. 常用检索入口

- [身份、组织与租户](./modules/iam-and-tenant.md)说明账号目录、域名限定、验密后选企、找回密码、TOTP、超管代管和双主体审计。
- [运维、审计与通知](./modules/ops-and-audit.md)说明登录 IP 的脱敏规则、`audit.ip` 权限与查看审计。[后端与数据底座](./foundation/backend-and-data.md)说明 Swagger UI 和 Scalar 共用的契约。
- [接口契约与错误体系](./foundation/api-and-errors.md)列齐 12 个无请求体的 POST 恢复接口、业务译文删除与菜单选项。语言包增量和单键恢复见[系统配置](./modules/system-config.md)。
- [开发与运维](./foundation/dev-and-ops.md)连接[配置说明](../server/配置迁移对照.md)、[工程验收](../ops/工程对照与验收.md)和[部署恢复](../ops/部署与恢复.md)。

## 4. 维护规则

以现行源码、配置与 [AGENTS.md](../AGENTS.md) 为准。每次变更同步检查代码、配置、接口契约、测试、文档和工程约束，清理失效引用。文档保留仓库相对路径，配置示例不得包含真实凭据。涉及表结构或内置数据时，先验证零表空库启动、共享库和独立库开户与再次启动。
