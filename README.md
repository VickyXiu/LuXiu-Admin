# LuXiu 企业管理平台

LuXiu 是一套面向企业内网和私有化部署的多租户管理系统。运营团队在宿主工作域管理企业、套餐和全局配置。企业管理员在各自的工作域内组织人员、分配权限、发布公告、办理审批并分析业务数据。

同一套应用可以同时服务共享库和独立库企业。以通知规则为例，运营团队维护五类全局规则，企业只需改动自己的投递时段或渠道。恢复默认后，企业立即继承当前全局规则，宿主的 Webhook 地址与开关始终不会带入企业。

[快速上手](#本地快速上手) · [界面预览](#实机界面) · [业务模块](#十个业务域) · [后端手册](server/README.md) · [前端手册](web/README.md) · [知识库](wiki/README.md)

## 系统架构

- **身份与隔离**　宿主超管的账号类型为 `999`，宿主域为 `0`。企业表只存真实企业。普通企业用户可访问的菜单取角色菜单与企业授权的交集。超管切企时保留管理员权限，横幅标识目标企业，审计同时记录原操作人与目标工作域。
- **结构与初始化**　启动时反射发现 SqlSugar 实体、列和索引，核对 MySQL 物理列注释。种子按声明顺序同步。授权写入时只处理差异，结构一致时再次启动不执行 DDL。
- **企业开户**　全局菜单和内置配置由主库统一维护。企业建立根组织、管理员和本地存储，直接读取基线，变更时才保存增量。十类配置支持按业务范围恢复，字典、参数和译文使用全局与企业两层修订号。
- **内网运行**　页面、组件、图标、词库和 ALTCHA 挑战可在内网完成加载与验证。部署包无需从公网 CDN 下载资源。高德同步、外部身份源、Turnstile、邮件、回调和对象存储按需启用，启用前确认目标服务在部署网络内可达。

```mermaid
flowchart TB
  UI["Vue 3 · TypeScript · TDesign · Tailwind CSS v4<br/>10 个前端业务域"]
  ENTRY["LuXiu.Web.Entry<br/>HTTP · 签名网关 · JWT · SignalR · OpenAPI"]
  APP["LuXiu.Application<br/>Collaboration · Reporting · Oa"]
  CORE["LuXiu.Core<br/>Tenancy · Organization · Configuration · File<br/>Operations · OpenApi · Devtools"]
  SQL["SqlSugar<br/>共享主库与独立企业库"]
  CACHE["FusionCache · HybridCache<br/>Redis · DistributedLock.Redis"]
  JOB["Quartz.NET<br/>计划与即时作业"]
  MSG["DotNetCore.CAP<br/>事务消息与订阅"]
  FLOW["Elsa Workflows 3<br/>流程图与书签"]
  OBJ["文件卷或 S3 兼容对象存储<br/>AWSSDK.S3"]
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

图中连线表示运行时调用。工程引用沿 `LuXiu.Web.Entry → LuXiu.Application → LuXiu.Core` 单向传递。每个模块内部由控制器进入服务，服务调用领域规则并读写本模块实体。详见[架构与请求链路](wiki/foundation/architecture.md)。

## 实机界面

以下截图来自同一套桌面工作台，原图分辨率为 1920 × 911。点击图片可查看细节。

### 统一登录与工作台

![统一登录页，包含账号、密码和图形验证码](docs/screenshots/login.jpg)

**登录**　绑定域名自动锁定企业。统一入口可选择企业，留空进入宿主。

![工作台的活跃趋势、用户构成、待办与快捷入口](docs/screenshots/workbench.jpg)

**工作台**　按当前身份展示指标、趋势、待办和常用入口。

### 租户配置与运维

![通知规则列表展示五类业务的状态、渠道、工作时段与编辑操作](docs/screenshots/notification-rules.jpg)

**通知规则**　按业务类型核对生效渠道、工作时段与催办状态。

![定时任务列表展示执行计划、运行状态、下次执行与手动操作](docs/screenshots/scheduled-tasks.jpg)

**定时任务**　检查触发表达式、下次执行时间、执行结果和历史记录。

![数据库结构浏览页按表名筛选并显示字段类型、可空性与说明](docs/screenshots/schema-browser.jpg)

**结构浏览**　在当前工作域查找映射表、列定义和字段说明。

### 接口与开发工具

![接口文档按分组列出请求方法、路径、摘要和权限](docs/screenshots/interface-docs.jpg)

**接口文档**　从分组或关键词进入接口，核对方法、路径与权限。

![表单构建器的字段画布、属性面板和保存对话框](docs/screenshots/form-builder.jpg)

**表单构建**　组合字段、调整列宽、预览布局并保存表单定义。

## 十个业务域

前端目录使用小写，与后端模块一一对应。点击目录名可直接进入实现。路由可以复用跨资源目录页，接口权限和数据范围由后端独立校验。

| 业务域 | 前端目录 | 后端目录 | 主要能力 |
| --- | --- | --- | --- |
| 租户与身份 | [`tenancy`](web/src/modules/tenancy/) | [`Tenancy`](server/src/LuXiu.Core/Modules/Tenancy/) | 统一登录、企业域名、套餐与授权、账号资料、外部绑定和超管代管 |
| 组织与账号 | [`organization`](web/src/modules/organization/) | [`Organization`](server/src/LuXiu.Core/Modules/Organization/) | 组织树、岗位、角色、数据范围、账号导入、锁定与会话管理 |
| 配置与本地化 | [`configuration`](web/src/modules/configuration/) | [`Configuration`](server/src/LuXiu.Core/Modules/Configuration/) | 全局菜单、字典、参数、行政区划、语种、界面包与业务译文 |
| 文件与存储 | [`file`](web/src/modules/file/) | [`File`](server/src/LuXiu.Core/Modules/File/) | 本地与 S3 兼容存储、上传下载、预览、授权、转交和回收站 |
| 运行与审计 | [`operations`](web/src/modules/operations/) | [`Operations`](server/src/LuXiu.Core/Modules/Operations/) | 任务计划、执行历史、审计、归档、在线用户、缓存、接口与表结构浏览 |
| 开放接入 | [`openapi`](web/src/modules/openapi/) | [`OpenApi`](server/src/LuXiu.Core/Modules/OpenApi/) | 应用、密钥、签名、端点授权、配额、幂等、调用记录与重试 |
| 开发工具 | [`devtools`](web/src/modules/devtools/) | [`Devtools`](server/src/LuXiu.Core/Modules/Devtools/) | 代码预览与下载、表单构建、字段配置、离线图标检索 |
| 工作台与协作 | [`collaboration`](web/src/modules/collaboration/) | [`Collaboration`](server/src/LuXiu.Application/Modules/Collaboration/) | 工作台、待办、公告回执、站内消息、通知规则、模板与投递 |
| 报表与打印 | [`reporting`](web/src/modules/reporting/) | [`Reporting`](server/src/LuXiu.Application/Modules/Reporting/) | 数据集目录、字段与授权、统计报表设计、查询与打印模板 |
| 审批流程 | [`oa`](web/src/modules/oa/) | [`Oa`](server/src/LuXiu.Application/Modules/Oa/) | 流程图与表单、发起申请、审批、代理、超时处理、业务回调与留痕 |

## 本地快速上手

### 1. 准备环境

| 组件 | 本地联调 | 共享部署 |
| --- | --- | --- |
| 后端 | 可构建 `net10.0` 的 .NET SDK 和 ASP.NET Core 10 运行时 | 使用与发布方式匹配的运行时 |
| 前端 | 建议 Node.js 24.15+ 的 24.x 或 26.x，pnpm 12.25.1 | 部署 Vite 构建的静态站点 |
| 数据与消息 | 下例使用 SQLite、进程内缓存和单机消息传输 | 业务数据库、支持 Streams 和 `GETDEL` 的共享 Redis、私有数据目录和统一密钥环 |
| 文件 | 初始使用本地文件目录 | 共享持久卷或配置 S3 兼容对象存储 |

以下两个终端都从仓库根目录开始。首次还原依赖需要可达的 NuGet 和 pnpm 软件源，隔离网段可使用内部镜像。已有部署接入或生产上线请直接阅读[配置说明](server/配置迁移对照.md)与[部署手册](ops/部署与恢复.md)。

### 2. 启动一个独立的本地后端

在新开的 PowerShell 窗口中运行下例。示例用 `Z:\Codex\Builds` 和 `Z:\Codex\Temp` 隔离构建和临时文件，其他环境请先替换为已有、可写的目录。准备一个已有的**空白私有目录**存放本机数据库、文件和密钥环。不要选用共享构建目录或生产数据目录。下例从新构建的输出目录加载公共配置，避免自动带入源工程目录下的个人环境文件。

```powershell
$private = (Resolve-Path -LiteralPath (Read-Host '本机专用空目录的完整路径')).Path
if (Get-ChildItem -LiteralPath $private -Force) { throw '请选择空目录' }
if ($env:ConnectionStrings__Main) { throw '当前进程已设置完整主库连接，请先核对目标' }
$env:TEMP = $env:TMP = $env:TMPDIR = 'Z:\Codex\Temp'
$build = Join-Path 'Z:\Codex\Builds\LuXiu' ("quickstart-" + (Get-Date -Format yyyyMMdd-HHmmss))
$app = Join-Path $build 'app'
dotnet build .\server\src\LuXiu.Web.Entry\LuXiu.Web.Entry.csproj --artifacts-path "$build\artifacts" -o $app
if ($LASTEXITCODE -ne 0) { throw '后端构建失败' }

$env:DOTNET_ENVIRONMENT = $env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5180'
$env:Storage__Directory = $private
$env:DataSource__DbType = '2'
$env:DataSource__Url = 'Data Source=data/main.db'
$env:Redis__InMemory = 'true'
$env:Redis__Namespace = 'luxiu:local'
$env:Database__Initialization__AutoUpgrade = 'true'
$env:Database__Initialization__InitializeTables = 'true'
$env:Database__Initialization__InitializeSeedData = 'true'
$env:Database__Initialization__PreviewOnly = 'false'
$env:Database__Initialization__ExitAfterInitialization = 'false'
$env:Bootstrap__Account = Read-Host '首次宿主账号'
$env:Bootstrap__RealName = Read-Host '超管姓名'
$secret = Read-Host '首次超管口令' -AsSecureString
try {
    $env:Bootstrap__Password = [System.Net.NetworkCredential]::new('', $secret).Password
    dotnet "$app\LuXiu.Web.Entry.dll" --contentRoot $app
} finally {
    Remove-Item Env:Bootstrap__Password -ErrorAction SilentlyContinue
    $secret.Dispose()
}
```

`data/main.db` 会解析到所选私有目录下的 `main.db`。首次启动应生成宿主品牌、根组织和唯一的宿主超管，企业列表为空。重启沿用相同私有目录与环境，执行 `dotnet "$app\LuXiu.Web.Entry.dll" --contentRoot $app` 即可，已有账号不会被初始口令重置。

检查 [就绪探针](http://127.0.0.1:5180/health/ready)，打开 [Swagger UI](http://127.0.0.1:5180/swagger) 或 [OpenAPI JSON](http://127.0.0.1:5180/swagger/v1/swagger.json)。预检模式会在检查后退出，零表库首次启动必须允许建表和写入种子。

### 3. 启动前端

在第二个 PowerShell 窗口执行以下命令。

```powershell
Set-Location .\web
pnpm install --frozen-lockfile
if ($LASTEXITCODE -ne 0) { throw '前端依赖安装失败' }
pnpm run dev
```

打开 [本地登录页](http://127.0.0.1:5173/login)。开发代理将 `/api`、实时通道与存活和就绪探针转发到 `5180`。使用上一步的宿主账号登录，按页面要求完成身份校验。需要企业环境时，可在租户管理中选择共享库或独立库并通过套餐或菜单授权开户。

### 4. 验证工作域

从宿主切入企业，确认顶部代管横幅显示完整企业名。打开通知规则，核对五条规则以及未继承的宿主回调设置。仅在本地隔离环境中修改一条规则并恢复默认，返回宿主后通过审计记录核对操作者和目标域。退出开发时在两个终端分别按 `Ctrl+C`。

## 文档导航

| 想做什么 | 入口 |
| --- | --- |
| 构建服务、理解依赖与多租户隔离 | [后端工程手册](server/README.md) · [配置与生效条件](server/配置迁移对照.md) |
| 开发页面、生成类型、同步语言与离线图标 | [前端工程手册](web/README.md) · [前端基础](wiki/foundation/frontend-and-ui.md) |
| 查找业务规则、权限及源码入口 | [知识库](wiki/README.md) · [索引](wiki/INDEX.md) · [接口契约](wiki/foundation/api-and-errors.md) |
| 初始化、发布、备份、恢复与验收 | [运维目录](ops/) · [部署与恢复](ops/部署与恢复.md) · [工程对照与验收](ops/工程对照与验收.md) |
| 提交改动或设计扩展 | [项目协作规范](AGENTS.md) · [开发与运维](wiki/foundation/dev-and-ops.md) |
