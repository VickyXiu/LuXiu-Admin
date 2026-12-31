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

**LuXiu Admin** 面向需要同时管理多家企业的 SaaS 与私有化部署团队。宿主超管统一维护企业、套餐和公共配置，企业管理员在授权范围内管理组织、员工、角色与业务。共享库和独立库可以并存。新企业沿用全局基线，只保存本企业的差异。

系统采用 .NET 10 与 Vue 3 + TypeScript 前后端分离架构。从员工登录、发起审批到消息回执、报表打印和操作追溯，十个业务域共享统一的身份、权限与接口契约。开发者可在同一套工程中扩展表单、生成业务代码并对接开放接口。

---

## ✨ 核心特性

### 认证与安全
- **免选企业登录** — 输入账号或邮箱和密码，系统按账号目录确定归属。绑定域名限定企业，多个归属通过验证时才提示选择。个人中心可扫码启用 TOTP 双因素认证
- **身份与会话** — JWT Bearer 与刷新令牌轮换、账号锁定、登录审计、OIDC / OAuth2 与 LDAP 绑定。在线用户默认显示脱敏 IP，查看原文须有 `audit.ip` 权限
- **多模式人机校验** — 支持自托管 ALTCHA v2（Proof-of-Work）、动态算术/字符图形验证码及按需启用的 Cloudflare Turnstile
- **多租户权限体系** — 宿主超管（`TenantId = 0`）+ 真实企业租户（共享库/独立库），角色菜单与企业套餐授权实时取交集，支持数据权限范围与超管切企双主体审计
- **开放接口治理** — 应用密钥、签名验签、端点级授权、分布式限流配额（`RateLimiting` + `RedisRateLimiting`）、请求幂等与调用链路追踪

### 系统与框架
- **多数据库与反射自动同步** — SqlSugarCore 支持 MySQL、SQLite、SQL Server、PostgreSQL 与 Oracle。开启初始化写入后，系统持锁比对表、列、索引与 MySQL 注释，结构一致时跳过 DDL
- **零拷贝开户与增量覆盖** — 十类全局配置主库单份维护，企业开户零元数据拷贝，修改仅存增量并支持一键恢复默认，配合 `(globalRev, tenantRev)` 双层缓存修订号自动失效
- **调度与可靠投递** — Quartz.NET 4 触发作业，分布式锁协调多实例执行，DotNetCore.CAP 10 保持业务写入与事件发布的一致性。HybridCache 与 FusionCache 通过 Redis 同步缓存失效
- **契约与双语资源** — OpenAPI 3.0.4 覆盖 370 条路径、482 个操作，前端从同一份契约生成类型。前端中文、英文词库与后端语言种子逐值对齐，每种语言 3,221 键

### 业务能力
- **OA 审批工作流** — 基于 `Elsa Workflows 3` + `LogicFlow / Dagre` 自动布局，支持会签、或签、加减签、退回、转办、抄送、离岗代理、超时 SLA 与签名回调
- **低代码表单与代码生成** — `@form-create/tdesign` 统一设计、预览、发起与详情的 24 栅格布局，Scriban 支持单表、树表、主子表代码预览与下载
- **报表与打印设计** — 数据集目录授权、可视化统计报表查询、`vue-plugin-hiprint` 打印模板设计与快照预览
- **文件与多云存储** — 支持本地私有卷，通过 AWSSDK.S3 接入 S3、MinIO、阿里云 OSS 与腾讯云 COS 兼容端点，提供在线预览、授权转交与回收站
- **实时协作与运维** — SignalR 实时站内消息、公告发布与回执、五类通知规则与双语消息模板、操作/运行日志归档、在线用户、缓存监控、接口文档与数据库结构浏览

### UI / UX
- **三种导航布局** — 默认风格 1 采用云雾浅灰双栏分列，也可切换经典单栏或顶部通栏。7 套浅色色板的实心主按钮使用纯白文字，深色模式采用低眩光表面与独立前景色
- **工作台** — 身份概览和业务指标下方，待办、公告与提醒占据主栏。右栏按权限提供快捷入口、ECharts 6 任务健康度、常用报表和到期或套餐信息，窄屏自动排成单列
- **双端与资源交付** — 桌面和手机按容器宽度重排。图标、ALTCHA Worker 等随应用交付。外部身份源、在线区划同步、Turnstile 等按需配置网络访问

---

## 🎨 界面预览

工作台截图展示 `140d593` 的四行布局和 ECharts 6 方案 A，包含七日登录与操作趋势。当前[工作台](wiki/modules/home-workspace.md)将待办与常用入口并排，保留任务健康度仪表。

### 桌面端（`1920 × 911`）

| 统一登录 · 账号或邮箱 | 工作台 · 风格 1 双栏分列 | 在线用户 · 登录 IP 脱敏 |
| :---: | :---: | :---: |
| ![居中白色登录面板](docs/screenshots/login.png) | ![浅灰双栏工作台与活动趋势](docs/screenshots/workbench.png) | ![在线会话与脱敏登录 IP](docs/screenshots/online-users.png) |
| **接口文档 · 482 个操作** | **Scalar · 交互式 API 文档** | **数据库 · 结构浏览** |
| ![按分组浏览系统接口](docs/screenshots/interface-docs.png) | ![Scalar 查看 OpenAPI 契约](docs/screenshots/scalar-api.png) | ![数据库表与字段详情](docs/screenshots/schema-browser.jpg) |
| **通知规则 · 渠道配置** | **定时任务 · 调度管理** | **表单构建 · 字段配置** |
| ![通知规则与投递渠道](docs/screenshots/notification-rules.jpg) | ![定时任务执行状态](docs/screenshots/scheduled-tasks.jpg) | ![可视化表单构建器](docs/screenshots/form-builder.jpg) |

### 手机端（`390 × 844`）

| 统一登录 | 移动工作台 | 接口文档 |
| :---: | :---: | :---: |
| ![手机端登录](docs/screenshots/mobile-login.png) | ![手机端工作台](docs/screenshots/mobile-workbench.png) | ![手机端接口文档](docs/screenshots/mobile-interface-docs.png) |

---

## 🧩 十大业务域

前后端 **10 ↔ 10 同名对应**。后端模块遵循 `Api → Services → Domain & Entity`，前端模块按需划分 `pages / components / composables / api / model / styles`。

| 业务域 | 前端目录 | 后端目录 | 核心能力 |
| --- | --- | --- | --- |
| **租户与身份** | [`web/src/modules/tenancy`](web/src/modules/tenancy/) | [`Core/Modules/Tenancy`](server/src/LuXiu.Core/Modules/Tenancy/) | 账号自动路由、TOTP、企业开户与套餐授权、域名绑定、超管切企代管、个人中心与外部绑定 |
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

> 后端通过 [Directory.Packages.props](server/Directory.Packages.props) 统一管理版本，前端由 [pnpm-lock.yaml](web/pnpm-lock.yaml) 锁定依赖。完整清单见[后端工程手册](server/README.md)与[前端工程手册](web/README.md)。

### 后端核心依赖（`.NET 10`）

| 技术 | 版本 | 说明 |
| --- | --- | --- |
| [.NET / ASP.NET Core](https://dotnet.microsoft.com/) | `10.0` | 高性能跨平台 Web API 运行时 |
| [SqlSugarCore](https://www.donet5.com/) | `5.1.4.222` | 多数据库 ORM、租户过滤与反射自动同步 |
| [Elsa Workflows](https://v3.elsaworkflows.io/) | `3.11.3` | OA 审批工作流编排与书签持久化引擎 |
| [Quartz.NET](https://www.quartz-scheduler.net/) | `4.11.0` | 定时任务触发与多租户巡检 |
| [DotNetCore.CAP](https://cap.dotnetcore.xyz/) | `10.1.1` | 事务性发件箱事件总线与可靠投递 |
| [FusionCache](https://github.com/ZiggyCreatures/FusionCache) | `2.11.0` | HybridCache 二级缓存与 Redis Backplane 失效 |
| [DistributedLock.Redis](https://github.com/madelson/DistributedLock) | `1.1.1` | Redis 分布式锁与自动续租 |
| [AWSSDK.S3](https://aws.amazon.com/sdk-for-net/) | `4.1.100.3` | 标准 S3 协议多云对象存储（S3 / MinIO / OSS / COS） |
| [Scriban](https://github.com/scriban/scriban) | `7.7.0` | 代码生成器模板渲染引擎 |
| [Swashbuckle.AspNetCore](https://github.com/domaindrivendev/Swashbuckle.AspNetCore) | `11.0.1` | OpenAPI 3.0.4 契约与 Swagger UI |
| Scalar.AspNetCore / Otp.NET | `3.6.0` / `1.4.1` | 交互式接口文档与 TOTP 动态口令 |
| CsvHelper / Mapster / SkiaSharp | `34.1.0` / `10.0.16` / `4.159.0` | CSV 导入、对象映射与图像处理 |
| Microsoft.Extensions.AI / MQTTnet | `11.1.0` / `5.2.0.1603` | 可选模型客户端与消息代理接入，默认关闭 |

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
| [vue-plugin-hiprint](https://github.com/CcSimple/vue-plugin-hiprint) / [Cropper.js](https://fengyuanchen.github.io/cropperjs/) | `0.0.62` / `2.3.1` | 打印模板设计与头像裁剪 |
| nprogress / pinyin-pro | `0.2.0` / `3.29.5` | 导航进度与技术树中文注释拼音检索 |
| qrcode / xgplayer | `1.5.4` / `3.0.27` | 本地生成验证器二维码与视频播放 |

---

## 🔧 环境要求

- **.NET SDK** >= `10.0`
- **Node.js** 建议 24.15+ 的 24.x 或 26.x，项目指定 `pnpm@12.25.1`
- **数据库** 可选 MySQL 8、SQLite、SQL Server、PostgreSQL 或 Oracle。下方开发示例使用 SQLite
- **缓存** 生产使用共享 Redis，开发和测试可用 `Redis__InMemory=true` 在单进程内运行

---

## 🚀 快速开始

### 1. 克隆仓库

```powershell
git clone https://github.com/VickyXiu/LuXiu-Admin.git
Set-Location LuXiu-Admin
```

### 2. 启动后端（默认 `http://127.0.0.1:5180`）

**方式 A · Visual Studio 调试（推荐）**
1. 打开 [server/LuXiu.sln](server/LuXiu.sln)，将 `LuXiu.Web.Entry` 设为启动项目。
2. 参照[后端配置说明](server/配置迁移对照.md)在宿主目录准备 `appsettings.Development.json`，明确指定开发数据库、缓存和首次开户信息。环境文件不入库。
3. 选择 `http` 启动配置，按 `F5`。首次使用空库时开启建表与种子写入，后续可按需关闭。

**方式 B · 命令行速启（SQLite + 进程内缓存）**

在仓库根目录打开独立的 PowerShell 7.1 或更高版本终端。首次本地开发请准备两个不同的可写目录，构建产物与持久数据分开存放。后续启动复用原数据目录。已有开发服务时，联调直接使用该服务与开发库。

```powershell
$build = (Resolve-Path -ErrorAction Stop -LiteralPath (Read-Host '构建产物目录')).Path
$env:Storage__Directory = (Resolve-Path -ErrorAction Stop -LiteralPath (Read-Host '开发数据目录')).Path
$env:DOTNET_ENVIRONMENT = $env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5180'
$env:DataSource__DbType = '2'
$env:ConnectionStrings__Main = 'Data Source=data/main.db'
$env:Redis__InMemory = 'true'
$env:Database__Initialization__AutoUpgrade = 'true'
$env:Database__Initialization__PreviewOnly = 'false'
$env:Database__Initialization__ExitAfterInitialization = 'false'
$env:Database__Initialization__InitializeTables = 'true'
$env:Database__Initialization__InitializeSeedData = 'true'
$env:Bootstrap__Account = Read-Host '初始宿主账号'
$env:Bootstrap__RealName = Read-Host '管理员姓名'
try {
    $env:Bootstrap__Password = Read-Host '初始强密码' -MaskInput
    dotnet run --project server/src/LuXiu.Web.Entry/LuXiu.Web.Entry.csproj --no-launch-profile --artifacts-path $build
} finally {
    Remove-Item Env:Bootstrap__Password -ErrorAction SilentlyContinue
}
```

首次创建宿主时读取初始账号资料。重复启动不会重设现有密码。服务就绪后可打开 [Swagger UI](http://127.0.0.1:5180/swagger) 或 [Scalar](http://127.0.0.1:5180/scalar)，两者共用 [OpenAPI JSON](http://127.0.0.1:5180/swagger/v1/swagger.json)。Scalar 仅在 Development 与 Testing 启用。

### 3. 启动前端（默认 `http://127.0.0.1:5173`）

在仓库根目录另开终端，保留后端进程运行。

```powershell
Set-Location web
pnpm install --frozen-lockfile
pnpm run dev
```

打开[登录页](http://127.0.0.1:5173/login)，使用首次创建的宿主账号登录。开发代理将 `/api`、`/hubs/realtime`、`/health/live` 与 `/health/ready` 转发至 `5180`。新库进入宿主工作台后即可创建企业并授权。

---

## 📁 目录结构

```text
LuXiu/
├── server/                     # .NET 10 后端解决方案
│   ├── LuXiu.sln
│   ├── Directory.Packages.props  # NuGet 中央版本与传递依赖约束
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
2. **前后端契约** — 10 个业务域同名对应，类型由 OpenAPI 3.0.4 生成，接口变动后同步校验前端调用方
3. **主流框架优先** — 优先复用成熟主流开源框架，拒绝重复手写调度、工作流、缓存、锁、动态表单等底层轮子
4. **空库自动就绪** — 所有结构与基线种子均以全新零表空库直接启动可用为唯一基准，无历史迁移包袱

---

## 🌍 浏览器支持

面向支持现代 JavaScript 与 CSS 容器查询的桌面和手机浏览器。发布前按目标环境验证登录、导航、弹窗和表格滚动，尤其关注 390px 宽的窄屏布局。

---

## 📦 构建部署

在仓库根目录执行，选择本次发布专用的空目录，分别输出服务与站点。

```powershell
$out = (Resolve-Path -ErrorAction Stop -LiteralPath (Read-Host '发布输出根目录')).Path
dotnet publish server/src/LuXiu.Web.Entry/LuXiu.Web.Entry.csproj -c Release --artifacts-path "$out/build" -o "$out/service"
if ($LASTEXITCODE -ne 0) { throw '后端发布失败' }
pnpm --dir web run typecheck
if ($LASTEXITCODE -ne 0) { throw '前端类型检查失败' }
pnpm --dir web exec vite build --outDir "$out/site"
```

生产环境配置、空库维护初始化与密钥环备份恢复详见 [部署与恢复手册](ops/部署与恢复.md)。

---

## 📚 文档导航

| 文档 | 说明 |
| --- | --- |
| [server/README.md](server/README.md) | 后端完整技术栈、分层与命名规范、多租户与自动同步、配置与测试指南 |
| [web/README.md](web/README.md) | 前端完整技术栈、10 域目录树、类型生成、双语同步、离线图标与构建指南 |
| [wiki/README.md](wiki/README.md) | 深度架构知识库（[架构总览](wiki/foundation/architecture.md) · [数据底座](wiki/foundation/backend-and-data.md) · [接口契约](wiki/foundation/api-and-errors.md) · [全模块索引](wiki/INDEX.md)） |
| [部署与恢复](ops/部署与恢复.md) | 生产配置、空库初始化、备份与恢复演练 |
| [工程对照与验收](ops/工程对照与验收.md) | 契约、分层和双端联调的定向核验清单 |
| [AGENTS.md](AGENTS.md) | 项目开发红线、前后端 1:1 命名标准、测试门禁与 Git 提交纪律 |
