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
updated: 2026-12-31
---

# LuXiu 项目知识库（人类阅读总入口）

LuXiu 是采用 .NET 10、SqlSugar、Vue 3、TDesign Vue Next 和 Tailwind CSS v4 的企业管理系统。宿主超管管理企业和全局配置，企业按授权使用业务模块。参阅[总索引](./INDEX.md)定位源码、契约及实测统计。

## 1. 项目定位

| 维度 | 现状（代码实查） |
| --- | --- |
| 业务形态 | 宿主管理企业、套餐、全局菜单和基线。企业使用组织、账号、文件、公告、OA 审批、报表打印和运维等能力 |
| 运行域 | 宿主 `tenantId="0"`，超管 `accountType=999`。`sys_tenant` 仅登记真实企业。`tenant_type=1` 共享主库并按 `tenant_id` 隔离，`tenant_type=2` 使用独立业务库 |
| 权限与配置 | 菜单全局一份，企业角色权限与功能授权实时取交集。开户只写必要业务数据，内置配置按全局基线与企业覆盖合并，支持按项恢复 |
| 使用入口 | 统一登录按账号或邮箱和密码识别归属，绑定域名限定企业。多个归属验密通过后再选择，启用 TOTP 的账号需完成动态口令验证。超管代管显示常驻横幅，审计保留原操作者和目标企业，见[身份与权限](./modules/iam-and-tenant.md) |
| 交付形态 | 后端 HTTP 服务（Swagger + SignalR），前端 SPA 静态站点；开放接口通过 HMAC 签名网关对外提供 |
| 工程红线 | [AGENTS.md](../AGENTS.md) 要求模块内 `Api/ → Services/ → Domain/ & Entity/`，界面复用 TDesign 与离线图标，按影响范围验收。不得擅改布局或删减业务种子，由总控审核并按阶段提交 |

## 2. 技术栈与责任边界

版本和命令集中在[后端工程手册](../server/README.md)及[前端工程手册](../web/README.md)。下表按问题选择入口，源码数量及契约统计见[总索引](./INDEX.md)。

| 遇到的问题 | 先看哪里 | 关键边界 |
| --- | --- | --- |
| 零表初始化、独立库与全局配置 | [后端与数据](./foundation/backend-and-data.md) | .NET 10、SqlSugar 实体对比、按序种子、双层缓存修订号 |
| 分布式部署和消息一致性 | [系统架构](./foundation/architecture.md) | Redis 会话、DistributedLock.Redis、FusionCache 与 HybridCache、CAP 事务发布和消费去重 |
| 登录与接口安全 | [接口契约](./foundation/api-and-errors.md) | 账号路由、TOTP、JWT、OpenID Connect、LDAP、ALTCHA、分区限流与签名入口 |
| 上传后找不到文件 | [文件与对象存储](./modules/file-and-storage.md) | 本地卷或 AWSSDK.S3 兼容端点，按上传时的存储配置读取 |
| 定时任务与消息投递 | [运维、审计与通知](./modules/ops-and-audit.md) | Quartz.NET 触发器、任务互斥、Health Checks、Polly v8、CAP |
| 审批挂起与恢复 | [OA 工作流](./modules/oa-workflow.md) | 发布版本、Elsa Workflows 3 书签、LogicFlow 布局与业务表单 |
| 数据集、报表与打印 | [报表与数据集](./modules/reporting-and-datasets.md) | 数据集授权、来源权限、行范围及打印快照 |
| 表单、代码预览和图标 | [开发工具](./modules/devtools.md) | form-create、Scriban、离线图标注册表 |
| 菜单、语言与页面状态 | [前端与 UI](./foundation/frontend-and-ui.md) | Vue 3、TDesign、Tailwind CSS v4、Vue I18n 与查询缓存 |
| 联调、测试与上线 | [开发与运维](./foundation/dev-and-ops.md) | xUnit、Vitest、OpenAPI 类型核对、定向实机与部署检查 |

## 3. 业务能力与代码索引

| 能力 | 源码入口 |
| --- | --- |
| 多租户底座、套餐授权、自动建表与全局种子 | [启动入口](../server/src/LuXiu.Core/Infrastructure/Bootstrap.cs)、[实体发现](../server/src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs)、[基线合并](../server/src/LuXiu.Core/SqlSugar/Baseline.cs) |
| 身份与权限：登录/刷新/切租户/外部认证绑定、菜单权限矩阵、数据范围 | `Modules/Tenancy/Api/AuthController.cs`、`Infrastructure/Access.cs`、`Modules/Organization/Services/RoleService.cs` |
| 系统配置：字典、参数（含本地化 `optionLabels`）、语种与词条发布、行政区划高德同步 | `Modules/Configuration/*` |
| 协作办理：公告（受众/审批/回执/预约）、站内消息、通知规则与多渠道投递、工作台 | `LuXiu.Application/Modules/Collaboration/*` |
| OA 审批：流程设计发布、8 类节点、子流程、SLA、候选池、加减签、转办委派、监控干预、统计与台账导出、JSON 导入导出/克隆 | `LuXiu.Application/Modules/Oa/*`（10 张 `oa_process_*` 表） |
| 报表与打印：数据集目录与授权、统计报表查询/导出、hiprint 模板发布快照与渲染 | `LuXiu.Application/Modules/Reporting/*` |
| 运维与审计：9 个内置任务、审计三分类 + `traceId` 联查、在线 IP 脱敏与授权查看、缓存清理、运行监控、结构浏览、接口文档 | `LuXiu.Core/Modules/Operations/*` |
| 开放接口：72 端点目录、签名网关、幂等与重放、调用记录 | `LuXiu.Core/Modules/OpenApi/*`、`SignatureGateway.cs` |
| 前端工作台：页签 + KeepAlive、三种导航布局、7 套主题 × 明暗、三档密度、紧凑弹窗表格、离线图标、24 栅格表单、三端双语 | `web/src/layout/*`、`web/src/appearance/*`、`web/src/components/formGrid.ts`、`web/src/modules/configuration/*` |
| 质量体系：后端隔离集成宿主（SQLite/内存默认，真实 MySQL/Redis 可选）、OpenAPI 契约导出、错误目录导出、前端 Vitest + `check_locale_keys` | `server/tests/LuXiu.Tests/*`、`web/tests/*`、`web/scripts/*` |

> 首次部署见[部署与恢复](../ops/部署与恢复.md)。定向回归和业务数据保留规则见[工程对照与验收](../ops/工程对照与验收.md)。

> [工程铁律](../AGENTS.md)要求按现行实现同步并清理代码、配置、契约、测试和知识库。总控即时记录负责人确认的长期要求，并在当轮回复中列明工程铁律的变更位置及具体增删。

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
│   ├── backend-and-data.md      # 解决方案分层、实体与自动建表、OpenAPI 导出、隔离回归测试
│   ├── frontend-and-ui.md       # 目录结构、路由与 KeepAlive、契约同步、UI 硬规范、i18n、Vitest
│   ├── api-and-errors.md        # 接口契约、统一响应与错误码、验证码与认证、打印/导入导出/回调
│   └── dev-and-ops.md           # 本地环境、构建与校验命令、脱敏配置、部署与红线速查
└── modules/                     # 业务模块（独立拆篇，便于增量维护）
    ├── home-workspace.md        # 工作台 /home 与全局 UX 增强
    ├── iam-and-tenant.md        # 多租户、组织架构、用户/岗位/角色与菜单权限矩阵
    ├── system-config.md         # 业务字典、系统参数、行政区划与三端双语
    ├── oa-workflow.md           # OA 审批、24 栅格表单、通用流程引擎与 hiprint 打印
    ├── ops-and-audit.md         # 定时任务、审计日志、运行监控与通知公告
    ├── open-api-gateway.md      # 开放接口网关
    ├── file-and-storage.md      # 文件与对象存储
    ├── reporting-and-datasets.md # 报表与数据集
    └── devtools.md              # 开发工具：代码生成器 / 表单构建器 / 图标库
```
