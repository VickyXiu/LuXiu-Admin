---
title: LuXiu 项目知识库（人类阅读总入口）
module: readme
scope: fullstack
code_paths:
  - AGENTS.md
  - server/LuXiu.sln
  - server/README.md
  - web/package.json
  - ops/
updated: 2026-12-30
---

# LuXiu 项目知识库（人类阅读总入口）

**一句话结论**：LuXiu 是一个「平台 + 多租户企业」双层管理后台，后端为 .NET 10（SqlSugar + MySQL + Redis），前端为 Vue 3 + TDesign Vue Next + Tailwind CSS v4；本知识库以「双维结构（工程底座 + 业务模块）+ 人机双友好（纯 Markdown + 极简 Frontmatter）」组织，供负责人与各角色 Agent 快速定位真实代码与规则。

## 1. 项目定位

| 维度 | 现状（代码实查） |
| --- | --- |
| 业务形态 | 平台运营（租户、套餐、平台审计）+ 企业管理（组织、岗位、角色、账号、字典、参数、文件、公告、OA 审批、报表打印、运维） |
| 租户模型 | 平台租户固定 ID `100000000000000`（`Store.Platform`）；租户隔离方式 `tenant_type`：1 共享库（按 `tenant_id` 全局过滤）、2 独立库（独立连接 / SQLite 独立文件） |
| 权限模型 | 「一个根菜单 = 一个模块」；菜单节点携带权限码，角色通过 `sys_role_menu` 授权，数据范围（全部 / 本组织及以下 / 仅本组织 / 仅本人 / 自定义组织）按动作叠加 |
| 交付形态 | 后端 HTTP 服务（Swagger + SignalR），前端 SPA 静态站点；开放接口通过 HMAC 签名网关对外提供 |
| 工程红线 | 仓库根 `AGENTS.md`（开发期按长期架构选型、禁止手绘业务控件、TDesign Vue Next 与 Tailwind CSS v4、按钮图文间距 4px、离线图标、数据表限高内滚与贴底分页、分组入口卡片免分页、视觉与动效验收、默认按钮常显置灰、24 栅格表单、禁裸雪花 ID、禁止 `git commit`/`git push` 等） |

## 2. 技术栈总览（版本取自 `Directory.Build.props`、`*.csproj`、`web/package.json`）

| 层 | 关键组件 | 版本 / 说明 |
| --- | --- | --- |
| 后端运行时 | .NET | `net10.0`（`Nullable`/`ImplicitUsings` 开启，`src` 下生成 XML 文档） |
| ORM / 迁移 | SqlSugarCore | `5.1.4.222`（CodeFirst + 全局租户/软删除过滤器 + 版本账本迁移） |
| 发号 | Yitter.IdGenerator | `1.0.15`（`SnowId` 节点租约，Redis 60 秒租约 / 20 秒续期） |
| 缓存 / 会话 / 锁 / 事件 | StackExchange.Redis | `3.6.0`（会话、分布式锁、事件队列、SignalR backplane、在线用户索引） |
| 认证 | JwtBearer | `10.0.16`（`MapInboundClaims=false`，HS256，`ClockSkew=Zero`） |
| 接口文档 | Swashbuckle.AspNetCore | `11.0.1`（`/swagger`、`/swagger/v1/swagger.json`） |
| 日志 | Serilog.AspNetCore + Console/File | `11.0.1`（按天与 32MB 滚动，保留 14 天；Testing 不落文件） |
| 表格 / 邮件 / 清洗 | MiniExcel `2.0.1`、MailKit `5.2.0`、AngleSharp `1.11.3` + HtmlSanitizer `11.0.103` | 导入导出、SMTP 发信、公告 HTML 清洗 |
| 验证码 | Lazy.Captcha.Core `2.2.11` + Lazy.SlideCaptcha.Core `2.0.1` | 算术 / 动态 / 滑块拼图，挑战摘要走 `ISessions` 原子消费 |
| 其他 | Cronos `0.13.0`（六段 Cron）、UAParser `3.1.47`、IP2Region.Net `3.0.2`（离线归属地）、zxcvbn-core `7.0.92`、System.DirectoryServices.Protocols `11.0.1`（LDAP） | 调度、客户端信息、密码强度、外部认证 |
| 前端框架 | Vue / Vue Router / Pinia | `3.5.48` / `5.7.6` / `4.1.1` |
| 构建与类型 | Vite / TypeScript / vue-tsc | `8.4.5` / `6.0.3` / `3.4.4` |
| UI 与图标 | TDesign Vue Next `1.21.1`、`tdesign-icons-vue-next` `0.4.12`、Tailwind CSS 和 `@tailwindcss/vite` `4.3.5`、`clsx`、`tailwind-merge` | 组件图标与 5 套 Iconify 资源离线使用，见[前端与 UI 底座](./foundation/frontend-and-ui.md) |
| 数据与实时 | `@tanstack/vue-query`、`openapi-fetch`、`@microsoft/signalr` | 缓存查询、类型化 API、实时通道 |
| 专业控件（复用主流库） | ECharts `6`、Tiptap `3`、LogicFlow `2`、`vue-plugin-hiprint 0.0.62`、JsBarcode、bwip-js、signature_pad、highlight.js、dompurify、vue-draggable-plus、jquery-minicolors | 图表、富文本、流程画布、打印、条码、手写签名、代码高亮、XSS 清洗、拖拽 |
| 测试 | Vitest `5.1.2` + jsdom + `@vue/test-utils`；后端 xUnit `2.9.3` + `Mvc.Testing` | 前端 52 个、后端 63 个测试文件。默认按受影响模块定向验收 |

## 3. 已完成核心里程碑（以当前代码实查为准）

| 里程碑 | 落地证据（真实代码） |
| --- | --- |
| 平台底座：多租户、套餐授权、迁移账本、种子体系 | `LuXiu.Core/Modules/Tenancy`、`SeedData/*`、`SqlSugar/Migrations/*`、`Infrastructure/Bootstrap.cs` |
| 身份与权限：登录/刷新/切租户/外部认证绑定、菜单权限矩阵、数据范围 | `Modules/Tenancy/Api/AuthController.cs`、`Infrastructure/Access.cs`、`Modules/Organization/Services/Roles.cs` |
| 系统配置：字典、参数（含本地化 `optionLabels`）、语种与词条发布、行政区划高德同步 | `Modules/Configuration/*` |
| 协作办理：公告（受众/审批/回执/预约）、站内消息、通知规则与多渠道投递、工作台 | `LuXiu.Application/Modules/Collaboration/*` |
| OA 审批：流程设计发布、8 类节点、子流程、SLA、候选池、加减签、转办委派、监控干预、统计与台账导出、JSON 导入导出/克隆 | `LuXiu.Application/Modules/Oa/*`（10 张 `oa_process_*` 表） |
| 报表与打印：数据集目录与授权、统计报表查询/导出、hiprint 模板发布快照与渲染 | `LuXiu.Application/Modules/Reporting/*` |
| 运维与审计：9 个内置任务、审计三分类 + `traceId` 联查、在线用户、缓存分组清理、运行监控、结构浏览、接口文档 | `LuXiu.Core/Modules/Operations/*` |
| 开放接口：72 端点目录、签名网关、幂等与重放、调用记录 | `LuXiu.Core/Modules/OpenApi/*`、`SignatureGateway.cs` |
| 前端工作台：页签 + KeepAlive、三种导航布局、7 套主题 × 明暗、三档密度、紧凑弹窗表格、离线图标、24 栅格表单、三端双语 | `web/src/layout/*`、`web/src/appearance/*`、`web/src/components/formGrid.ts`、`web/src/modules/localization/*` |
| 质量体系：后端隔离集成宿主（SQLite/内存默认，真实 MySQL/Redis 可选）、OpenAPI 契约导出、错误目录导出、前端 Vitest + `check_locale_keys` | `server/tests/LuXiu.Tests/*`、`web/tests/*`、`web/scripts/*` |

> 说明：`ops/工程对照与验收.md` 记录的是旧 Java 工程的验收数据，不能作为当前 .NET 版本的验收结论；当前验收方式见 [开发与运维](./foundation/dev-and-ops.md)。

> [AGENTS.md 第三部分](../AGENTS.md)规定，现行源码和工程铁律是事实来源。每次代码收口后同步知识库，测试默认检查全部红线。负责人明确的长期协作要求由总控即时记录。

## 4. 按角色推荐的阅读路径

| 角色 | 建议顺序 |
| --- | --- |
| 新加入的后端工程师 | [系统总体架构](./foundation/architecture.md) → [后端与数据底座](./foundation/backend-and-data.md) → [接口契约与错误体系](./foundation/api-and-errors.md) → 目标模块文档 |
| 前端工程师 | [前端与 UI 底座](./foundation/frontend-and-ui.md) → [接口契约与错误体系](./foundation/api-and-errors.md) → [工作台与全局 UX](./modules/home-workspace.md) → 目标模块文档 |
| 运维 / 部署 | [开发与运维](./foundation/dev-and-ops.md) → [运维、审计与通知](./modules/ops-and-audit.md) → [系统总体架构](./foundation/architecture.md) |
| 测试 / QA | [接口契约与错误体系](./foundation/api-and-errors.md) → [后端与数据底座](./foundation/backend-and-data.md)（隔离测试）→ [前端与 UI 底座](./foundation/frontend-and-ui.md)（UI 硬规范）→ 目标模块文档 |
| AI Agent（改代码前） | [总索引](./INDEX.md) → 目标模块文档 → `AGENTS.md` 红线 → 文档「核心代码入口表」中的真实文件 |

## 5. 目录结构

```text
wiki/
├── INDEX.md                     # AI 速查总索引（主题 ↔ 文档 ↔ 代码目录 ↔ 摘要）
├── README.md                    # 本文件：人类阅读总入口
├── foundation/                  # 工程底座（按主题分篇）
│   ├── architecture.md          # 总体架构、多租户隔离、认证与 RBAC/数据权限链路
│   ├── backend-and-data.md      # 解决方案分层、实体与迁移、OpenAPI 导出、隔离回归测试
│   ├── frontend-and-ui.md       # 目录结构、路由与 KeepAlive、契约同步、UI 硬规范、i18n、Vitest
│   ├── api-and-errors.md        # 接口契约、统一响应与错误码、验证码与认证、打印/导入导出/回调
│   └── dev-and-ops.md           # 本地环境、构建与校验命令、脱敏配置、部署脚本与红线速查
└── modules/                     # 业务模块（独立拆篇，便于增量维护）
    ├── home-workspace.md        # 工作台 /home 与全局 UX 增强
    ├── iam-and-tenant.md        # 多租户、组织架构、用户/岗位/角色与菜单权限矩阵
    ├── system-config.md         # 业务字典、系统参数、行政区划与三端双语
    ├── oa-workflow.md           # OA 审批、24 栅格表单、通用流程引擎与 hiprint 打印
    ├── ops-and-audit.md         # 定时任务、审计日志、运行监控与通知公告
    ├── open-api-gateway.md      # 开放接口网关（补充模块）
    ├── file-and-storage.md      # 文件与对象存储（补充模块）
    ├── reporting-and-datasets.md# 报表与数据集（补充模块）
    └── devtools.md              # 开发工具：代码生成器 / 表单构建器 / 图标库（补充模块）
```
