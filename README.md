<h1 align="center">LuXiu Admin</h1>

<p align="center">
  <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET_10-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10" /></a>
  <a href="https://vuejs.org/"><img src="https://img.shields.io/badge/Vue_3.5-4FC08D?style=flat-square&logo=vuedotjs&logoColor=white" alt="Vue 3.5" /></a>
  <a href="https://www.typescriptlang.org/"><img src="https://img.shields.io/badge/TypeScript_6-3178C6?style=flat-square&logo=typescript&logoColor=white" alt="TypeScript 6" /></a>
  <a href="https://vitejs.dev/"><img src="https://img.shields.io/badge/Vite_8-646CFF?style=flat-square&logo=vite&logoColor=white" alt="Vite 8" /></a>
  <a href="https://tailwindcss.com/"><img src="https://img.shields.io/badge/Tailwind_CSS_v4-06B6D4?style=flat-square&logo=tailwindcss&logoColor=white" alt="Tailwind CSS v4" /></a>
  <a href="https://www.mysql.com/"><img src="https://img.shields.io/badge/MySQL_8-4479A1?style=flat-square&logo=mysql&logoColor=white" alt="MySQL 8" /></a>
  <a href="https://redis.io/"><img src="https://img.shields.io/badge/Redis-DC382D?style=flat-square&logo=redis&logoColor=white" alt="Redis" /></a>
  <a href="https://www.openapis.org/"><img src="https://img.shields.io/badge/OpenAPI_3.0.4-6BA539?style=flat-square&logo=openapiinitiative&logoColor=white" alt="OpenAPI 3.0.4" /></a>
</p>

<p align="center">
  <b>企业级多租户全栈后台管理平台</b> — 基于 .NET 10 + Vue 3.5 + TDesign Vue Next + Tailwind CSS v4，前后端分离架构。
</p>

<p align="center">
  <a href="#-快速开始">快速开始</a> ｜
  <a href="#-界面预览">界面预览</a> ｜
  <a href="#-十大业务域">业务模块</a> ｜
  <a href="server/README.md">后端手册</a> ｜
  <a href="web/README.md">前端手册</a> ｜
  <a href="wiki/README.md">架构知识库</a>
</p>

---

## 📖 项目简介

**LuXiu Admin** 是一套面向企业级多租户场景的全栈后台管理系统，采用 `.NET 10` 与 `Vue 3 + TypeScript` 前后端分离架构。系统内置宿主超管与共享库/独立库双模式企业隔离、反射自动建表与确定性种子同步、全局基线与租户增量覆盖、OA 审批工作流、可视化动态表单、报表与打印、开放接口网关、审计运维与代码生成器等核心能力，帮助团队快速构建可扩展的企业级 SaaS 或私有化中后台系统。

---

## ✨ 核心特性

### 认证与安全
- **统一身份认证** — JWT Bearer 令牌与刷新续期、账号锁定与登录审计、OIDC（Discovery / JWKS 验签）、OAuth2 与 LDAP 外部认证绑定
- **多模式人机校验** — 支持自托管 ALTCHA v2（Proof-of-Work）、动态算术/字符图形验证码及按需启用的 Cloudflare Turnstile
- **多租户权限体系** — 宿主超管（`TenantId = 0`）+ 真实企业租户（共享库/独立库），角色菜单与企业套餐授权实时取交集，支持数据权限范围与超管切企双主体审计
- **开放接口治理** — 应用密钥、签名验签、端点级授权、分布式限流配额（`RateLimiting` + `RedisRateLimiting`）、请求幂等与调用链路追踪

### 系统与框架
- **多数据库与反射自动同步** — 基于 SqlSugarCore 支持 MySQL / SQLite / SQL Server / PostgreSQL / Oracle，启动持分布式锁反射扫描实体自动同步表、列、索引与 MySQL 注释，二次启动零 DDL
- **零拷贝开户与增量覆盖** — 十类全局配置主库单份维护，企业开户零元数据拷贝，修改仅存增量并支持一键恢复默认，配合 `(globalRev, tenantRev)` 双层缓存修订号自动失效
- **主流基础设施底座** — 二级缓存（`HybridCache` + `FusionCache` + Redis Backplane）、分布式锁（`Medallion.Threading`）、集群定时调度（`Quartz.NET 3`）、事务发件箱事件总线（`DotNetCore.CAP 10`）、弹性 HTTP（`Polly v8`）
- **契约驱动与双语零差异** — 服务端自动导出 OpenAPI 3.0.4 驱动前端 `v1.generated.ts` 类型生成；前后端三端 3,205 键中英文词库自动校验 100% 一致

### 业务能力
- **OA 审批工作流** — 基于 `Elsa Workflows 3` + `LogicFlow / Dagre` 自动布局，支持会签、或签、加减签、退回、转办、抄送、离岗代理、超时 SLA 与签名回调
- **低代码表单与代码生成** — 基于 `@form-create/tdesign` 实现 24 栅格动态表单（设计器 / 预览 / 发起 / 详情四处一致）；基于 `Scriban` 模板引擎支持单表、树表、主子表代码预览与下载
- **报表与打印设计** — 数据集目录授权、可视化统计报表查询、`vue-plugin-hiprint` 打印模板设计与快照预览
- **文件与多云存储** — 基于 `AWSSDK.S3` 统一支持本地磁盘与 S3 / MinIO / 阿里云 OSS / 腾讯云 COS，内置在线预览、授权转交与回收站
- **实时协作与运维** — SignalR 实时站内消息、公告发布与回执、五类通知规则与双语消息模板、操作/运行日志归档、在线用户、缓存监控、接口文档与数据库结构浏览

### UI / UX
- **现代设计体系** — TDesign Vue Next + Tailwind CSS v4 + 4px 栅格，支持明暗主题、多色板与中英文即时切换
- **静态资源自托管** — 图标集（Iconify 全量离线包）、字体样式、ALTCHA Worker 与 IP2Region 地区库均随包自托管，零公网 CDN 依赖
- **双端自适应** — 完整适配桌面端（`1920 × 911`）与移动端（`390 × 844`），单滚无双滚动条、零横向溢出

---

## 🎨 界面预览

### 登录页
![统一登录入口](docs/screenshots/login.jpg)

### 桌面工作台（`1920 × 911`）

| 功能 | 截图 |
| --- | --- |
| 工作台总览 | ![宿主工作台](docs/screenshots/workbench.jpg) |
| 通知规则（全局基线与覆盖） | ![通知规则](docs/screenshots/notification-rules.jpg) |
| Quartz.NET 定时任务调度 | ![定时任务](docs/screenshots/scheduled-tasks.jpg) |
| 数据库结构浏览 | ![结构浏览](docs/screenshots/schema-browser.jpg) |
| 在线接口文档（476 操作） | ![接口文档](docs/screenshots/interface-docs.jpg) |
| 24 栅格可视化表单构建器 | ![表单构建器](docs/screenshots/form-builder.jpg) |

### 手机端（`390 × 844`）

| 移动登录 | 移动工作台 | 移动业务配置 |
| :---: | :---: | :---: |
| ![移动登录](docs/screenshots/mobile-login.jpg) | ![移动工作台](docs/screenshots/mobile-workbench.jpg) | ![移动通知规则](docs/screenshots/mobile-rules.jpg) |

---

## 🧩 十大业务域

前后端严格 **10 ↔ 10 同名一一对应**，后端模块内严格单向 `Api → Services → Domain & Entity`，前端模块内统一按 `pages / components / composables / api / model / styles` 分层：

| 业务域 | 前端目录 | 后端目录 | 核心能力 |
| --- | --- | --- | --- |
| **租户与身份** | [`web/src/modules/tenancy`](web/src/modules/tenancy/) | [`Core/Modules/Tenancy`](server/src/LuXiu.Core/Modules/Tenancy/) | 统一登录、企业开户与套餐授权、域名绑定、超管切企代管、个人中心与外部绑定 |
| **组织与权限** | [`web/src/modules/organization`](web/src/modules/organization/) | [`Core/Modules/Organization`](server/src/LuXiu.Core/Modules/Organization/) | 组织架构树、岗位、角色与数据范围、账号管理、CSV 批量导入与在线会话 |
| **系统配置** | [`web/src/modules/configuration`](web/src/modules/configuration/) | [`Core/Modules/Configuration`](server/src/LuXiu.Core/Modules/Configuration/) | 全局菜单、数据字典、系统参数、行政区划、多语言与词条包、品牌与认证集成 |
| **文件与存储** | [`web/src/modules/file`](web/src/modules/file/) | [`Core/Modules/File`](server/src/LuXiu.Core/Modules/File/) | 本地卷与 S3 兼容多云存储、上传下载、在线预览、授权转交与回收站 |
| **审计与运维** | [`web/src/modules/operations`](web/src/modules/operations/) | [`Core/Modules/Operations`](server/src/LuXiu.Core/Modules/Operations/) | 审计中心、运行日志与归档、Quartz 定时任务、在线用户、缓存监控、接口文档与结构浏览 |
| **开放接口** | [`web/src/modules/openapi`](web/src/modules/openapi/) | [`Core/Modules/OpenApi`](server/src/LuXiu.Core/Modules/OpenApi/) | 开放应用、签名密钥、端点授权与配额、请求幂等、调用链路与重试 |
| **开发工具** | [`web/src/modules/devtools`](web/src/modules/devtools/) | [`Core/Modules/Devtools`](server/src/LuXiu.Core/Modules/Devtools/) | Scriban 代码生成器、24 栅格表单构建器、离线图标库 |
| **工作台与协作** | [`web/src/modules/collaboration`](web/src/modules/collaboration/) | [`Application/Modules/Collaboration`](server/src/LuXiu.Application/Modules/Collaboration/) | 工作台仪表盘、待办提醒、公告与回执、SignalR 站内消息、通知规则与模板 |
| **报表与打印** | [`web/src/modules/reporting`](web/src/modules/reporting/) | [`Application/Modules/Reporting`](server/src/LuXiu.Application/Modules/Reporting/) | 数据集目录与授权、可视化统计报表设计、Hiprint 打印模板与预览 |
| **OA 审批** | [`web/src/modules/oa`](web/src/modules/oa/) | [`Application/Modules/Oa`](server/src/LuXiu.Application/Modules/Oa/) | Elsa Workflows 3 流程编排、LogicFlow 流程图、审批中心、代理、超时与回调 |

---

## 🛠 技术栈

> 完整依赖包清单与细节见 [后端工程手册](server/README.md) 与 [前端工程手册](web/README.md)。

### 后端核心依赖（`.NET 10`）

| 技术 | 版本 | 说明 |
| --- | --- | --- |
| [.NET / ASP.NET Core](https://dotnet.microsoft.com/) | `10.0` | 高性能跨平台 Web API 运行时 |
| [SqlSugarCore](https://www.donet5.com/) | `5.1.4.222` | 多数据库 ORM、租户过滤与反射自动同步 |
| [Elsa Workflows](https://v3.elsaworkflows.io/) | `3.11.3` | OA 审批工作流编排与书签持久化引擎 |
| [Quartz.NET](https://www.quartz-scheduler.net/) | `3.22.17` | 集群定时任务调度与多租户巡检 |
| [DotNetCore.CAP](https://cap.dotnetcore.xyz/) | `10.1.1` | 事务性发件箱事件总线与可靠投递 |
| [FusionCache](https://github.com/ZiggyCreatures/FusionCache) | `2.10.0` | HybridCache 二级缓存与 Redis Backplane 失效 |
| [DistributedLock.Redis](https://github.com/madelson/DistributedLock) | `1.1.1` | Redis 分布式锁与自动续租 |
| [AWSSDK.S3](https://aws.amazon.com/sdk-for-net/) | `4.1.100.3` | 标准 S3 协议多云对象存储（S3 / MinIO / OSS / COS） |
| [Scriban](https://github.com/scriban/scriban) | `7.7.0` | 代码生成器模板渲染引擎 |
| [Swashbuckle.AspNetCore](https://github.com/domaindrivendev/Swashbuckle.AspNetCore) | `11.0.1` | OpenAPI 3.0.4 契约与 Swagger UI |

### 前端核心依赖（`Vue 3 + TypeScript`）

| 技术 | 版本 | 说明 |
| --- | --- | --- |
| [Vue](https://vuejs.org/) / [Vite](https://vitejs.dev/) | `3.5.48` / `8.4.5` | Vue 3 组合式框架与新一代构建工具 |
| [TDesign Vue Next](https://tdesign.tencent.com/vue-next/) | `1.21.1` | 企业级 Vue 3 组件库 |
| [Tailwind CSS](https://tailwindcss.com/) | `4.3.5` | 原子化 CSS v4 样式引擎 |
| [Vue Router](https://router.vuejs.org/) / [Pinia](https://pinia.vuejs.org/) | `5.7.6` / `4.1.1` | 动态菜单路由与状态管理 |
| [vue-i18n](https://vue-i18n.intlify.dev/) | `11.7.3` | 运行时中英文国际化与热合并服务端词库 |
| [@form-create/tdesign](https://www.form-create.com/) | `3.3.8` | 24 栅格动态表单渲染、校验与联动引擎 |
| [LogicFlow](https://site.logic-flow.cn/) | `2.2.5` | 审批流程图画布与 `@logicflow/layout` Dagre 自动布局 |
| [ECharts](https://echarts.apache.org/) / [Tiptap](https://tiptap.dev/) | `6.1.0` / `3.35.3` | 数据可视化图表与富文本编辑器 |
| [vue-plugin-hiprint](https://github.com/CcSimple/vue-plugin-hiprint) / [Cropper.js](https://fengyuanchen.github.io/cropperjs/) | `0.0.62` / `2.1.0` | 打印模板设计与头像裁剪 |

---

## 🔧 环境要求

- **.NET SDK** >= `10.0`
- **Node.js** >= `24.15`（推荐 `pnpm 12.x`）
- **数据库**：MySQL 8.0+ / SQLite / SQL Server / PostgreSQL / Oracle（本地速启可直接用 SQLite，零外部依赖）
- **缓存**：Redis 6.2+（本地速启可开启 `Redis__InMemory=true`）

---

## 🚀 快速开始

### 1. 克隆仓库

```powershell
git clone https://github.com/VickyXiu/LuXiu-Admin.git
cd LuXiu-Admin
```

### 2. 启动后端（默认 `http://127.0.0.1:5180`）

**方式 A · Visual Studio 调试（推荐）**
1. 打开 `server/LuXiu.sln`，将 `LuXiu.Web.Entry` 设为启动项目；
2. 配置 `server/src/LuXiu.Web.Entry/appsettings.Development.json`（详见 [server/README.md](server/README.md)）；
3. 按 `F5` 启动，自动建表并初始化内置种子，访问 `http://127.0.0.1:5180/swagger`。

**方式 B · 零外部依赖命令行速启（SQLite + 内存模式）**

```powershell
cd server/src/LuXiu.Web.Entry
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ASPNETCORE_URLS = "http://127.0.0.1:5180"
$env:DataSource__DbType = "2"
$env:DataSource__Url = "Data Source=data/main.db"
$env:Redis__InMemory = "true"
$env:Database__Initialization__AutoUpgrade = "true"
$env:Database__Initialization__InitializeTables = "true"
$env:Database__Initialization__InitializeSeedData = "true"
$env:Bootstrap__Account = "admin"
$env:Bootstrap__Password = "ChangeMe@2026"
dotnet run
```

### 3. 启动前端（默认 `http://127.0.0.1:5173`）

```powershell
cd web
pnpm install --frozen-lockfile
pnpm run dev
```

浏览器打开 `http://127.0.0.1:5173/login` 即可访问系统（开发代理自动转发 `/api`、`/hubs/realtime` 与 `/health` 到 `5180`）。

---

## 📁 目录结构

```text
LuXiu/
├── server/                     # .NET 10 后端解决方案
│   ├── LuXiu.sln
│   ├── src/
│   │   ├── LuXiu.Core/         # 7 个平台域 + SqlSugar/缓存/锁/事件/种子底座
│   │   ├── LuXiu.Application/  # 3 个企业域（Collaboration / Reporting / Oa）
│   │   └── LuXiu.Web.Entry/    # 宿主入口、鉴权、OpenAPI、SignalR、多环境配置
│   └── tests/LuXiu.Tests/      # xUnit 领域单测与集成测试
├── web/                        # Vue 3 + TypeScript 前端工程
│   ├── scripts/                # OpenAPI 类型生成、三端双语键校验
│   ├── src/
│   │   ├── components/         # 公共组件与离线图标体系（components/icons/）
│   │   ├── layout/             # 主壳层、顶栏、侧栏、多页签、切企横幅
│   │   └── modules/            # 与后端 1:1 同名的 10 个业务域
│   └── tests/                  # Vitest 组件与交互测试
├── docs/screenshots/           # 项目实机预览截图（桌面 + 移动）
├── wiki/                       # 架构、数据模型、接口契约与各模块知识库
├── ops/                        # 部署恢复手册与工程验收对照
└── AGENTS.md                   # 全栈工程红线、分层边界与协作规范
```

---

## 📐 设计原则

1. **严格单向分层** — 跨工程 `Web.Entry → Application → Core`，模块内 `Api → Services → Domain & Entity`，严禁反向依赖或控制器直碰数据库
2. **前后端对称治理** — 10 个业务域前后端同名 1:1 对齐，OpenAPI 3.0.4 自动生成类型，杜绝前后端两张皮
3. **主流框架优先** — 优先复用成熟主流开源框架，拒绝重复手写调度、工作流、缓存、锁、动态表单等底层轮子
4. **空库自动就绪** — 所有结构与基线种子均以全新零表空库直接启动可用为唯一基准，无历史迁移包袱

---

## 🌍 浏览器支持

支持所有现代浏览器（Chrome / Edge / Firefox / Safari 最新稳定版）及移动端主流浏览器，不支持 IE。

---

## 📦 构建部署

```powershell
# 后端发布
cd server
dotnet publish .\src\LuXiu.Web.Entry\LuXiu.Web.Entry.csproj -c Release -o .\publish\service

# 前端构建（产物输出至 web/dist/）
cd web
pnpm run build
```

生产环境配置、空库维护初始化与密钥环备份恢复详见 [部署与恢复手册](ops/部署与恢复.md)。

---

## 📚 文档导航

| 文档 | 说明 |
| --- | --- |
| [server/README.md](server/README.md) | 后端完整技术栈、分层与命名规范、多租户与自动同步、配置与测试指南 |
| [web/README.md](web/README.md) | 前端完整技术栈、10 域目录树、类型生成、双语同步、离线图标与构建指南 |
| [wiki/README.md](wiki/README.md) | 深度架构知识库（[架构总览](wiki/foundation/architecture.md) · [数据底座](wiki/foundation/backend-and-data.md) · [接口契约](wiki/foundation/api-and-errors.md) · [全模块索引](wiki/INDEX.md)） |
| [ops/部署与恢复.md](ops/部署与恢复.md) | 生产部署、空库初始化、备份恢复与工程验收对照 |
| [AGENTS.md](AGENTS.md) | 项目开发红线、前后端 1:1 命名标准、测试门禁与 Git 提交纪律 |
