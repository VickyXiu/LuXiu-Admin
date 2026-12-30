---
title: LuXiu 知识库总索引（AI 速查）
module: index
scope: fullstack
code_paths:
  - AGENTS.md
  - server/LuXiu.sln
  - web/package.json
updated: 2026-12-30
---

# LuXiu 知识库总索引（AI 速查）

**一句话结论**：本仓库是「.NET 10 后端（`server/`）+ Vue 3 前端（`web/`）」的多租户企业管理平台；本索引用一张表把「主题 / 业务模块」映射到 `wiki/` 文档与真实代码目录，读完本文件即可精准定位后续需要打开的文档与源码。

## 1. 主题 / 模块 ↔ 文档 ↔ 真实代码目录速查表

### 1.1 工程底座（`wiki/foundation/`）

| 主题 | wiki 文档 | 后端真实代码 | 前端真实代码 | 一句话摘要 |
| --- | --- | --- | --- | --- |
| 系统架构 / 多租户 / 认证与 RBAC | [系统总体架构](./foundation/architecture.md) | `server/src/LuXiu.Core/Infrastructure/`（`Access.cs`、`Sessions.cs`、`Database.cs`）、`server/src/LuXiu.Core/SqlSugar/Store.cs` | `web/src/router/`、`web/src/modules/identity/stores/sessionStore.ts` | 共享库按 `tenant_id` 过滤 + 独立库物理隔离；JWT + Redis 会话；菜单即权限码，角色叠加数据范围 |
| 后端分层 / 实体与迁移 / OpenAPI / 回归测试 | [后端与数据底座](./foundation/backend-and-data.md) | `server/src/LuXiu.Core`、`server/src/LuXiu.Application`、`server/src/LuXiu.Web.Entry`、`server/tests/LuXiu.Tests` | — | 三工程单向依赖 + xUnit 隔离宿主；SqlSugar CodeFirst + 版本账本迁移；Swagger 契约导出 |
| 前端结构 / 路由与 KeepAlive / UI 规范 / i18n / Vitest | [前端与 UI 底座](./foundation/frontend-and-ui.md) | — | `web/src/`（`layout/`、`components/`、`hooks/`、`modules/`、`appearance/`、`assets/`） | 单页工作台 + 页签 KeepAlive；TDesign Vue Next + Tailwind CSS v4 + 离线图标；24 栅格表单；三端双语目录 3209 键对齐 |
| 接口契约 / 统一响应与错误码 / 验证码 / 打印与导入导出 | [接口契约与错误体系](./foundation/api-and-errors.md) | `server/src/LuXiu.Core/Infrastructure/Http/`、`server/src/LuXiu.Core/Localization/`、`server/src/LuXiu.Web.Entry/Infrastructure/` | `web/src/utils/apiClient.ts`、`web/src/types/v1.generated.ts` | 全部业务接口在 `/api/v1`；`Result<T>` 统一成功体 + `ErrorBody` 语义错误码（244 个）；openapi-fetch 类型化客户端 |
| 本地环境 / 构建校验 / 脱敏配置 / 部署与红线 | [开发与运维](./foundation/dev-and-ops.md) | `server/src/LuXiu.Web.Entry/appsettings*.json`、`server/README.md`、`server/配置迁移对照.md` | `web/public/config/.env*`、`web/package.json`、`web/vite.config.ts` | dev 5180 / test 8180 / prod 9180，前端 5173 / 5174 / 5175；配置一律脱敏；`ops/` 两份文档主体为旧 Java 工程 |

### 1.2 业务模块（`wiki/modules/`）

| 业务模块 | wiki 文档 | 后端真实代码 | 前端真实代码 | 一句话摘要 |
| --- | --- | --- | --- | --- |
| 工作台 `/home` 与全局 UX | [工作台与全局 UX](./modules/home-workspace.md) | `server/src/LuXiu.Application/Modules/Collaboration/Services/Workbench*.cs`、`Api/WorkbenchController.cs` | `web/src/modules/directory/HomePage.vue`、`web/src/modules/collaboration/WorkbenchCharts.vue`、`web/src/layout/` | 待办分组（公告回执/审批/发布）+ 快捷入口 + 7 日活跃趋势 + 任务健康度 + 快捷报表 |
| 多租户 / 组织 / 用户岗位角色 / 菜单权限矩阵 | [身份、组织与租户](./modules/iam-and-tenant.md) | `server/src/LuXiu.Core/Modules/Tenancy/`、`server/src/LuXiu.Core/Modules/Organization/` | `web/src/modules/directory/`、`web/src/modules/identity/`、`web/src/modules/settings/AuthProvidersPage.vue` | 租户开户快照复制、套餐功能授权、组织树/岗位/角色/账号、5 种数据范围、外部认证仅绑定登录 |
| 字典 / 系统参数 / 行政区划 / 三端双语 | [系统配置与本地化](./modules/system-config.md) | `server/src/LuXiu.Core/Modules/Configuration/` | `web/src/modules/configuration/`、`web/src/modules/settings/`、`web/src/modules/localization/` | `SysDict` 81 组内置字典 + 102 个内置参数（含 `optionLabels` 本地化）+ 高德区划同步 + 语种/词条发布 |
| OA 审批 / 24 栅格表单 / 流程引擎 / hiprint 打印 | [OA 审批与流程引擎](./modules/oa-workflow.md) | `server/src/LuXiu.Application/Modules/Oa/`、`server/src/LuXiu.Core/Modules/Devtools/Entity/FormSchema.cs`、`server/src/LuXiu.Application/Modules/Reporting/`（打印） | `web/src/modules/oa/`、`web/src/modules/devtools/pages/FormBuilderPage.vue`、`web/src/modules/printing/` | 有序树流程（8 类节点）+ 子流程/SLA/回调/代理/候选池/监控干预/统计/JSON 导入导出 + hiprint 模板发布快照 |
| 定时任务 / 审计 / 运行监控 / 通知公告 | [运维、审计与通知](./modules/ops-and-audit.md) | `server/src/LuXiu.Core/Modules/Operations/`、`server/src/LuXiu.Application/Modules/Collaboration/`（公告与通知） | `web/src/modules/operations/`、`web/src/modules/collaboration/` | 9 个内置任务（锁 + Cron/间隔）、审计三分类与 `tenantName` 联查、健康/缓存/在线用户、公告受众与回执 |
| 开放接口网关（补充模块） | [开放接口网关](./modules/open-api-gateway.md) | `server/src/LuXiu.Core/Modules/OpenApi/`、`server/src/LuXiu.Web.Entry/Infrastructure/SignatureGateway.cs` | `web/src/modules/openapi/` | 72 个目录端点、HMAC-SHA256 签名、幂等键与重放、调用记录与尝试明细 |
| 文件与对象存储（补充模块） | [文件与对象存储](./modules/file-and-storage.md) | `server/src/LuXiu.Core/Modules/File/` | `web/src/modules/file/`、`web/src/modules/settings/SettingsPage.vue`（文件资料） | 本地/OSS/MINIO/S3/COS 配置与探活、可见范围收窄、回收站与清理任务、沙箱预览 |
| 报表数据集与统计报表（补充模块） | [报表与数据集](./modules/reporting-and-datasets.md) | `server/src/LuXiu.Application/Modules/Reporting/` | `web/src/modules/reporting/` | 当前租户数据集目录与授权、字段白名单查询/导出、预算参数、打印模板版本与渲染 |
| 开发工具（补充模块） | [开发工具](./modules/devtools.md) | `server/src/LuXiu.Core/Modules/Devtools/` | `web/src/modules/devtools/` | 代码生成器（CRUD/TREE/SUB 预览与 ZIP）、表单构建器、离线图标库 |

> 补充模块说明：负责人确认的 5 个模块之外，实查仓库还有 4 个独立核心模块（开放接口、文件与存储、报表与数据集、开发工具），已在 `modules/` 下补齐 4 篇文档，便于后续增量维护。

## 2. 关键实查统计（全部来自当前代码，非历史文档）

| 统计项 | 实查值 | 核对方式 |
| --- | --- | --- |
| 后端源文件 | `server/src` 下 434 个 `.cs`（不含 `bin`/`obj`） | `LuXiu.Core` 284 个、`LuXiu.Application` 126 个、`LuXiu.Web.Entry` 24 个 |
| 控制器 / HTTP 路由 | 63 个 `*Controller.cs` 文件，对应 49 个控制器类型、461 个动作方法，462 个 HTTP 方法与路径组合 | 扫描全部 HTTP 属性（含匿名属性后置的路由声明和 `Disconnect` 的两个 DELETE），对照 `v1.generated.ts` 的 `paths` |
| 前端生成契约 | `web/src/types/v1.generated.ts` 覆盖 350 条路径、462 个方法与路径组合，和控制器逐项一致 | 去掉路由参数类型约束，排除 `?: never`。GET 214、POST 135、PUT 67、DELETE 40、PATCH 6。详见[生成类型与使用方](./foundation/frontend-and-ui.md) |
| 权限码 | 控制器 `RequirePermission` 共 65 个不同的权限码 | 展开同文件常量及多参数声明，不含生成模板、服务内动态校验 |
| 开放接口目录 | `OpenCatalog` 72 个端点（PLATFORM 11 + TENANT 61；READ 32 / WRITE 32 / ISSUE 2 / UPLOAD 2 / BINARY 4），默认仅启用 `orgs.read`、`users.read`、`notices.write` | `OpenCatalog.cs` |
| 数据表 | 69 张（`[SugarTable]` 去重，不含代码生成模板占位）；实体文件 73 个 | 属性扫描 |
| 迁移版本 | 主库 28 步，独立租户库 20 步。共享库企业使用主库账本 | `ApplicationSchema.For` 登记 20 步通用迁移、8 步主库专用迁移。最新为 [`20261229_002`](./foundation/backend-and-data.md)，新增界面词条基准快照列 |
| 错误码 | `ErrorCodes` 244 个常量 ↔ `ErrorCatalog` 244 条中英文定义 | 源码计数 |
| 内置参数 | `ParameterSeed` 数值型 60 个 + 选项型 42 个 | 源码计数 |
| 内置菜单 | 10 个根分组，平台 40 个内置路由均有图标 | `ModuleMenuSeed` 与 `MenuSeed`。存量升级仅修复 [12 个指定路由的空图标或原图标](./modules/iam-and-tenant.md) |
| 内置字典 | `Dictionaries.Groups` 共 81 组，69 组只读枚举、12 组非枚举 | `[DictEnum]` 与分组编码逐项对应。新增的管理配置 13 组、OA 19 组和协作等 10 组均无默认项，见[字典清单](./modules/system-config.md) |
| 内置报表数据集 | 4 个，目录预选列数量依次为组织与账号 9、公告与阅读 9、文件与存储 7、组织人员汇总 7 | 预选列排除原始主键 `id`，保留可映射为组织名称的 `orgId`，见[种子与升级规则](./modules/reporting-and-datasets.md) |
| 内置定时任务 | 9 个（`ScheduledTaskSeed`） | 源码计数 |
| 三端双语词条 | `localeTexts.ts` 3209 键、`englishFallbacks.ts` 3209 键、`InterfaceTexts.json` zh-CN 3209 / en-US 3209，键集 100% 一致 | 前端脚本校验，再与 JSON 逐语言比对键和值 |
| 前端源文件 | `web/src` 共 301 个文件，其中 Vue 与 TypeScript 合计 286 个（189 个 `.vue` + 97 个 `.ts`） | 目录遍历，含生成类型 |
| 测试规模 | 前端 52 个 `*.test.ts`，625 处 `it(...)` 和 131 处 `it.each(...)`，合计 756 处声明。后端 63 个测试文件，235 个 `[Fact]` 和 87 个 `[Theory]`，合计 322 处声明 | 按源码计数，不展开循环或参数化数据。运行用例数以对应测试报告为准 |

## 3. 阅读与维护约定

1. **AI 读取顺序建议**：本索引 → 目标模块文档 → 文档「核心代码入口表」列出的真实文件；不要凭历史文档（`ops/`、`server/README.md` 之外的旧 Java 描述）推断当前实现。
2. **文档形态**：纯 GitHub Flavored Markdown + Mermaid + 表格；链接一律使用标准相对路径（方括号标题 + 圆括号相对路径，如 `foundation/architecture.md`）；不使用 Obsidian 双链。
3. **每篇文档统一四段式**：① 一句话结论 → ② 核心代码入口表 → ③ 架构/业务规则与关键流程 → ④ 常见注意事项与 `AGENTS.md` 红线关联。
4. **更新纪律**：文档中的模块名、路由、实体/表、配置键、命令、统计数字必须来自代码实查；配置说明一律脱敏，禁止写入真实密码、密钥或令牌。
5. **红线**：`AGENTS.md` 为最高工程约束（含开发期不因改动量妥协架构、空库初始化优先、两类企业开户与存量升级双验证、禁止 `git commit`/`git push`、禁止手绘业务控件、禁止界面裸露雪花 ID、默认按钮常显置灰等），任何文档不得与红线冲突。
6. **以代码为准**：每次代码收口后按最新实现和 [AGENTS.md](../AGENTS.md) 更新知识库。验收默认针对受影响模块和关联链路，先跑测试模块，再用真实前后端实机联调。仅负责人明确要求“全量”时才做全量验收。默认覆盖全部红线，漏检即不通过。负责人明确的新长期要求由总控立即写入 AGENTS.md。

## 4. 已知契约偏差速查（实查结论，改代码前务必复核）

| 偏差 | 事实 | 影响面 |
| --- | --- | --- |
| 公共语言包 | 启动与会话恢复调用 `activeLanguages.ts` 的 `loadLanguages`，走 `GET /api/v1/languages/active` 和已发布的 `GET /api/v1/languages/{code}/bundle` | `locale.ts` 的旧 `activateLocale` 经 `localization.api.ts` 访问 `/api/i18n/*`，现行后端没有这组旧路由。详见[语言加载](./foundation/frontend-and-ui.md) |
| 生成类型来源 | `web/scripts/generate_business_api.mjs`、`generate_employee_api.mjs` 仍以旧 Springdoc 路径（`/api/platform/*`、`/api/tenant/*`）为目标；只有 `generate:v1`（`openapi-typescript` → `src/types/v1.generated.ts`）对应当前 .NET 契约 | `businessApi.generated.ts`、`employeeAccount.generated.ts` 为遗留类型，勿据此推断现有接口 |
| 模拟查看词条 | 双语目录仍有 `platform.impersonate` 等词条，前端无对应入口，后端无对应接口 | 平台切换企业使用 `POST /api/v1/auth/change-tenant`，权限按切换后的身份判断，详见[身份与租户](./modules/iam-and-tenant.md) |
| 运维与验收 | [部署与恢复](../ops/部署与恢复.md)开头列出现行 .NET 入口与历史适用范围。[工程对照与验收](../ops/工程对照与验收.md)按运行栈区分验收记录 | 旧 Maven、JAR、Springdoc 数据仅供追溯。现版依 [server/README.md](../server/README.md) 与[开发与运维](./foundation/dev-and-ops.md)核验 |
