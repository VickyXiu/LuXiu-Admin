# LuXiu 前端工程手册

[项目总览与截图](../README.md) · [后端契约](../wiki/foundation/api-and-errors.md) · [页面与交互](../wiki/foundation/frontend-and-ui.md) · [联调验收](../ops/工程对照与验收.md)

`web/` 是 Vue 3 单页应用。TDesign Vue Next 提供组件与交互，Tailwind CSS v4 负责布局和间距，TypeScript 从后端 OpenAPI 读取接口类型。应用按十个业务域组织。跨域表格、表单、图标、工作台壳层和请求工具放在公共层。

## 安装与本地开发

建议使用 Node.js 24.15+ 的 24.x 或 26.x 与 `pnpm@12.25.1`。以下命令从 `web/` 目录执行。首次安装需要本机缓存或可达的软件源。可先按[零表启动](../README.md#-快速开始)准备后端。

```powershell
pnpm install --frozen-lockfile
if ($LASTEXITCODE -ne 0) { throw '依赖安装失败' }
pnpm run dev
```

| 场景 | 命令 | 文件与入口 |
| --- | --- | --- |
| 开发 | `pnpm run dev` | [.env.dev](public/config/.env.dev) · [登录页](http://127.0.0.1:5173/login) · 代理到 `5180` |
| 测试联调 | `pnpm run dev --mode test` | [.env.test](public/config/.env.test) · `5174` 代理到 `8180` |
| 生产构建 | `pnpm run build` | [.env.prod](public/config/.env.prod) · 类型检查后运行 Vite，独立产物目录见下文 |

[Vite](vite.config.ts) 先读 [公共配置](public/config/.env)，再按模式合并。`API_PROXY_TARGET` 只供本地代理，`API_BASE_URL` 是浏览器请求基址。开发代理覆盖 `/api`、`/health/live`、`/health/ready` 与 `/hubs/realtime`，保留入口 Host。静态部署需另配反向代理和前端路由回退。所有 `public/config` 文件均可被浏览器读取，禁止写入凭据。

## 依赖与版本

下表涵盖 [package.json](package.json) 的 49 个运行依赖和 13 个开发依赖。范围声明按 [pnpm-lock.yaml](pnpm-lock.yaml) 的应用导入项解析，列出实际锁定版本。依赖升级须同时核验清单、锁文件、离线资源和业务调用方。

| 能力 | 包与锁定版本 |
| --- | --- |
| 核心与路由 | `vue` 3.5.48、`vue-router` 5.7.6、`pinia` 4.1.1 |
| 样式与组件 | `tdesign-vue-next` 1.21.1、`tdesign-icons-vue-next` 0.4.12、`tailwindcss` 4.3.5、`@tailwindcss/vite` 4.3.5、`clsx` 2.1.1、`tailwind-merge` 3.7.3 |
| 路由进度与拼音检索 | `nprogress` 0.2.0、`@types/nprogress` 0.2.3、`pinyin-pro` 3.29.5 |
| 离线二维码与视频 | `qrcode` 1.5.4、`@types/qrcode` 1.5.6、`xgplayer` 3.0.27 |
| 组合函数与浮层定位 | `@vueuse/core` 15.1.0、`@floating-ui/vue` 2.0.2 |
| 国际化与时间 | `vue-i18n` 11.7.3、`dayjs` 1.11.23 |
| 表单驱动与拖拽 | `@form-create/tdesign` 3.3.8、`vue-draggable-plus` 0.6.1 |
| 流程图、布局与签名 | `@logicflow/core` 2.2.5、`@logicflow/extension` 2.3.1、`@logicflow/layout` 2.1.5、`@types/dagre` 0.7.54、`signature_pad` 5.1.10 |
| 图标运行时与离线数据 | `@iconify/vue` 5.0.6、`@iconify-json/tdesign` 1.2.20、`@iconify-json/ri` 1.2.10、`@iconify-json/icon-park-outline` 1.2.4、`@iconify-json/ant-design` 1.2.9、`@iconify-json/simple-icons` 1.2.107 |
| 接口契约与实时通信 | `openapi-typescript` 7.13.0、`openapi-fetch` 0.17.0、`@tanstack/vue-query` 5.108.9、`@microsoft/signalr` 10.0.11 |
| 验证码与头像处理 | `altcha` 3.9.2、`cropperjs` 2.3.1 |
| 调度表达式 | `cron-parser` 5.12.1、`cronstrue` 3.71.0 |
| 图表、代码高亮与清洗 | `echarts` 6.1.0、`highlight.js` 11.13.0、`dompurify` 3.5.2 |
| 富文本编辑 | `@tiptap/vue-3` 3.35.3、`@tiptap/starter-kit` 3.35.3、`@tiptap/extension-link` 3.35.3、`@tiptap/extension-placeholder` 3.35.3、`@tiptap/extension-table` 3.35.3、`@tiptap/extension-text-align` 3.35.3、`@tiptap/extension-underline` 3.35.3 |
| 打印、条码和配套控件 | `vue-plugin-hiprint` 0.0.62、`bwip-js` 4.11.4、`jsbarcode` 3.12.3、`jquery` 3.8.0、`@claviska/jquery-minicolors` 2.3.6 |
| 构建与类型检查 | `vite` 8.4.5、`@vitejs/plugin-vue` 6.1.2、`typescript` 6.0.3、`vue-tsc` 3.4.4 |
| 测试环境 | `vitest` 5.1.2、`@vue/test-utils` 2.6.0、`jsdom` 31.3.0 |

## 目录与职责

`src/` 共 314 个文件，含 194 个 Vue 单文件组件、106 个 TypeScript 文件、12 份 CSS、1 份 SVG 和 1 份图标说明。测试及构建脚本单列。

```text
web/
├── public/                  浏览器配置、站点图标及离线图标许可
├── scripts/                 契约生成、语言检查、壳层图标打包
├── src/
│   ├── main.ts              外观、公开配置、语言与路由启动
│   ├── App.vue              TDesign 全局配置、语言与密度
│   ├── appearance/          主题、色板、明暗过渡与偏好
│   ├── assets/
│   │   ├── styles/          语义令牌、布局、列表、控件与动效
│   │   └── icons/custom/    项目自定义 SVG 资源
│   ├── components/          表单、列表、分页、字段、编辑器等复用组件
│   │   └── icons/           离线渲染、图标选择、注册表和分包加载
│   ├── config/              配置文件映射与运行约束
│   ├── directives/          复用会话权限和账号角色判断的全局指令
│   ├── hooks/               查询、表格、页签、焦点及未保存保护
│   ├── layout/              导航、侧栏、页签、锁屏与代管横幅
│   ├── modules/             十个业务域
│   ├── router/              公开认证路由、后台路由注册与守卫
│   ├── types/               生成类型与公共类型
│   └── utils/               API、样式合并、查询客户端与安全清洗
├── tests/                   Vitest 单测、组件测试与辅助代码
├── vite.config.ts           代理与构建
└── vitest.config.ts         测试运行环境
```

### 十个业务域

每个一级目录与[对应后端模块](../README.md#-十大业务域)同名，前端使用小写。下方列出当前存在的子目录。新功能按需增加分层，不建空目录或别名目录。

```text
src/modules/
├── tenancy/          pages/  components/  composables/  api/  model/  styles/
├── organization/     pages/  components/  composables/  api/  model/
├── configuration/    pages/  components/  composables/  api/  model/
├── file/             components/  composables/  api/
├── operations/       pages/  components/  model/
├── openapi/          pages/  components/  api/
├── devtools/         pages/  components/  composables/  model/
├── collaboration/    pages/  components/  composables/  model/
├── reporting/        pages/  components/  api/  model/  styles/
└── oa/               pages/  components/  composables/  model/
```

| 分层 | 放置规则 |
| --- | --- |
| `pages/` | 路由页使用 `*Page.vue`，组织页面状态和业务入口 |
| `components/` | 领域组件与 `*Dialog.vue` 弹窗，由页面或其他领域组件组合 |
| `composables/` | 组合逻辑采用 `use*.ts`，状态模块采用 `*Store.ts` |
| `api/` | 资源调用、类型与请求转换，避免重复封装公共客户端 |
| `model/` | 领域类型、纯函数、字段定义与词库 |
| `styles/` | 仅属于该业务域的样式。公用令牌与布局保留在公共层 |

| 入口 | 主要实现 |
| --- | --- |
| [tenancy](src/modules/tenancy/) | 登录、个人账户、外部绑定与企业授权，`sessionStore.ts` 保存当前身份 |
| [organization](src/modules/organization/) | `DirectoryPage.vue` 复用企业、菜单、组织、岗位、角色与账号目录的列表及编辑能力 |
| [configuration](src/modules/configuration/) | `SettingsPage.vue` 承载参数、语言与多类资源；配置域还负责字典、译文、认证集成、品牌和区划 |
| [file](src/modules/file/) | `/files` 与 `/storage-configs` 复用配置域的设置页。本域提供权限、预览、回收站、文件详情和上传策略 |
| [operations](src/modules/operations/) | 审计与运行日志、任务、监控、缓存、接口文档及结构浏览 |
| [openapi](src/modules/openapi/) | 应用目录、密钥、访问策略、端点授权和调用轨迹 |
| [devtools](src/modules/devtools/) | 代码生成预览、表单构建与图标库 |
| [collaboration](src/modules/collaboration/) | 工作台、待办、消息、通知规则与模板、公告和回执 |
| [reporting](src/modules/reporting/) | `DefinitionPage.vue` 复用数据集、报表和打印模板入口，设计器与打印预览分离 |
| [oa](src/modules/oa/) | 流程设计、发起、申请与审批、环节流转和离岗代理 |

## 从启动到首个业务请求

1. [main.ts](src/main.ts) 初始化外观与浏览器语言，加载公共配置，再安装 Pinia、Vue I18n 和 Vue Query。配置有效时在首个菜单与字典请求前加载语种，失败时仍可使用本地词库。
2. [公开认证路由](src/router/tenancyRoutes.ts) 负责登录、邮箱与回调。[管理路由注册表](src/router/adminRouteRegistry.ts) 声明菜单入口、权限和复用页面。菜单、搜索、页签与导航使用同一可访问性规则。
3. [会话状态](src/modules/tenancy/composables/sessionStore.ts) 区分原身份与当前工作域。超管切企后显示 [TenantSwitcher](src/layout/TenantSwitcher.vue) 横幅，返回宿主也要安装新会话。跨域返回的旧响应不得覆盖新一轮页面状态。
4. [API 客户端](src/utils/apiClient.ts) 处理基址、凭据、刷新与错误。分页查询使用 [usePaginatedQuery](src/hooks/usePaginatedQuery.ts)，读写操作按业务接入 [useRecordAction](src/hooks/useRecordAction.ts) 与页签保护。服务端仍须独立执行权限和数据范围校验。

## 接口与语言资源

### OpenAPI 类型

先按[后端导出步骤](../server/README.md)生成当前 OpenAPI 3.0.4 文件。传入既有 JSON 的完整路径。生成会更新 [v1.generated.ts](src/types/v1.generated.ts)，追加 `--check` 仅比较结果。当前 370 条路径、482 个操作，包含三个健康端点。

```powershell
$spec = (Resolve-Path -ErrorAction Stop -LiteralPath (Read-Host 'OpenAPI JSON 完整路径')).Path
pnpm run generate:v1 $spec
if ($LASTEXITCODE -ne 0) { throw '接口类型生成失败' }
pnpm run generate:v1 $spec --check
if ($LASTEXITCODE -ne 0) { throw '生成类型与输入不一致' }
```

[生成脚本](scripts/generate_v1_api.mjs) 也可从 `OPENAPI_FILE` 读取输入，文件头记录输入摘要。长整型标识以十进制字符串传输，界面显示可读名称。当前接口规模按 `v1.generated.ts` 的路径和方法计算，辅助类型声明不重复计数。开发与测试环境可通过 [Scalar](http://127.0.0.1:5180/scalar) 或 [Swagger UI](http://127.0.0.1:5180/swagger) 查阅同一份契约，示例链接使用开发端口。

[在线用户](src/modules/operations/pages/OperationsPage.vue)及[员工与部门会话](src/modules/organization/components/EmployeeSessions.vue)默认显示 `OnlineUser.ip` 的脱敏登录地址。具备 `audit.ip` 权限时，可在会话详情或员工会话行内确认[查看完整 IP](src/modules/operations/components/SessionIp.vue)。该操作调用 `POST /api/v1/ops/online-users/{sid}/reveal-ip` 并登记审计。明文只在当前查看位置显示，关闭、切换会话或失去权限即清除。

### 双语与企业覆盖

| 资源 | 内容 |
| --- | --- |
| [localeTexts.ts](src/modules/configuration/model/localeTexts.ts) | 中文 3221 键 |
| [englishFallbacks.ts](src/modules/configuration/model/englishFallbacks.ts) | 英文 3221 键 |
| [InterfaceTexts.json](../server/src/LuXiu.Core/SeedData/InterfaceTexts.json) | `zh-CN` 与 `en-US` 各 3221 键，分别与前端逐键逐值一致 |

[activeLanguagesStore](src/modules/configuration/composables/activeLanguagesStore.ts) 获取可用语种，个人模式另读账号偏好。选中语种有发布版本时才请求词条包。[localeStore](src/modules/configuration/composables/localeStore.ts) 安装语言、方向与本地偏好。[messageStore](src/modules/configuration/composables/messageStore.ts) 通过 Vue I18n 解析扁平键和命名插值。

英文界面使用本地英文目录，其他语种以中文目录为底，再叠加当前发布包。切换工作域时整份替换覆盖层，过期请求不能写回。`fallbackKeys` 标识服务端回退的键。`overriddenKeys` 用于判断是否可按键恢复，详见[语言与覆盖规则](../wiki/modules/system-config.md)。

新增文案同步三处。`node scripts/check_locale_keys.mjs` 核对前端键集、格式、空白、占位符及静态调用。后端种子逐值比较和动态拼接键另按[验收步骤](../ops/工程对照与验收.md)核对。

## 组件与交互约定

### 布局与登录

在[外观设置](src/layout/WorkspacePreferences.vue)切换工作台布局。选择和折叠状态按浏览器、账号、当前企业分别保存。窄屏统一使用抽屉，代管状态始终保留目标企业和返回系统管理入口。

三种布局统一使用风格 1。菜单行采用 16px 图标和柔和的中性色，当前页以浅主题色胶囊和加粗的主题色文字标识。折叠浮层、顶部下拉与手机抽屉沿用相同的状态样式。深色侧栏在浅色模式下单独应用深色表面与高对比文字，折叠菜单浮层同步切换。七套主题在明暗模式下都使用白色的实心主按钮文字、图标和选中页码。卡片、浏览器和简洁页签共享操作区尺寸。定宽内容在主栏内居中，保留列表的独立滚动与贴底分页。

[工作区偏好](src/layout/useWorkspaceOptions.ts) 按账号和企业保存在本机。紧凑、默认、宽松三档密度通过[全局尺寸令牌](src/assets/styles/tokens.css)同步调整正文、导航、页签、卡片、表格、标签、表单与弹窗。条纹只作用于表体数据行，普通表头与固定列表头共用底色。[动效样式](src/assets/styles/motion.css) 对首次打开和缓存切回的可见页面使用相同的入场效果。页面设为无动效时，首次进入和缓存切回工作台都直接显示内容，页内工作流仍可独立切换。弹窗默认居中缩放，可选下移、轻弹簧或关闭。异步表单、详情和设计器用 [PageDialog](src/components/PageOverlays.ts) 的 `preparing` 属性等待首次加载完成，再挂载弹窗。刷新时保留现有面板。明暗切换支持从按钮扩散（480ms）和渐变（260ms）。关闭动效或启用系统减弱动态效果时，页面、弹窗、图表和明暗切换都即时更新。

| 布局 | 本地值 | 桌面导航 |
| --- | --- | --- |
| 双栏分列（默认） | `split` | 68px 一级域栏与 184px 二级菜单。浅色使用云雾灰底，暗色跟随侧栏表面，当前业务域和卡片式活动页签以浅主题底和强调色标识。收起二级栏后，悬停或用方向键可打开浮层。切换相邻域时只显示当前分组，旧浮层立即停止接收点击。点击业务域仍可展开二级栏。 |
| 经典单栏 | `classic` | 左侧完整菜单树，展开时长品牌名可换行，支持折叠为图标栏。 |
| 顶部通栏 | `top` | 横向菜单，空间不足时由 TDesign 收纳溢出项。 |

[工作台首页](src/modules/collaboration/pages/HomePage.vue)按身份问候、核心指标和办事区排列。指标取自 `/workbench/summary`，桌面四列、平板和手机两列。点击待办、待确认公告或异常提醒可切换到对应页签。

| 当前身份 | 核心指标 |
| --- | --- |
| 系统超管 | 企业租户、租户到期跟进（已过期与 7 天内到期合计）、我的待办、异常提醒。未授权或未返回的租户指标不显示。 |
| 企业管理员 | 我的待办、未读、启用账号数与总数及占比、在线会话。没有会话统计时显示待确认公告，有 `ops.view` 权限才能从会话数进入在线用户。 |
| 企业普通员工 | 我的待办、未读、待确认公告、异常提醒。 |

宽屏办事区按 2∶1 分栏，左侧直接展示待办、通知和告警，右侧依次展示常用入口、[近七日定时任务健康度](src/modules/collaboration/components/WorkbenchCharts.vue)、快捷报表和企业套餐。各卡片按权限与数据展示，ECharts 6 无指针环形仪表使用服务端成功率。窄屏办事区先展示工作流，再按顺序展示右栏卡片。

[登录页](src/modules/tenancy/pages/AccountLoginPage.vue)默认使用居中白色面板，支持企业背景图。内容随认证方式和屏幕宽度重排，桌面左侧品牌与右侧登录标题顶端对齐，手机保留品牌与单列表单。右上角提供主题、明暗和语言切换。图形验证码内嵌在输入框右侧，可点击刷新。账号、密码与验证码的必填提示各自预留空间。域名决定品牌和验证策略，首屏无需选择企业。找回密码仅提交账号或邮箱，统一提示不泄露账号归属或投递结果。

- [登录步骤](src/modules/tenancy/composables/useSignIn.ts)依次处理已验密工作区选择、六位动态口令和正式会话。多个工作区符合时只显示名称。LDAP 和 OAuth 登录同样处理动态口令，OAuth 绑定成功只返回个人中心。两类临时凭证只在内存中保存，最多保留 120 秒，请求发出时取走，不自动重试。仅收到完整的访问令牌、刷新令牌和用户资料后安装会话。
- [个人中心 TOTP 双因素认证](src/modules/tenancy/components/TotpSettings.vue)使用 [QrCodeCanvas](src/components/QrCodeCanvas.vue) 本地绘制二维码，可手动复制密钥。请在五分钟内输入当前密码和六位动态口令。启用时若密码已通过而口令校验失败，需要重新扫码。关闭弹窗或离开页面即清除绑定信息。代管时须先返回本人工作区。

[七套色板](src/appearance/palette.ts)共用[明暗表面](src/assets/styles/palettes.css)。浅色实心主按钮在常态、悬停、按下时均为纯白前景。深色使用低眩光画布与面板，按钮前景按各色板独立配置。链接、选中项和深色实心按钮的对比度断言见[色彩测试](tests/semanticColors.test.ts)。

### 导航、表格与浮层

- [路由进度](src/router/progress.ts)使用主题色顶栏。完成、重定向、取消和加载错误均收尾，交叠跳转只由当前导航结束进度。
- [全局指令](src/directives/access.ts)中，`v-auth="'user.view'"` 复用会话的 `allowed`，`v-role="'SuperAdmin'"` 复用 `hasRole`。数组默认满足任意一个，`.all` 要求全部满足，空集合拒绝。内置身份按会话判定 `SuperAdmin`、`TenantAdmin`、`User`，自定义角色仅接受会话明确提供的 `roleCodes`。指令控制展示，服务端仍须校验权限。
- [拼音匹配](src/utils/pinyin.ts)支持原文、全拼、首字母和混合输入。分类树本地检索可输入 `yh` 或 `yonghu` 查找“用户”，远程检索直接使用接口结果。接口分组同时检索接口摘要，结构浏览同时检索列说明，技术名称保持原样。
- 结构浏览沿用运维监控的可见导航路径，切换页签后保留所属业务域。接口文档在手机上只滚动表格内容，分组、搜索和分页常显。长请求路径由 [CodeSegments](src/components/CodeSegments.vue) 优先在斜杠后换行，复制时保留完整原文。

- [MenuTree](src/layout/MenuTree.vue) 与 [TopMenuItems](src/layout/TopMenuItems.vue) 使用 TDesign 菜单项和子菜单。[FacetNavigation](src/components/FacetNavigation.vue) 使用 Tree，窄屏改用选择弹窗。权限过滤和页签激活归壳层，树展开状态与页面筛选分开维护。
- [BooleanTag](src/components/BooleanTag.vue) 统一显示表格中的“是／否”轻标签，空值显示“—”。字典项的归属与只读标记分列展示。常规标签统一使用 TDesign `variant="light-outline"`，继承三档密度，灰色只表示否定、禁用或弱化状态。目录、页面、按钮、报表和外链依次使用独立的暖橙、蓝、青绿、紫和天蓝[语义色](src/assets/styles/palettes.css)，授权树的操作胶囊和行级全选与按钮标签同色。
- [RowActions](src/components/RowActions.ts) 组合 Button、Dropdown 和 Tooltip。上下文菜单由 [useContextMenu](src/hooks/useContextMenu.ts) 结合 Floating UI 定位。下拉框浮层与控件等宽对齐，要验证缩放、边界翻转和长选项。
- [AdaptiveTable](src/components/AdaptiveTable.ts) 的表格模式支持拖动表头分界线调整列宽。勾选列不参与拖拽，固定操作列的最小宽度由页面声明。刷新数据保留已调列宽，容器宽度变化后重新自适应。菜单授权树在双列时也支持拖拽，手机卡片和上下堆叠的授权树自动关闭拖拽。
- 列表用 [ListPagination](src/components/ListPagination.vue)，占满剩余高度，表格内部滚动，分页贴底。无数据时统一使用 [TableEmpty](src/components/TableEmpty.vue)。历史和明细弹窗使用限高的紧凑 TDesign 表格。固定数据列位于表头下方，弹窗粘性页签与分页位于表头上方。分组卡片入口可直接展示全部匹配结果。关闭弹窗后恢复工作区滚动。
- 业务按钮采用 `<t-button>`，语义图标与文字相隔 4px。未满足条件的默认按钮常显禁用。标题右侧紧跟子页签，公共操作在页头右侧，专属操作在对应工具栏右侧。核对 390 × 844 与桌面视口，按钮不裁切、整页不横向滚动。

### 表单和流程

[formRules.ts](src/components/formRules.ts) 把允许的字段映射为 form-create 规则。[SchemaForm](src/components/SchemaForm.vue) 使用 `@form-create/tdesign` 的独立工厂注册组件。业务层负责可选范围、权限、条件联动和提交。只允许字典显式默认项或系统参数提供业务初值，不自动选择首项。校验失败用 [nativeField](src/components/nativeField.ts) 揭示首个错误并聚焦。

[表单样式](src/assets/styles/controls.css) 将 24px 字段间距留给一行提示，登录页使用 22px。TDesign 表单和 SchemaForm 共用同一规则。手工网格字段用 `.form-grid > [data-field]`，独立字段用 `.feedback-field`，将 `role="alert"` 提示直接放在控件后面。长提示保留正常文档流，按内容换行。

[设计器](src/modules/devtools/pages/FormBuilderPage.vue) 与[流程字段](src/modules/oa/components/ApprovalFields.vue) 共用 [24 栅格](src/components/formGrid.ts) 的 `span` 规则。设计、预览、发起与详情保持一致，手机折单列，视觉补位不回写定义。[FlowCanvas](src/modules/oa/components/FlowCanvas.vue) 负责 LogicFlow 交互，[graph.ts](src/modules/oa/model/graph.ts) 调用 Dagre 排列节点。审批记录按时间正序展示。

### 内网资源与交互安全

- [QrCodeCanvas](src/components/QrCodeCanvas.vue) 和 [VideoPlayer](src/components/VideoPlayer.vue) 已注册成全局异步组件。通过 `<QrCodeCanvas :value="content" :size="224" label="二维码" />` 在本地绘制，也可调用 [renderQrDataUrl](src/components/qrCode.ts) 获取 PNG 数据地址。清空 `value` 时清除旧图。
- 使用 `<VideoPlayer :src="url" :poster="cover" />` 播放同源媒体或同源 Blob。播放器代码和样式在首次使用时加载，页面停用时暂停，换源和卸载时释放实例。媒体及封面应由调用方按权限提供。

- [OfflineIcon](src/components/icons/OfflineIcon.vue) 和 [offlineIcons.ts](src/components/icons/offlineIcons.ts) 使用本地图标集与离线渲染器。图标库按需加载，壳层常用资源由 [shellIcons.ts](scripts/shellIcons.ts) 打包。自定义资源放在 [custom](src/assets/icons/custom/)，发布时保留[图标许可](public/offline-icon-licenses.txt)。业务图标不依赖远端服务，不在组件中手绘。
- [ALTCHA 弹窗](src/modules/tenancy/components/AltchaVerificationDialog.vue) 从同源构建产物创建 PBKDF2 Worker。头像在 [ProfileAvatar](src/modules/tenancy/components/ProfileAvatar.vue) 中用 Cropper.js 裁成 384 × 384 再上传。离线部署需一并发布异步块与 Worker。外部身份源、地图同步或外部验证码等可选集成按现场网络单独启用。
- [tokens.css](src/assets/styles/tokens.css) 和 [tailwind.css](src/assets/styles/tailwind.css) 统一主题与工具类。按 4px 栅格、400/500/600/700 字重设计，业务类名避开工具类。动效适配减弱动画偏好。关联对象缺名用 `—`，禁止回退数字 ID、枚举码或秘密值。

## 定向验收与构建

以下命令在 `web/` 执行。按实际范围选择[测试文件](tests/)。当前 58 个 `*.test.ts` 文件含 682 处 `it` 与 151 处 `it.each` 声明，共 833 处。参数化展开后的执行数由 Vitest 报告给出。

```powershell
# 语言检查和 TypeScript 类型检查
pnpm run typecheck
if ($LASTEXITCODE -ne 0) { throw '类型检查失败' }

# 验证登录、动态口令与会话查看
pnpm exec vitest run tests/signInSteps.test.ts tests/profileTotp.test.ts tests/operationsAndTools.test.ts
if ($LASTEXITCODE -ne 0) { throw '定向测试失败' }

# 使用独立的空目录构建生产站点
$site = (Resolve-Path -ErrorAction Stop -LiteralPath (Read-Host '站点构建输出目录')).Path
pnpm exec vite build --outDir $site
```

`typecheck` 依次执行语言检查和 `vue-tsc --noEmit`。构建输出目录须独立可写。发布前核对配置、异步资源、图标许可与代理路径。实机联调复用运行中的前后端与开发库，保留实际写入的业务和审计记录。按[定向验收流程](../ops/工程对照与验收.md)检查主页面、二级弹窗、失败与空态、双语及双端视口。只有负责人明确要求时才跑全量。完整约束见 [AGENTS.md](../AGENTS.md)。
