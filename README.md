<div align="center">

# LuXiu Admin · 陆修企业多租户管理平台

**面向私有化与纯内网部署的企业级多租户全栈管理平台**

基于 **.NET 10 + Vue 3 + TDesign Vue Next + Tailwind CSS v4** 构建<br/>
宿主超管与双模式企业隔离 · 反射自动建表与种子同步 · 全局基线与租户增量覆盖 · 全栈主流开源框架

<p>
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white&labelColor=2B1B66" alt=".NET 10" />
  <img src="https://img.shields.io/badge/Vue-3.5-42B883?style=flat-square&logo=vuedotjs&logoColor=white&labelColor=1F4E3D" alt="Vue 3.5" />
  <img src="https://img.shields.io/badge/TypeScript-6.0-3178C6?style=flat-square&logo=typescript&logoColor=white&labelColor=1B3A63" alt="TypeScript 6" />
  <img src="https://img.shields.io/badge/TDesign-Vue%20Next-0052D9?style=flat-square&labelColor=002B73" alt="TDesign Vue Next" />
  <img src="https://img.shields.io/badge/Tailwind%20CSS-v4-06B6D4?style=flat-square&logo=tailwindcss&logoColor=white&labelColor=0E4F61" alt="Tailwind CSS v4" />
  <img src="https://img.shields.io/badge/SqlSugar-5.1-EA580C?style=flat-square&labelColor=7C2D12" alt="SqlSugar" />
  <img src="https://img.shields.io/badge/Elsa%20Workflows-3.11-7C3AED?style=flat-square&labelColor=3B1C7A" alt="Elsa Workflows 3" />
  <img src="https://img.shields.io/badge/Quartz.NET-3.22-0284C7?style=flat-square&labelColor=0C4A6E" alt="Quartz.NET" />
  <img src="https://img.shields.io/badge/DotNetCore.CAP-10.1-059669?style=flat-square&labelColor=064E3B" alt="DotNetCore.CAP" />
  <img src="https://img.shields.io/badge/Deploy-Self--Hosted-2563EB?style=flat-square&labelColor=1E3A8A" alt="支持私有化部署" />
</p>

[快速开始](#-快速开始) · [核心特性](#-核心特性) · [界面预览](#-界面实机预览) · [业务模块](#-十大业务域前后端-11-对齐) · [后端手册](server/README.md) · [前端手册](web/README.md) · [知识库](wiki/README.md)

</div>

---

## ✨ 核心特性

- **🏢 真实多租户双模式隔离**：摒弃伪“平台租户”，以宿主超管（`AccountType = 999`，`TenantId = 0`）统管全局；同一套实例同时支持**共享库**与**独立库**企业租户，支持企业域名自动识别、一键切企代管与双主体操作审计。
- **⚡ 零拷贝开户与全局基线增量覆盖**：全局菜单与十类内置配置（字典、参数、多语言词条包、区划、通知规则、消息模板、报表数据集、开放策略、归档策略、定时任务）主库单份维护，企业开户零元数据拷贝，修改仅存增量并支持一键恢复默认，配合 `(globalRev, tenantRev)` 双层缓存修订号自动失效。
- **🔄 反射自动建表与确定性种子同步**：启动持有分布式锁，自动反射扫描全部 SqlSugar 实体比对物理表、列定义、索引与 MySQL 注释，仅执行差异 DDL（二次启动零写入），彻底告别手写版本迁移脚本。
- **🛡️ 支持私有化与内网部署（核心静态资源零外网 CDN）**：前端组件、图标集、3,205 键双语词库、IP2Region 地区库与 ALTCHA v2 人机校验均随包自托管，断网环境亦可正常运行；高德区划同步、外部 OIDC/OAuth/LDAP、Turnstile、SMTP 邮件、Webhook 与云对象存储等外部能力均按需启用。
- **🧩 全栈主流成熟框架驱动**：工作流引擎（`Elsa Workflows 3`）、定时调度（`Quartz.NET`）、事务事件总线（`DotNetCore.CAP`）、多级缓存（`HybridCache` + `FusionCache`）、分布式锁（`Medallion.Threading`）、多云对象存储（`AWSSDK.S3`）、动态表单（`@form-create/tdesign`）、流程画布（`LogicFlow` + `Dagre`）、打印设计（`vue-plugin-hiprint`）、富文本（`Tiptap 3`）、图表（`ECharts 6`）、头像裁剪（`Cropper.js`）全面拥抱主流开源生态。
- **📐 前后端 10 ↔ 10 对称工程规范**：前后端 10 个业务域严格同名一一对应；后端严守 `Web.Entry → Application → Core` 与模块内 `Api → Services → Domain` 单向分层；OpenAPI 3.0.4 自动生成前端 TypeScript 类型，中英文三端词库 100% 零差异。

---

## 🏗️ 系统架构

```mermaid
flowchart TB
  subgraph Client["前端层 · Vue 3 + TypeScript + TDesign Vue Next + Tailwind CSS v4"]
    UI["10 大对称业务域（pages / components / composables / api / model）<br/>vue-i18n · Pinia · Vue Query · FormCreate · LogicFlow · ECharts · Tiptap · Hiprint · ALTCHA"]
  end

  subgraph Server["后端层 · .NET 10（严格单向：Web.Entry → Application → Core）"]
    ENTRY["LuXiu.Web.Entry<br/>ASP.NET Core API · JWT / OIDC / LDAP · RateLimiting · SignalR · OpenAPI 3.0.4"]
    APP["LuXiu.Application<br/>Collaboration · Reporting · Oa"]
    CORE["LuXiu.Core<br/>Tenancy · Organization · Configuration · File · Operations · OpenApi · Devtools"]
  end

  subgraph Infra["基础设施与主流引擎底座"]
    SQL["SqlSugarCore<br/>MySQL / SQLite / PG / MSSQL / Oracle<br/>共享主库 + 独立企业库"]
    CACHE["HybridCache + FusionCache<br/>Redis Backplane · DistributedLock.Redis"]
    JOB["Quartz.NET 3.x<br/>集群计划与多租户巡检"]
    MSG["DotNetCore.CAP 10.x<br/>事务发件箱与可靠订阅"]
    FLOW["Elsa Workflows 3.x<br/>审批流程编排与书签恢复"]
    OBJ["AWSSDK.S3 + Local<br/>S3 / MinIO / OSS / COS / 本地卷"]
  end

  UI <-->|"/api/v1 · /hubs/realtime"| ENTRY
  ENTRY --> APP
  ENTRY --> CORE
  APP --> CORE
  APP --> FLOW
  CORE --> SQL
  CORE --> CACHE
  CORE --> JOB
  CORE --> MSG
  CORE --> OBJ
```

> 模块内部统一单向依赖：**`Api/（控制器） → Services/（应用服务） → Domain/（纯规则） & Entity/（实体）`**，详细请求链路与设计说明见 [架构总览](wiki/foundation/architecture.md)。

---

## 📸 界面实机预览

> 以下均为桌面端（`1920 × 911`）实机运行截图，支持深浅主题、多色板与中英文即时切换，同时完整适配移动端（`390 × 844`）。点击图片可查看原图。

<table>
  <tr>
    <td width="50%" align="center">
      <a href="docs/screenshots/login.jpg"><img src="docs/screenshots/login.jpg" alt="统一登录页" /></a><br/>
      <sub><b>统一登录入口</b> · 域名自动锁定企业，统一入口留空直登宿主</sub>
    </td>
    <td width="50%" align="center">
      <a href="docs/screenshots/workbench.jpg"><img src="docs/screenshots/workbench.jpg" alt="宿主工作台" /></a><br/>
      <sub><b>工作台总览</b> · ECharts 趋势图表、待办办理与快捷入口</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <a href="docs/screenshots/notification-rules.jpg"><img src="docs/screenshots/notification-rules.jpg" alt="通知规则全局基线" /></a><br/>
      <sub><b>通知规则</b> · 五类全局基线 + 企业增量覆盖与一键恢复默认</sub>
    </td>
    <td width="50%" align="center">
      <a href="docs/screenshots/scheduled-tasks.jpg"><img src="docs/screenshots/scheduled-tasks.jpg" alt="定时任务调度中心" /></a><br/>
      <sub><b>Quartz.NET 定时任务</b> · Cron 可读解析、集群防重入与执行历史</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <a href="docs/screenshots/schema-browser.jpg"><img src="docs/screenshots/schema-browser.jpg" alt="数据库结构浏览" /></a><br/>
      <sub><b>数据库结构浏览</b> · 桌面左树检索、表列定义与注释核对</sub>
    </td>
    <td width="50%" align="center">
      <a href="docs/screenshots/interface-docs.jpg"><img src="docs/screenshots/interface-docs.jpg" alt="在线接口文档" /></a><br/>
      <sub><b>在线接口文档</b> · 364 路径 / 476 操作按分组检索与权限对照</sub>
    </td>
  </tr>
  <tr>
    <td colspan="2" align="center">
      <a href="docs/screenshots/form-builder.jpg"><img src="docs/screenshots/form-builder.jpg" alt="24 栅格表单构建器" width="75%" /></a><br/>
      <sub><b>可视化表单构建器</b> · 基于 @form-create/tdesign，设计器 / 预览 / OA 发起 / 详情四处 24 栅格 100% 一致</sub>
    </td>
  </tr>
</table>

---

## 🧩 十大业务域（前后端 1:1 对齐）

| 业务域 | 前端模块（`web/src/modules/`） | 后端模块（`server/src/`） | 核心能力 |
| --- | --- | --- | --- |
| **租户与身份** | [`tenancy`](web/src/modules/tenancy/) | [`Core/Modules/Tenancy`](server/src/LuXiu.Core/Modules/Tenancy/) | 统一登录、ALTCHA/图形/Turnstile 校验、企业开户与套餐授权、域名绑定、超管切企代管、个人资料与外部认证绑定 |
| **组织与权限** | [`organization`](web/src/modules/organization/) | [`Core/Modules/Organization`](server/src/LuXiu.Core/Modules/Organization/) | 组织架构树、岗位、角色与数据范围、账号管理、CSV 批量导入、账号锁定与在线会话 |
| **系统配置** | [`configuration`](web/src/modules/configuration/) | [`Core/Modules/Configuration`](server/src/LuXiu.Core/Modules/Configuration/) | 全局菜单、数据字典、系统参数、行政区划（高德同步）、多语言与 3,205 键增量词条包、品牌与 OIDC/LDAP 认证源 |
| **文件与存储** | [`file`](web/src/modules/file/) | [`Core/Modules/File`](server/src/LuXiu.Core/Modules/File/) | 本地卷与 S3/MinIO/OSS/COS 多云存储（`AWSSDK.S3`）、上传下载、在线预览、授权转交与回收站 |
| **审计与运维** | [`operations`](web/src/modules/operations/) | [`Core/Modules/Operations`](server/src/LuXiu.Core/Modules/Operations/) | 操作/登录审计、运行日志、日志归档、Quartz 定时任务、在线用户、FusionCache 缓存监控、接口文档与结构浏览 |
| **开放接口** | [`openapi`](web/src/modules/openapi/) | [`Core/Modules/OpenApi`](server/src/LuXiu.Core/Modules/OpenApi/) | 开放应用、签名密钥、端点授权与限流配额、请求幂等、调用链路日志与失败重试 |
| **开发工具** | [`devtools`](web/src/modules/devtools/) | [`Core/Modules/Devtools`](server/src/LuXiu.Core/Modules/Devtools/) | Scriban 代码生成器（单表/树表/主子表预览与 ZIP 下载）、24 栅格表单构建器、全量离线图标库 |
| **工作台与协作** | [`collaboration`](web/src/modules/collaboration/) | [`Application/Modules/Collaboration`](server/src/LuXiu.Application/Modules/Collaboration/) | 工作台仪表盘、待办提醒、公告发布与回执、SignalR 站内消息、通知规则与双语消息模板 |
| **报表与打印** | [`reporting`](web/src/modules/reporting/) | [`Application/Modules/Reporting`](server/src/LuXiu.Application/Modules/Reporting/) | 数据集目录与权限授权、可视化统计报表设计与查询、Hiprint 打印模板设计与快照预览 |
| **OA 审批** | [`oa`](web/src/modules/oa/) | [`Application/Modules/Oa`](server/src/LuXiu.Application/Modules/Oa/) | Elsa Workflows 3 流程编排、LogicFlow + Dagre 自动布局、会签/或签/加减签/退回/转办/抄送/代理、超时 SLA 与签名回调 |

---

## 🛠️ 核心技术栈总览

> 完整依赖包清单与精确版本号请分别查看 [后端工程手册](server/README.md) 与 [前端工程手册](web/README.md)。

| 维度 | 后端（.NET 10） | 前端（Vue 3 + TS） |
| --- | --- | --- |
| **基础框架** | ASP.NET Core Web API（`net10.0`） | Vue 3.5 · TypeScript 6 · Vite 8 · Vue Router 5 · Pinia 4 |
| **UI 与样式** | Swashbuckle / OpenAPI 3.0.4 | TDesign Vue Next · Tailwind CSS v4 · 纯离线 Iconify 图标集 |
| **数据与缓存** | SqlSugarCore · HybridCache + FusionCache · StackExchange.Redis | openapi-typescript + openapi-fetch · TanStack Vue Query |
| **核心引擎** | Elsa Workflows 3 · Quartz.NET 3 · DotNetCore.CAP 10 · Scriban | `@form-create/tdesign` · LogicFlow + `@logicflow/layout` |
| **协作与存储** | AWSSDK.S3 · SignalR · MailKit · MiniExcel | ECharts 6 · Tiptap 3 · DOMPurify · vue-plugin-hiprint · Cropper.js |
| **安全与校验** | JwtBearer · OpenIdConnect · LDAP · ALTCHA · RateLimiting · Polly v8 | vue-i18n · ALTCHA v2 Worker · cron-parser · cronstrue · `@floating-ui/vue` |

---

## 📂 仓库结构

```text
LuXiu/
├── server/                     # .NET 10 后端解决方案
│   ├── LuXiu.sln
│   ├── src/
│   │   ├── LuXiu.Core/         # 7 个基础业务域 + SqlSugar/缓存/锁/事件/种子底座
│   │   ├── LuXiu.Application/  # 3 个企业业务域（Collaboration / Reporting / Oa）
│   │   └── LuXiu.Web.Entry/    # 宿主启动、鉴权、OpenAPI、SignalR、多环境配置
│   └── tests/LuXiu.Tests/      # xUnit 领域单测与集成测试
├── web/                        # Vue 3 + TypeScript 前端工程
│   ├── scripts/                # OpenAPI 类型生成、三端双语键校验
│   ├── src/
│   │   ├── components/         # 跨模块公共组件与离线图标体系（components/icons/）
│   │   ├── layout/             # 主壳层、顶栏、侧栏、多页签、切企横幅
│   │   └── modules/            # 与后端 1:1 同名的 10 个业务域（内置 pages/components/composables/api/model）
│   └── tests/                  # Vitest 组件与交互测试
├── docs/screenshots/           # 项目实机预览截图
├── wiki/                       # 架构、数据模型、接口契约与各模块知识库
├── ops/                        # 部署恢复手册与工程验收对照
└── AGENTS.md                   # 全栈工程红线、分层边界与协作规范
```

---

## 🚀 快速开始

### 环境要求

| 工具 | 推荐版本 | 说明 |
| --- | --- | --- |
| **.NET SDK** | `10.0+` | 编译运行 `server/` 后端工程 |
| **Node.js / pnpm** | Node `24.15+` · pnpm `12.x` | 编译运行 `web/` 前端工程 |
| **数据库 & Redis** | MySQL 8.0+ / SQLite · Redis 6.2+ | 本地零依赖联调可直接使用 SQLite + 内存缓存模式 |

### 1. 启动后端（默认 `http://127.0.0.1:5180`）

**方式 A · Visual Studio 调试（推荐）**
1. 打开 `server/LuXiu.sln`，将 `LuXiu.Web.Entry` 设为启动项目；
2. 在 `server/src/LuXiu.Web.Entry/appsettings.Development.json` 配置本地 MySQL 与 Redis（模板与字段说明见 [server/README.md](server/README.md)）；
3. 按 `F5` 启动，自动完成建表与种子初始化，访问 [Swagger UI](http://127.0.0.1:5180/swagger) 与 [健康检查](http://127.0.0.1:5180/health)。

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

### 2. 启动前端（默认 `http://127.0.0.1:5173`）

```powershell
cd web
pnpm install --frozen-lockfile
pnpm run dev
```

浏览器打开 `http://127.0.0.1:5173/login`，租户框留空即可使用上方配置的宿主超管账号登录系统（开发代理自动转发 `/api`、`/hubs/realtime` 与 `/health` 到 `5180`）。

---

## 📚 文档导航

| 文档 | 内容说明 |
| --- | --- |
| [server/README.md](server/README.md) | 后端完整技术栈、三工程与模块分层规范、多租户与自动同步机制、配置表与发布命令 |
| [web/README.md](web/README.md) | 前端完整技术栈、10 域目录树、OpenAPI 类型生成、双语与离线图标规范、测试与构建命令 |
| [wiki/README.md](wiki/README.md) | 深度架构知识库（[架构总览](wiki/foundation/architecture.md) · [数据与模型](wiki/foundation/backend-and-data.md) · [接口与错误码](wiki/foundation/api-and-errors.md) · [全模块索引](wiki/INDEX.md)） |
| [ops/部署与恢复.md](ops/部署与恢复.md) | 生产环境部署、空库初始化维护、密钥环配对备份与故障恢复 |
| [AGENTS.md](AGENTS.md) | 全栈通用工程红线、前后端 1:1 命名规范、测试门禁与 Git 提交纪律 |
