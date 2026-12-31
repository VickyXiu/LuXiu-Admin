---
title: 前端与 UI 底座：目录结构、路由与 KeepAlive、契约同步、UI 硬规范、离线图标与主题、三端双语、Vitest
module: foundation.frontend-ui
scope: frontend
code_paths:
  - web/package.json
  - web/vite.config.ts
  - web/vitest.config.ts
  - web/public/config/
  - web/src/
updated: 2026-12-31
---

# 前端与 UI 底座：目录结构、路由与 KeepAlive、契约同步、UI 硬规范、离线图标与主题、三端双语、Vitest

`web/` 是 Vue 3、Vite 8 与 TypeScript 6 构建的单页工作台。前端业务模块与服务端十个业务域同名。路由、菜单、页签和权限共用 `canOpenRoute`。TDesign 负责界面组件，Tailwind CSS v4 提供布局工具类，Vue I18n 处理发布资源和本地目录。依赖、版本与命令见[前端工程手册](../../web/README.md)。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 依赖与脚本 | `web/package.json`（pnpm `12.25.1`；`dev`/`test`/`typecheck`/`build`/`preview`/`generate:v1`） |
| 构建与代理 | `web/vite.config.ts`、`web/src/config/apiConfigFiles.ts`、`web/public/config/.env`、`.env.dev`、`.env.test`、`.env.prod` |
| 入口与根组件 | `web/src/main.ts`、`web/src/App.vue` |
| 样式与交互 | `web/src/assets/styles/{palettes,tokens,tailwind}.css`、`web/src/utils/cn.ts`、`web/src/components/{confirmAction,PageOverlays,AdaptiveTable}.ts` |
| 路由与权限 | `web/src/router/index.ts`、`web/src/router/adminRouteRegistry.ts`、`web/src/router/MissingPage.vue`、`web/src/router/tenancyRoutes.ts` |
| 导航与访问指令 | [progress.ts](../../web/src/router/progress.ts)、[access.ts](../../web/src/directives/access.ts)、[pinyin.ts](../../web/src/utils/pinyin.ts) |
| 会话上下文 | `web/src/modules/tenancy/composables/sessionStore.ts`（令牌、身份、菜单、字典、分页、切换租户、登出） |
| API 客户端 | `web/src/utils/apiClient.ts`、`web/src/utils/queryClient.ts`、`web/src/types/v1.generated.ts`、`web/src/types/apiTypes.ts` |
| 工作台布局 | `web/src/layout/AdminLayout.vue`、`useWorkspaceTabs.ts`、`WorkspacePage.vue`、`WorkspaceTabs.vue`、`WorkspaceSidebar.vue`、`DomainRail.vue`、`WorkspacePreferences.vue`、`ScreenLock.vue`、`PageFinder.vue`、`TenantSwitcher.vue`、`navigation.ts`、`contextMenu.ts`、`workspace.css` |
| 通用组件 | `web/src/components/` 下的 `ListPagination.vue`、`PagedRecords.vue`、`PageHeader.vue`、`SchemaForm.vue`、`formRules.ts`、`formGrid.ts`、`DynamicFormDialog.vue`、`nativeField.ts`、`CodeSegments.vue`、`SysDict.vue`、`DictTag.vue`、`TiptapEditor.vue`、`EChart.vue`、`AdaptiveTable.ts`、`TableRightToolbar.vue` |
| 组合式函数 | `web/src/hooks/`（`usePaginatedQuery.ts`、`useLocalPagination.ts`、`useColumnPreferences.ts`、`useTableTools.ts`、`useRecordAction.ts`、`useRequestError.ts`、`useUnsavedForm.ts`、`useContextMenu.ts`、`useOverlayKeys.ts`、`workspaceState.ts`） |
| 主题与动效 | `web/src/appearance/{useAppearance,palette,preferences,motion,labels}.ts`、`web/src/components/AppearanceControls.vue`、`web/src/assets/styles/*.css` |
| 离线图标 | `web/src/components/icons/{offlineIcons,iconRegistry,customIcons}.ts`、`OfflineIcon.vue`、`MenuIconPicker.vue`、`web/scripts/shellIcons.ts`、`web/src/assets/icons/custom/` |
| 多语言 | `web/src/modules/configuration/composables/{messageStore,localeStore,activeLanguagesStore,useContentTranslations}.ts`、`web/src/modules/configuration/model/{localeTexts,englishFallbacks}.ts`、`MultiLangInput.vue`、`web/scripts/check_locale_keys.mjs` |
| 定向测试 | [Vitest 配置](../../web/vitest.config.ts) 和 [测试目录](../../web/tests/) |

## 2. 目录结构与模块划分

```text
web/src/
├── App.vue / main.ts
├── appearance/      主题色（7 套）× 明暗、动效开关、偏好持久化
├── assets/          icons/custom 自定义离线 SVG，styles 公共令牌与布局
├── components/      表格、表单、二维码、视频、编辑器与 icons 离线图标
├── config/          apiConfigFiles.ts（env 文件名与构建期 define）、runtimeLimits.ts（公开元数据与分页上限）
├── directives/      access.ts 注册 v-auth 与 v-role
├── hooks/           查询、分页、列偏好、记录操作、浮层焦点与未保存保护
├── layout/          AdminLayout + 页签/侧栏/顶栏/偏好/锁屏/页面查找/租户切换
├── modules/         tenancy、organization、configuration、file、operations、openapi、devtools、collaboration、reporting、oa
├── router/          路由注册、权限判定、进度条与缺失页
├── types/           v1.generated.ts、businessApi.generated.ts、apiTypes.ts
└── utils/           cn、apiClient、queryClient、displayFormatters、sanitizeHtml、webAddress、pinyin
```

`web/src` 共 314 个文件，含 194 个 `.vue` 和 106 个 `.ts`（合计 300 个），另有 12 个 CSS、1 个 SVG 和 1 份 Markdown。8 份全局样式位于 `assets/styles/`，工作区、路由进度、登录和打印样式分别在 `layout/workspace.css`、`router/progress.css`、`modules/tenancy/styles/login.css`、`modules/reporting/styles/printFrame.css`。

业务域按需设置 `pages/`、`components/`、`composables/`、`api/`、`model/`、`styles/`。页面使用 `*Page.vue`，领域弹窗使用 `*Dialog.vue`，组合逻辑为 `use*.ts` 或 `*Store.ts`。跨域通用能力进入公共层。各域现有子目录见[前端目录树](../../web/README.md#十个业务域)，后端目录见[模块矩阵](../../README.md#-十大业务域)。

## 3. 路由、权限与页签 KeepAlive

### 3.1 路由与守卫（`router/index.ts`）

```mermaid
flowchart TB
  A["createRoutes(pinia)"] --> B["identityPublicRoutes（登录 / 找回 / OAuth 回调等）"]
  A --> C["'/' → AdminLayout.vue + adminRoutes"]
  A --> D["'/:pathMatch(.*)*' → MissingPage（meta.public）"]
  E["beforeEach"] --> F{"meta.public?"}
  F -- 是 --> G{"持有令牌且访问 /login?"}
  G -- 是 --> P["/home"]
  G -- 否 --> Q["放行"]
  F -- 否 --> J{"hasAccessToken()?"}
  J -- 否 --> K["/login?next=原完整路径"]
  J -- 是 --> L["session.current ?? session.refresh()"]
  L -- 无用户或刷新异常 --> K
  L -- 有用户 --> M{"须改密且目标不是 /account?"}
  M -- 是 --> N["/account"]
  M -- 否 --> O{"canOpenRoute(meta, session.allowed)"}
  O -- 否 --> P
  O -- 是 --> Q
```

未匹配地址由公开的 `MissingPage.vue` 处理，不再转换为其他路由。收到 `luxiu:expired` 时清空会话，仅当前页面为受保护路由时跳转登录页并保留 `next`。

[路由进度](../../web/src/router/progress.ts)接入 nprogress。`beforeEach` 启动无旋转图标的顶部进度条，`afterEach` 和 `onError` 负责结束。重定向按来源匹配，交叠跳转的旧回调不会提前结束当前进度。

[useSignIn](../../web/src/modules/tenancy/composables/useSignIn.ts) 接收 `SignInResult`。首屏输入账号或邮箱和密码，按策略补交验证凭据。若 `requiresTenantSelection` 为真，[LoginVerification](../../web/src/modules/tenancy/components/LoginVerification.vue) 只显示已验密的工作域名称。若 `requiresTwoFactor` 为真，继续提交六位数字字符串。两种临时凭证只保存在内存中，请求发出时取走。仅在收到完整令牌对、有效用户和一致的工作域时安装正式会话，见[登录接口](api-and-errors.md)。

`sessionStore.ts` 的 `loadContext` 优先使用登录或切换返回的 `user`，缺少时请求 `GET /api/v1/auth/me`。先要求 `userId` 和 `tenantId` 非空、`tenant.id` 与 `tenantId` 一致。`install` 在指定了目标时复核返回的工作域，失败时清理本次会话。`clear` 清空身份、菜单与字典。见[当前身份测试](../../web/tests/currentIdentity.test.ts)。

| 判定 | 用途 |
| --- | --- |
| `isSystem` | 当前 `tenantId === "0"` 才是宿主域。未绑定域名时登录按账号目录识别归属，不从页面是否选择企业推断身份 |
| `isSuperAdmin` | 按 `session.current.isSuperAdmin` 判定身份。超管切企依然有管理权限，`POST /api/v1/auth/change-tenant` 传目标 ID，返回宿主传 `"0"` |
| `actingTenant` | 代管上下文取自身份响应。超管代管时 [TenantSwitcher.vue](../../web/src/layout/TenantSwitcher.vue) 在顶栏下方常驻显示操作者、完整企业名、审计提示及返回入口，宽度不超过 640px 时按钮另起一行 |
| `inOriginTenant` | 已登录且 `originTenantId === tenantId` 时为真。用于本人语言偏好、个人绑定、TOTP 管理和从本账号发起 OA 申请。代管时返回原工作域后再管理动态口令 |
| `mustChangePassword` | 路由强制进入 `/account`，暂不加载菜单和字典。`ProfilePage.vue` 用 `saving` 防重入，`changePassword` 成功后安装新票据并转到 `/home`，失败且身份已失效时回到 `/login` |

[全局指令](../../web/src/directives/access.ts)中，`v-auth` 调用 `session.allowed` 检查权限码（如 `user.view`），`v-role` 调用 `session.hasRole` 检查内置身份 `SuperAdmin`、`TenantAdmin`、`User` 或会话明确提供的 `roleCodes`。数组默认任一满足，`.all` 要求全部满足，空数组拒绝。每个指令独立维护显示标记，不能取代后端鉴权。

[TotpSettings](../../web/src/modules/tenancy/components/TotpSettings.vue)读取本人状态，通过 [TotpSetupKey](../../web/src/modules/tenancy/components/TotpSetupKey.vue) 在本地生成验证器二维码或显示手工密钥。五分钟内提交当前密码及六位动态口令启用，关闭同样需要两项。弹窗关闭或离开时清除临时材料。

菜单、快速跳转、路由守卫和页签共用 `canOpenRoute(meta, allowed)`。`permission` 必须通过，声明了 `anyPermission` 时还须满足其中至少一项。`sessionStore.ts` 的 `inPermissionDomain` 阻止非超管使用 `system.*` 与 `menus.manage`，因此 `/tenants`、`/tenant-packages`、`/menus` 只向获权超管开放。菜单数据的 `superAdminOnly` 由后端过滤。

[adminRouteRegistry.ts](../../web/src/router/adminRouteRegistry.ts) 统一声明管理路由及页面复用关系。\n
- 路由 `meta` 支持 `public`、`title/titleKey`、`group/groupKey`、`permission`、`anyPermission`、`menuCode`、`intentQuery`、`navigationIcon`；
- 统一目录页 `DirectoryPage.vue` 通过 `props.resource` 复用于 `tenants`、`tenant-packages`、`menus`、`orgs`、`positions`、`roles`、`users`；`SettingsPage.vue` 复用于 `languages`、`lang-texts`、`parameters`、`storage-configs`、`files`；`DefinitionPage.vue` 复用于 `report-datasets`、`reports`、`print-templates`；`ApprovalCenterPage.vue` 复用于 `oa/instances` 与 `oa/tasks`；
- OA 路由：`oa/start`（`oa.start`）、`oa/instances`（`oa.instance.view` / `oa.cc.view` / `oa.monitor` 任一）、`oa/tasks`（`oa.task.view` / `oa.cc.view` / `oa.delegate.manage` 任一）、`oa/definitions`（`oa.definition.view`）。
- `/ops-schema`（`ops.view`）与 `/open-api/settings`（`settings.manage`）为二级入口。前者从 `RuntimeOverviewPage.vue` 进入，`SchemaBrowserPage.vue` 用 `FacetNavigation` 搜索 `GET /api/v1/operations/schema/tables` 的结果。桌面保留左栏，宽度不超过 1030px 时改用选择弹窗，列说明完整换行。后者从参数页或开放应用页进入。

### 3.2 页签与 KeepAlive（`layout/useWorkspaceTabs.ts` + `AdminLayout.vue`）

| 机制 | 实现 |
| --- | --- |
| 页签集合 | `useWorkspaceTabs(find, pinned)`；`/home` 与 `menu.affixTab === true` 的页面固定常驻 |
| 缓存判定 | `cachePage(tab) = tab.menu?.keepAlive === true`（后端 `sys_menu.keep_alive`），仅命中时用 `<KeepAlive>` 包裹 |
| 页面隔离 | `WorkspacePage.vue` 通过 `provide(routeLocationKey, tab.route)` 与 `provide(pageStateKey, tab.state)` 绑定本记录路由与页面状态，失活页面不会读到别的页参数 |
| 切页与关闭 | 切页保留 KeepAlive 草稿，关闭、刷新及同页新意图检查 `tabDirty` 和 `tabPending` |
| 操作与页签保护 | 41 个 Vue 组件使用 [useRecordAction](../../web/src/hooks/useRecordAction.ts)。`perform` 运行期间 `busy` 防重入并交给 `usePageGuard` 保护页签，结束后释放。`confirmUpdate` 在确认和请求返回后比对会话代次。整条更新前 `readStatusDetail` 复核代次与记录标识 |
| 最大化 | `maximized` 隐藏页头、页签与待办条，仅保留内容区 |
| 布局模式 | `layout/useWorkspaceOptions.ts`：`layoutMode`（默认 `split`、`classic`、`top`）、`tabStyle`（`CARD`/`CHROME`/`PLAIN`）、`contentWidth`（`FLUID`/`FIXED`）、`tableDensity`（`COMPACT`/`DEFAULT`/`RELAXED`，由 `App.vue` 写入根节点 `data-density`，密度令牌见第 6 节）、`darkSidebar`、`sidebarCollapsed`、`tableStripe`；动效项 `pageTransition`（`fade-slide`/`fade`/`fade-up`/`fade-scale`/`slide-left`/`none`）、`dialogTransition`、`themeTransition`；按 `localStorage['luxiu:workspace:[userId,tenantId]']` 恢复，跨标签页通过 `storage` 事件同步 |

[WorkspaceSidebar](../../web/src/layout/WorkspaceSidebar.vue) 通过 TDesign Menu 与抽屉切换宽窄屏。[MenuTree](../../web/src/layout/MenuTree.vue) 和 [TopMenuItems](../../web/src/layout/TopMenuItems.vue) 复用 MenuItem、Submenu，顶部导航使用 HeadMenu。组织等分组筛选由 [FacetNavigation](../../web/src/components/FacetNavigation.vue) 组合 Tree 和选择弹窗。菜单、页签、树共用可读名称与键盘焦点规则。

[拼音检索](../../web/src/utils/pinyin.ts)使用 pinyin-pro，先做原文匹配，含汉字的标签再匹配全拼、首字母或混合输入。`FacetNavigation` 为本地技术树扩展检索关键字，包括结构浏览的列注释和接口分组中的摘要。远程检索沿用接口结果。接口表自身的输入框按路径、方法、摘要和权限文本过滤。

页签上下文菜单用 [useContextMenu](../../web/src/hooks/useContextMenu.ts) 接入 Floating UI 的自动更新、偏移、翻转与边缘收缩，VueUse 处理长按、外部点击和快捷键。表格行操作使用 TDesign Dropdown 和 Tooltip，两类浮层入口分开维护。

## 4. OpenAPI 契约同步

```mermaid
flowchart LR
  S["后端 /swagger/v1/swagger.json<br/>（或 LUXIU_OPENAPI_OUTPUT 导出）"] --> G["pnpm run generate:v1 &lt;openapi.json&gt; [--check]"]
  G --> T["web/src/types/v1.generated.ts<br/>（文件头含 SHA-256）"]
  T --> C["utils/apiClient.ts<br/>createClient&lt;paths&gt; + 中间件"]
  C --> M["业务模块：request() / client.GET/POST"]
```

| 事实 | 说明 |
| --- | --- |
| 类型化客户端 | `openapi-fetch` + `paths` 类型；`long` 主键在契约中为字符串（`pattern ^[0-9]+$`） |
| 生成契约 | `v1.generated.ts` 由 OpenAPI 3.0.4 生成。370 条路径、482 个方法与路径组合，与控制器集合逐项一致。`GET /api/v1/report-datasets/source-options` 的 `data` 与 `GET /api/v1/reports/options` 的 `data.sources` 均为 `ReportSourceOption[]` |
| 选项接口 | `GET /api/v1/lang-texts/error-options` 返回 `TranslationErrorOption[]`，`GET /api/v1/oa/definitions/dictionary-options` 返回 `OaDictionaryOption[]`，`GET /api/v1/print-templates/{id}/record-options` 返回 `PrintRecordOption` 分页。三者均用 `value` 作请求值、`label` 作可读名称 |
| 报表类型 | `ReportSourceOption.fields` 使用 `ReportField[]`，`DatasetOption.filters` 使用 `ReportFilter[]`，仅筛选候选 `ReportFilter.options` 使用 `ReportFilterOption[]`。`DefinitionPage.vue`、`ReportCriteria.vue`、`ReportDesigner.vue`、`ReportResults.vue` 和 `reportPlan.ts` 直接引用生成的报表类型 |
| 通知与开放接口类型 | `notificationRules.ts` 将 `Rule` 定义为 `V1.NotificationRuleView`。`AppKeys.vue` 使用 `ApplicationKey.keyLabel`，`CallTimeline.vue` 使用 `OpenCallItem` 的 `resourceType` 和 `resourceName`。到期投递历史读取 `ExpiryDelivery.tenantName`，不可用时显示 `—` |
| 运行配置 | `loadApiConfiguration()` 读取 `public/config/.env` + 当前模式文件（`dev`/`test`/`prod`），校验 `PAGE_DEFAULT_SIZE ∈ PAGE_SIZE_OPTIONS ≤ PAGE_MAX_SIZE`；`API_BASE_URL=/api` 表示同源转发 |
| 鉴权与续期 | 请求带 `Accept-Language`，受保护请求注入 Bearer。`settings.issue` 或 `/open-api/` 的非 GET 操作设置 `Idempotency-Key`。401 时合并续期请求（`POST /api/v1/auth/refresh`）并按请求状态重放，续期失败派发 `luxiu:expired` |
| 令牌存储 | `sessionStorage` 键 `luxiu:v1:tokens`；`setAccessToken` 会中止在途请求并重置查询缓存 |
| 错误映射 | `ApiError`（`status` / `body` / `retryAfterSeconds` / `code`），消息按当前语种解析且过滤异常堆栈与网络诊断信息 |
| 一致性校验 | `generate_v1_api.mjs --check` 比对生成结果与仓库文件（换行归一化） |

`v1.generated.ts` 是核对本服务 HTTP 契约的入口。仓库还保留独立类型文件，`runtimeLimits.ts`、`filePreview.ts`、`localization.api.ts` 与 `reports.api.ts` 引用 `businessApi.generated.ts` 中的 `BusinessOperations`。这些类型引用不计入 v1 路径或操作总数。

### 4.1 企业配置恢复

[useOverrides.ts](../../web/src/modules/configuration/composables/useOverrides.ts) 的 `useOverrides` 将 [12 个无请求体的 POST 恢复入口和业务译文 DELETE](./api-and-errors.md) 映射到管理权限，仅在企业工作域启用。普通覆盖需同时满足 `canReset` 和 `isOverridden`。只读枚举与不允许企业覆盖的参数不提供恢复操作。区划核对当前企业归属。界面包按 `canReset` 和草稿 `version` 判断，单键还须在 `overriddenKeys` 中。

`resetRequest` 按资源选取稳定 ID、端点编码、语种编码或通知业务类型。`restore` 在弹出确认后复核会话代次和权限，响应返回时再比对代次，然后按资源刷新列表或编辑表单。区划恢复的返回值是布尔值，成功后重新查询。

[logPresentation.ts](../../web/src/modules/operations/model/logPresentation.ts) 按资源与动作组合翻译配置恢复。重置密码、回收站还原和配置恢复分别展示。参见[企业覆盖回归测试](../../web/tests/tenantOverrides.test.ts)。

## 5. UI/UX 硬规范落地对照（`AGENTS.md` 一）

### 5.1 组件入口与三层语义令牌

`web/pnpm-lock.yaml` 锁定 `tdesign-vue-next` 1.21.1、`tdesign-icons-vue-next` 0.4.12、`tailwindcss` 和 `@tailwindcss/vite` 4.3.5。`vite.config.ts` 注册 `tailwindcss()`。`main.ts` 依次载入 Tailwind、TDesign 基础样式、调色板、基础布局、动效与令牌。`App.vue` 用 `TConfigProvider` 切换组件语言，页面按需导入组件与离线图标。

| 层次 | 来源与职责 |
| --- | --- |
| 基础色 | `web/src/appearance/palette.ts` 和 `web/src/assets/styles/palettes.css` 定义 `--lx-*` 品牌、表面、文字和警示色。`useAppearance.ts` 同步根节点的 `data-theme`、`data-mode` 与 `theme-mode` |
| 语义与组件 | `tokens.css` 将基础色映射到 `--td-brand-color`、`--td-text-color-brand` 等组件变量与 `--panel`、`--ink` 等页面变量，集中控制密度、间距和按钮图文排列 |
| 工具类 | `tailwind.css` 仅导入主题与工具类，通过 `@theme inline` 暴露 `bg-surface`、`text-ink` 等语义类，间距单位为 4px。`cn.ts` 先用 `clsx` 2.1.1 合并条件类，再用 `tailwind-merge` 3.7.3 消解冲突，见 `WorkspaceSidebar.vue` |

`components/confirmAction.ts` 用 `DialogPlugin.confirm` 封装警示确认框，确认与取消按钮使用离线图标。确认后兑现 Promise，关闭时以 `cancel` 拒绝，两条路径都销毁弹窗。新增业务沿用这些公共能力，避免自制基础组件或堆叠页面级覆盖样式。

全局样式集中在 `web/src/assets/styles/`，工作台布局集中在 `web/src/layout/workspace.css`。组件专有样式随组件维护。

### 5.2 交互与布局

| 红线 | 落地实现（实查） |
| --- | --- |
| 严禁手绘业务控件 | 图表 `EChart.vue`（ECharts）、富文本 `TiptapEditor.vue`（Tiptap）、流程画布 `oa/components/FlowCanvas.vue`（LogicFlow，Dagre 自动布局）、打印 `reporting/model/hiprint.ts`（vue-plugin-hiprint）、条码 JsBarcode/bwip-js、签名 `signature_pad`、代码高亮 `highlight.js`、清洗 `dompurify`、拖拽 `vue-draggable-plus`、头像裁剪 `cropperjs`、离线挑战 `altcha` |
| 二维码与视频 | [QrCodeCanvas](../../web/src/components/QrCodeCanvas.vue) 用 qrcode 本地绘制，空值清除旧图。[VideoPlayer](../../web/src/components/VideoPlayer.vue) 按需加载 xgplayer 与样式，媒体和封面只接受同源地址或同源 Blob。停用时暂停，换源或卸载时释放 |
| 字段反馈 | [controls.css](../../web/src/assets/styles/controls.css) 在普通字段之间预留首行提示空间，登录页单独调整间距。提示超长可换行，保留正常文档流并验证首错可见性，见[反馈测试](../../web/tests/formFeedback.test.ts) |
| 业务按钮 | 优先 `<t-button>`，用语义匹配的图标和文字，`tokens.css` 将间距统一为 4px。只有色盘圆点、复合页签、树节点展开等结构无法承载时才使用原生按钮。字重限 `400/500/600/700` |
| 纯离线图标 | 常用图标从 `tdesign-icons-vue-next` 按需导入。`@iconify/vue/offline` 使用 `ri`、`simple-icons`、`tdesign`、`icon-park-outline` 和 `ant-design` 五套独立懒加载资源。`scripts/shellIcons.ts` 在构建期注入 `__SHELL_ICONS__`，自定义 SVG 放在 `web/src/assets/icons/custom/` |
| 数据列表与入口卡片 | 列表主容器填满可用高度，内容区内部滚动，公共 `ListPagination.vue` 贴底。非表格分组入口如 [OA 发起申请](../modules/oa-workflow.md) 展示全部匹配卡片，不加底部分页。离线图标库等超大集合按需分页 |
| 工作区滚动 | 宽度大于 900px 时 `workspace.css` 让 `.workspace-main` 使用 `overflow: auto`。只有打开且要求锁定的页面浮层或可见弹窗遮罩才锁住主栏。关窗后要能滚到超长页面底部 |
| 下拉浮层 | `AdaptiveSelect.ts` 按触发框宽度约束内外两层面板，展开期间通过 `useResizeObserver` 重新测量。左到右布局靠左，右到左布局靠右，视口两侧各留 8px。实测长文案、缩放和筛选栏折叠后仍等宽齐边 |
| 动态列、选项和操作 | [slotEntries.ts](../../web/src/components/slotEntries.ts) 递归展开 Vue `Fragment`，跳过注释，保留节点顺序和作用域插槽。`AdaptiveTable.ts`、`AdaptiveSelect.ts` 与 `RowActions.ts` 复用此逻辑。选项缺名或标签仅重复雪花主键时显示 `—` |
| 参数名与路径 | [CodeSegments.vue](../../web/src/components/CodeSegments.vue) 默认在 `/`、`.`、`_`、`·`、`-` 后及驼峰大小写边界提供换行点，供参数、开放策略和技术树使用。[接口文档](../../web/src/modules/operations/pages/InterfaceDocsPage.vue) 传入 `path-segments`，只在斜杠后插入 `<wbr>`。窄屏完整展示，超长单段仍可折行，复制结果与原路径一致 |
| 业务类名 | 避开 Tailwind 工具类名称。`WorkbenchCharts.vue` 用 `.health-ring`，`CacheCharts.vue` 用 `.cache-ring`，不再用会带来额外描边的 `.ring` |
| 窄屏弹窗表格 | `records.css` 用 `contain: paint` 和 `overflow: hidden` 限制响应式表头绘制范围。`tableActions.ts` 的操作提示和 `RowActions.ts` 的菜单均使用 `fixed` 相对视口定位。打开提示或菜单后将弹窗缩至手机宽度，缩放期间也须检查整页无横向溢出 |
| 默认按钮常显置灰 | `ApprovalCenterPage.vue` 的「批量同意」使用 `:disabled="loading \|\| !picked.length"` 常显；`AuthProvidersPage.vue` 新增按钮 `:disabled="busy"`；不满足条件不使用 `v-if` 隐藏 |
| 子页签分层 | `PageHeader.vue`：`<h1>` → `<slot name="tabs">` → `.heading-actions`；`.page-section-tabs { margin-inline-end: auto }`（`pages.css`）使页签紧跟标题靠左、切换 0px 跳动；子页签私有按钮放 `PagedRecords` 的 `#toolbar-actions`（如监控「统计分析」、待办「批量同意」）；带子页签的页面实查为 `SettingsPage.vue`、`NotificationRulesPage.vue`、`IconLibraryPage.vue`、`oa/pages/ApprovalCenterPage.vue` |
| 24 栅格一致 | 设计画布、预览、OA 发起与详情共用 [formGrid.ts](../../web/src/components/formGrid.ts)，`span` 为 1–24，窄屏折单列。缺省排版不改变保存定义 |
| 动态表单 | [formRules.ts](../../web/src/components/formRules.ts) 将控制类型及约束映射到规则。[SchemaForm](../../web/src/components/SchemaForm.vue) 在独立的 form-create 工厂中注册 TDesign 控件，隔离程序回显、规则重载与真实输入。关联选项、权限与默认值由业务方负责 |
| 审批时间轴正向 | `oa/components/ApprovalProgress.vue` 的 `history` 按 `record.createdAt` **升序**排序（同刻保留接口顺序，时间缺失不推测先后） |
| 禁裸雪花 ID 与内部枚举 | `oa/model/formModel.ts` 的 `validId` 校验字符串主键；展示统一用 `StateTag`、`SysDict`、`OaReadService.Names`（后端补齐操作人/接收人姓名）、`actionLabel`（`operations/model/logPresentation.ts`）与字典标签 |

### 5.3 结构化弹窗记录

`PageOverlays.ts` 的 `PageDialog` 将 TDesign `Dialog` 挂载到 `body`。`controls.css` 限制最大高度为 `min(84dvh, calc(100dvh - 32px))`，标题和底栏不收缩。`AdaptiveTable.ts` 把 `RecordColumn` 转换为 TDesign `Table` 列配置，按弹窗剩余空间计算高度。`records.css` 给紧凑单元格设置上下 4px、左右 8px 内边距，表格内容区独立滚动，`ListPagination` 使用 `sticky` 贴底。窄屏按可用宽度重排同一张表，禁止用多行 `<article>` 堆叠分页记录。

普通弹窗由 `.t-dialog__body` 滚动。宽度大于 840px 时，OA 设计器、打印模板设计器及代码预览的正文不再嵌套外层滚动，画布或内容区各自管理可用空间。窄屏按文档顺序排列，正文统一滚动，避免同一内容出现并排的两条纵向滚动条。

**弹窗首错定位**  [RecordEditor.vue](../../web/src/modules/organization/components/RecordEditor.vue) 新建企业时先按字段顺序校验必填项、邮箱和需解析的字段，随后检查套餐或功能授权。无套餐且未勾选菜单时，聚焦授权提示并阻止提交。`DynamicFormDialog.vue` 与 `NoticeDraft.vue` 同样按表单顺序定位错误。

[revealInvalidField](../../web/src/components/nativeField.ts) 跳过正在离场的错误提示，优先聚焦富文本、可用输入控件或按钮，缺少可用控件时聚焦提示本身。弹窗内仅在字段或提示被裁切时滚动正文。字段过高则优先保留错误文字。`keepErrorVisible` 在提示进入和前一提示离开后复核当前焦点，不重新聚焦、不滚动已完全可见的字段。回归见[目录表单](../../web/tests/unifiedDirectory.test.ts)和[自适应控件](../../web/tests/adaptiveControls.test.ts)。

以下列出 18 个可直接回查的弹窗入口。一个入口可包含多张表或复用于多个业务场景。

| 模块（`web/src/modules/` 下） | 入口与记录 |
| --- | --- |
| `operations` | [`TaskExecutionHistory.vue`](../../web/src/modules/operations/components/TaskExecutionHistory.vue) 执行历史及回放、[`AuditTrace.vue`](../../web/src/modules/operations/components/AuditTrace.vue) 关联日志与任务、[`LogDetail.vue`](../../web/src/modules/operations/components/LogDetail.vue) 字段明细、[`CacheKeys.vue`](../../web/src/modules/operations/components/CacheKeys.vue) 缓存键 |
| `collaboration` | [`HistoryDialog.vue`](../../web/src/modules/collaboration/components/HistoryDialog.vue) 到期投递与锁定历史、[`ReceiptList.vue`](../../web/src/modules/collaboration/components/ReceiptList.vue) 公告回执 |
| `organization` / `tenancy` | [`EmployeeSessions.vue`](../../web/src/modules/organization/components/EmployeeSessions.vue) 终端会话、[`FeatureGrants.vue`](../../web/src/modules/tenancy/components/FeatureGrants.vue) 授权历史、[`RoleMembers.vue`](../../web/src/modules/organization/components/RoleMembers.vue) 角色成员 |
| `oa` | [`Deliveries.vue`](../../web/src/modules/oa/components/Deliveries.vue) 回调投递、[`Versions.vue`](../../web/src/modules/oa/components/Versions.vue) 流程版本、[`BatchApproval.vue`](../../web/src/modules/oa/components/BatchApproval.vue) 批量审批 |
| `openapi` | [`AppKeys.vue`](../../web/src/modules/openapi/components/AppKeys.vue) 应用密钥、[`CallRecordsPage.vue`](../../web/src/modules/openapi/pages/CallRecordsPage.vue) 内的 [`CallTimeline.vue`](../../web/src/modules/openapi/components/CallTimeline.vue) 调用明细 |
| `reporting` | [`PrintSnapshot.vue`](../../web/src/modules/reporting/components/PrintSnapshot.vue) 打印版本、[`PrintRecordPicker.vue`](../../web/src/modules/reporting/components/PrintRecordPicker.vue) 业务记录、[`ReportResults.vue`](../../web/src/modules/reporting/components/ReportResults.vue) 报表结果 |
| `file/components` | [`FileTrash.vue`](../../web/src/modules/file/components/FileTrash.vue) 文件回收站 |

定向验收时在桌面和 390×844 手机视口检查长列表、空态、翻页、筛选、操作菜单和视口切换。表格滚动不应把分页推出弹窗，次级弹窗与缺名记录也须检查按钮裁切、整页横向溢出及内部 ID 泄露。

## 6. 主题、动效与外观

| 能力 | 实现 |
| --- | --- |
| 主题色 | [palette.ts](../../web/src/appearance/palette.ts) 提供 `red`、`amber`、`yellow`、`green`、`celadon`、`sky`、`purple`。强调背景、前景和文字分别取值，悬停与按下可独立指定前景。七套浅色实心主按钮的常态、悬停和按下均为纯白前景 |
| 对比度与反眩光 | 浅色画布 `#f4f7fb`、面板 `#ffffff`。深色画布 `#181818`、面板 `#242424`，按钮按色板指定前景。[semanticColors.test.ts](../../web/tests/semanticColors.test.ts) 分别检查浅色按钮三态纯白、深色实心按钮及链接与选中项的文字对比度，后者阈值为 4.5∶1 |
| 三档密度 | `COMPACT` / `DEFAULT` / `RELAXED` 的 `--td-comp-size-m` 分别为 28 / 32 / 36px，`--gap` 与 `--panel-inset` 分别为 12 / 16 / 20px。默认 `DEFAULT`，挂载到 `body` 的浮层也继承根节点设置 |
| 工作区 | [workspace.css](../../web/src/layout/workspace.css) 桌面顶栏和页签区分别为 56px、48px。三种布局沿用风格 1 的菜单样式。默认双栏的一级域栏 68px、二级菜单 184px，收起后保留域栏。经典单栏随视口调整宽度，顶部通栏横向收纳。900px 及以下改抽屉。[工作台](../modules/home-workspace.md)的双栏办事区在窄屏排成单列 |
| 登录页 | [AccountLoginPage](../../web/src/modules/tenancy/pages/AccountLoginPage.vue) 和 [login.css](../../web/src/modules/tenancy/styles/login.css) 使用水平居中面板，默认浅色纯白，可配置品牌背景。桌面左右分列，顶部留白随视口调整，表单向下自然延展。800px 及以下隐藏插画改为单列。忘记密码只提交账号或邮箱，显示统一提示 |
| 明暗与持久化 | `web/src/appearance/preferences.ts`：`localStorage` 键 `luxiu.login.appearance`，默认 `{ theme: 'red', mode: 'light' }`；`useAppearance.ts` 在根元素写入 `data-theme`、`data-mode`、`theme-mode` 和 `--lx-*` CSS 变量 |
| 图标与 favicon | `useAppearance.ts` 用同一份 `luxiu-logo.svg` 渲染主题色徽标与 favicon（优先 PNG，失败回退 SVG）；`useBrandFavicon` 在品牌图标加载成功后替换 |
| 折叠 | 菜单使用 TDesign 原生子菜单展开。[FilterToolbar](../../web/src/components/FilterToolbar.vue) 与 [PendingBar](../../web/src/modules/collaboration/components/PendingBar.vue) 使用 Vue `Transition` 和 `grid-fold` 样式。展开与收起后复查焦点、常驻按钮及内部滚动 |
| 浮层与弹窗 | `motion.css` 让工作区弹层从锚点缩放淡入，侧向菜单在 RTL 下反转位移。`useWorkspaceOptions.ts` 支持弹窗 `native`、`scale`、`spring`、`none`，默认跟随组件。缩放和弹簧作用于面板，遮罩单独过渡 |
| 控件与分段 | 输入框、开关、表格行和校验提示使用统一的状态过渡。TDesign 填充式单选组用 `.t-radio-group__bg-block` 滑动标出当前选项 |
| 明暗切换 | `web/src/appearance/motion.ts` 的 `transitionTheme` 在主动切换时调用 `document.startViewTransition`。默认 `circle` 从触发按钮中心扩至最远角，也可选择 `fade`。快速切换以最后一次为准。禁用动效、系统要求减少动态效果或浏览器不支持时直接应用主题，见[动效测试](../../web/tests/motion.test.ts) |
| 跨页签同步 | 监听 `storage` 与 `pageshow` 事件同步外观，避免多标签页主题不一致 |

## 7. 三端双语 `i18n` 对齐机制

```mermaid
flowchart TB
  A["server/src/LuXiu.Core/SeedData/InterfaceTexts.json<br/>zh-CN 3221 / en-US 3221"] --> C["后端 OutputLabels / BuiltInLabels / 错误目录"]
  B["web/src/modules/configuration/model/localeTexts.ts<br/>3221 键（中文默认）"] --> D["messageStore.ts t()"]
  B2["web/src/modules/configuration/model/englishFallbacks.ts<br/>3221 键（英文回退）"] --> D
  C --> E["后端接口：菜单/字典/参数/导出/打印标签"]
  D --> F["前端渲染：已发布资源优先，本地目录兜底"]
  G["web/scripts/check_locale_keys.mjs<br/>（typecheck 前置）"] --> B
  G --> B2
```

| 事实 | 说明 |
| --- | --- |
| 三端键集 | 实查逐键比对：`localeTexts.ts` 3221 键 ↔ `InterfaceTexts.json` zh-CN 3221 键；`englishFallbacks.ts` 3221 键 ↔ `InterfaceTexts.json` en-US 3221 键；**零缺失、零多余** |
| 唯一性 | 按大小写敏感的键逐项核对，中英文文本分别与后端对应目录一致，无重复键、空文案或首尾空白 |
| 校验脚本 | `check_locale_keys.mjs` 检查：重复键、键格式（`^\w+(?:[.-]\w+)+$`、长度 ≤160）、首尾空白、空文案、**中英占位符集合一致**，并扫描 `src` 中所有 `t('key')` 与 `titleKey`/`groupKey` 是否都在默认目录中 |
| 运行时 | [messageStore](../../web/src/modules/configuration/composables/messageStore.ts) 使用 Vue I18n 的组合式 API，按完整扁平键查找。英文语种取英文目录，其他语种取中文目录，再覆盖已发布资源。切换或刷新时整份替换覆盖层。不存在的键显示调用方 `fallback` 或键名，命名插值缺参时保留占位符。`localizedLabels` 用 getter 延迟解析 |
| 启动与会话恢复 | `main.ts`、`sessionStore.ts` 调用 `activeLanguagesStore.ts` 导出的 `loadLanguages` 加载 `GET /api/v1/languages/active`。只有个人模式并行读 `GET /api/v1/account/language`。按个人偏好、浏览器语言、默认语种、首个可用语种确定界面语言。此流程使用 `localeStore.ts` 的 `browserLocale`。该文件另有语言资源工具函数，启动与恢复均走 `activeLanguagesStore.ts` |
| 已发布资源 | `activeLanguagesStore.ts` 导出的 `selectLanguage` 先切换语言，有 `publishedVersion` 才取 `GET /api/v1/languages/{code}/bundle`，按请求代次和语言码防止旧响应覆盖。资源不可用时保留本地词库。登录页和工作台共用可用语言列表 |
| 内容译文 | `useContentTranslations.ts` + `MultiLangInput.vue` 维护公告、字典项等业务内容的多语言译文 |

## 8. Vitest 体系

| 项 | 值 |
| --- | --- |
| 配置 | `web/vitest.config.ts` 使用 `jsdom`，收集 `tests/**/*.test.ts`，开启 `restoreMocks` 和 `unstubGlobals`。`css.include` 加载全局样式、`workspace.css` 及 TDesign 表格、按钮、弹窗样式，复用 `shellIcons()` 与 `buildDefines()` |
| 规模 | 58 个 `*.test.ts` 文件，682 处直接 `it(...)` 和 151 处 `it.each(...)`，共 833 处声明。循环及参数化用例展开后另计 |
| 专项验证 | [免选企登录](../../web/tests/signInSteps.test.ts)、[扫码启停](../../web/tests/profileTotp.test.ts)、[工作台能力](../../web/tests/workspaceCapabilities.test.ts)、[在线会话与技术树](../../web/tests/operationsAndTools.test.ts)、[语义配色](../../web/tests/semanticColors.test.ts) |
| 覆盖主题（文件名实查） | 登录页、外部认证、当前身份与租户边界、语言资源、菜单导航与页签切换、工作台偏好与升级、按钮图标、语义配色、动效、分页查询、表格工具、动态表单对话框、表单构建器、OA（动作/审计/画布/流程/表单/页面/二期动作·设计·监控·规则）、打印设计器、报表与设置、区域与模板、富文本、文件预览、实时 Hub、请求错误、运行时元数据、接口配置、协作、图标库、缓存图表与监控、统一目录、字典快捷操作与页签等 |
| 命令 | 默认 `pnpm exec vitest run tests/adaptiveControls.test.ts tests/semanticColors.test.ts` 等定向命令，按改动选文件，仅负责人明确要求全量时运行 `pnpm test`；`pnpm typecheck`（`check_locale_keys.mjs` + `vue-tsc --noEmit`）；`pnpm build`（先 typecheck 再 `vite build`） |

## 9. 常见注意事项与 `AGENTS.md` 红线关联

1. **禁止在 `.vue`/`.ts`/`.css` 中手写业务 `<svg>` 图标**（一.3）：新增图标走离线图标包或 `web/src/assets/icons/custom/`。
2. **禁止前端写死业务选项**（二.1）：下拉数据来自 `/dicts/all`、参数或业务接口；`useSessionStore()` 返回的 `dicts` 保存会话字典。
3. **禁止代码默认值与「自动选第一项」**（二.2）：`initialStatus`/`initialChoice` 无默认项时返回 `undefined`。
4. **契约校验**：接口类型统一来自 `web/src/types/v1.generated.ts`。修改后端契约后导出当前 OpenAPI，重新生成文件并执行 `pnpm run generate:v1 <OpenAPI 文件路径> --check`。
5. **浏览器验证纪律**（三.2）：使用 DevTools 协议新建独立临时标签页，不抢焦点、不动用户原有标签页，验证结束必须关闭并双重核查零残留。
6. **构建产物与配置**：`public/config/.env*` 随静态资源交付；调整 `CONFIG_LOAD_TIMEOUT_MS` 等计时项需重新构建；`vite.config.ts` 在非 prod 模式缺少 `API_PROXY_TARGET` 时直接报错。
