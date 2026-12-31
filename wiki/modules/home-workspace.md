---
title: 工作台（/home）与全局 UX 增强
module: modules.home-workspace
scope: fullstack
code_paths:
  - server/src/LuXiu.Application/Modules/Collaboration/Api/WorkbenchController.cs
  - server/src/LuXiu.Application/Modules/Collaboration/Services/WorkbenchService.cs
  - server/src/LuXiu.Application/Modules/Collaboration/Services/WorkbenchMetricsService.cs
  - web/src/modules/collaboration/pages/HomePage.vue
  - web/src/modules/collaboration/
  - web/src/layout/
updated: 2026-12-31
---

# 工作台（`/home`）与全局 UX 增强

工作台由后端 `WorkbenchService` 一次聚合「身份、快捷入口、待办分组、告警、近期公告、未读消息、统计、套餐到期、7 日活跃趋势、任务健康度、快捷报表」，前端 `HomePage.vue` 分卡片呈现；全局 UX（页签 KeepAlive、页面查找、锁屏、租户切换、实时待办条、主题与密度）集中在 `web/src/layout/`。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 工作台接口 | `server/src/LuXiu.Application/Modules/Collaboration/Api/WorkbenchController.cs`（`/api/v1/workbench`）、`Api/SignedWorkbenchController.cs`（`GET /api/v1/open/overview`） |
| 聚合逻辑 | `server/src/LuXiu.Application/Modules/Collaboration/Services/WorkbenchService.cs` |
| 趋势与健康度 | `server/src/LuXiu.Application/Modules/Collaboration/Services/WorkbenchMetricsService.cs` |
| 待办模型与跳转 | `server/src/LuXiu.Application/Modules/Collaboration/Dto/WorkbenchDtos.cs`、`Domain/DeliveryRules.cs`、`Services/InboxService.cs` |
| 工作台页面 | `web/src/modules/collaboration/pages/HomePage.vue`（路由 `/home`，`meta.titleKey = workbench.home.title`） |
| 工作台子组件 | `web/src/modules/collaboration/components/{WorkbenchCharts,ShortcutCard,ExpiryCard,PendingBar,InboxLink,NoticeDetail,HistoryDialog}.vue`、`collaboration.ts`、`useActivity.ts`、`useRefresh.ts`、`useRealtimeHub.ts` |
| 全局布局 | `web/src/layout/{AdminLayout,WorkspacePage,WorkspaceTabs,WorkspaceSidebar,WorkspacePreferences,ScreenLock,PageFinder,TenantSwitcher}.vue`、`useWorkspaceTabs.ts`、`useWorkspaceOptions.ts`、`useRecentPages.ts`、`navigation.ts`、`contextMenu.ts`、`useContextMenu.ts`、`workspace.css` |
| 水印与外观 | `web/src/components/{BrandWatermark,AppearanceControls,AccountAvatar,BrandLogo}.vue`、`web/src/appearance/*` |

## 2. 接口与数据结构

| 接口 | 权限 | 返回 |
| --- | --- | --- |
| `GET /api/v1/workbench/summary` | 登录即可（内容按权限裁剪） | `WorkSummary` |
| `GET /api/v1/workbench/pending-summary` | 登录即可 | `PendingSummary`（`total` + 分组计数） |
| `PUT /api/v1/workbench/shortcuts` | 登录即可 | 保存后的快捷入口列表 |
| `GET /api/v1/open/overview` | 开放应用签名 + `system.tenant.overview` | 复用租户概览（**不含**工作台的会话、审计与运维指标） |

`WorkSummary` 组成（`WorkbenchService.Summary` 实查）：

| 字段 | 来源与规则 |
| --- | --- |
| `identity` | 用户 ID、姓名、所属组织名、当前工作域名称和 `isSuperAdmin`。切入企业后该身份标志仍为真，是否处于宿主域看 `tenantId` |
| `shortcuts` | `Shortcuts(language)`：未保存时取前 6 个可用路由菜单（排除 `home`、`account`）；已保存读取 `sys_user_shortcut.menu_codes`；`PUT` 时校验每个编码必须在当前可用菜单内，否则 `SHORTCUT_INVALID` |
| `todos` | `Tasks(details: true)`：公告待办 + OA 待办；`total` 为可办理总数，列表最多 8 条 |
| `totals` | 仅宿主域且具备 `system.tenants.view` 时返回企业到期汇总（`TenantExpiryService.Summary`） |
| `alerts` | 当前用户 `sys_notification` 中 `channel=INBOX`、未业务办结、非静默时段、且（`businessType=SYSTEM_ALERT` 或 `deliveryState=ATTENTION`）的最新 8 条 |
| `recent` | 已发布公告按 `publishedAt` 倒序，取 `notice.home_count`（内置 5）条 |
| `unread` | `NotificationService.Summary()` 站内未读汇总 |
| `statistics` | 组织数（需 `dept.view`）、用户总数与启用数（需 `user.view`）、角色数（`role.view`）、岗位数（`position.view`）、在线会话数（按下方开关） |
| `tenantPackage` | 仅当 `user.view` 数据范围不受限时返回套餐名、到期时间、剩余天数、启用/总账号数 |
| `activityTrend` | 需宿主全局或 `audit.view`：7 日登录/操作次数（在线 + 归档合并） |
| `taskHealth` | 需 `ops.view`：7 日任务成功/失败数与成功率 |
| `quickReports` | 需 `report.view`：按本人近 7 日成功查询次数排序的前 6 个报表 |

## 3. 待办与指标计算规则

### 3.1 待办分组（`WorkbenchService.Tasks` / `NoticeTasks`）

```mermaid
flowchart TB
  S["WorkbenchService.Summary"] --> N["NoticeTasks（企业租户）"]
  N --> N1["NOTICE_RECEIPT：已发布 + 需回执 + 本人未确认 → /messages?category=NOTICE"]
  N --> N2["NOTICE_APPROVAL：草稿 + 发布模式 APPROVAL + 具备 notice.approve/notice.view → /notices"]
  N --> N3["NOTICE_PUBLISH：已审批或 RECONFIRM + 具备 notice.publish/notice.view → /notices"]
  S --> O["OA 待办"]
  O --> O1["需同时具备 oa.task.view 与 oa.task.approve"]
  O1 --> O2["OA_APPROVAL：本人 PENDING 任务 → /oa/tasks?taskId=..."]
  N1 --> T["合并：total 相加，items 按 updatedAt 倒序取前 8"]
  N2 --> T
  N3 --> T
  O2 --> T
```

关键规则：
- **每条公告对同一用户最多一个可办理步骤**；站内消息的投递/已读状态**不**参与计数（`WorkbenchService` 注释明确）。
- `NoticeTasks` 在宿主域直接返回空。企业域按当前权限汇总公告待办。
- 已发布公告需通过 `notices.CanRead(n)`（受众判定）与 `notices.InRange(n, permission)`（数据范围）才会进入待办。
- OA 待办仅统计 `status = PENDING` 的本人任务；分组跳转固定为 `/oa/tasks`。

### 3.2 指标（`WorkbenchMetricsService`）

| 指标 | 计算 |
| --- | --- |
| 活跃趋势 | 以工作台本地日界线切分 7 天窗口；在线 `sys_audit_log`（`LOGIN`/`OPERATION`）与归档 `sys_log_archive` 合并计数；归档按原始 UTC 时间聚合到 ISO 小时，再按本地偏移归日 |
| 任务健康度 | 近 7 天 `sys_scheduled_task_log` 中 `SUCCESS`/`FAILED` 计数（在线 + 归档），成功率四舍五入两位 |
| 快捷报表 | 统计本人 `resource=ReportService`、`action=QUERY`、状态码 2xx 的审计记录按 `requestPath` 计数（在线 + 归档），取前 6 |

### 3.3 权限裁剪（`Summary` 实查）

- `interactive = Current.Actor.ActorType == ActorTypes.User`：签名开放接口复用概览时不返回会话、审计与运维指标；
- `showOnline` 要求交互身份，并满足以下条件之一：宿主域且有 `system.tenants.view`、有 `ops.view`、`user.view` 或 `user.sessions` 数据范围不受限。
- `showTrend`：宿主全局或 `audit.view`；`showReports`：`report.view`；`operations`：`ops.view`；
- 趋势/健康度/快捷报表在同一读事务中合并在线与归档，避免归档并发搬移造成重复计数。

## 4. 前端工作台与全局 UX

### 4.1 工作台页面（`HomePage.vue`）

`layout/workspace.css` 定义 48px 顶栏、220px 展开侧栏与 36px 贴合页签。`HomePage.vue` 的 `.activity-grid` 按 `minmax(0,2fr) minmax(332px,1fr)` 划分主次两栏。工作台容器小于 840px 时改单列，640px 及以下指标区改为两列。首页沿用全站主题、密度与动效设置。

桌面宽度大于 900px 时，主栏 `.workspace-main` 可纵向滚动。锁定式浮层或可见弹窗遮罩关闭后应恢复滚动。健康度环图使用 `WorkbenchCharts.vue` 的 `.health-ring`，避免冲突。菜单由 TDesign 管理展开，待办条用 Vue `Transition` 和 `grid-fold`。明暗支持圆形扩散或淡入淡出，见[工作区交互](../foundation/frontend-and-ui.md)。

| 区块 | 组件 / 行为 |
| --- | --- |
| 问候与身份 | 按本地时段显示 `dashboard.*` 问候语，展示账号头像与组织 |
| 待办页签 | `role="tablist"` + 键盘左右键切换（`moveTab`）；空态提示 `dashboard.emptyPending` |
| 告警 | 无告警时显示 `workbench.noAlerts`；点击按 `resolveNotificationAction` 跳转 |
| 公告与投递历史 | `NoticeDetail.vue` 打开本人视角的公告详情。有权限时，页头历史按钮打开 `HistoryDialog.vue`，分页查看到期提醒投递，企业缺名显示 `—` |
| 快捷报表 | `workbench.quickReports` 导航区 |
| 套餐与到期 | 宿主域 `ExpiryCard.vue` 展示已过期、7 天和 30 天内到期、今日更新四类数量，链接到带 `expiryBucket` 的租户目录。企业套餐区由 `HomePage.vue` 显示剩余天数和启用账号比例（`t-progress` 与 `ratioLabel`） |
| 统计与图表 | `WorkbenchCharts.vue`（ECharts）、`numberLabel`/`ratioLabel`（`operations/model/monitorFormat.ts`） |
| 快捷入口 | `ShortcutCard.vue` |
| 加载失败 | `ListQueryError.vue` 提供重试 |

### 4.2 全局 UX 增强（`layout/`）

| 能力 | 实现 |
| --- | --- |
| 页签与缓存 | `useWorkspaceTabs`：固定页签（`/home` 与 `affixTab`）、`cachePage(tab) = menu.keepAlive === true` 才启用 `<KeepAlive>`；切页保留草稿，关闭/刷新/同页新意图丢弃并走放弃确认 |
| 导航与页签菜单 | `WorkspaceSidebar.vue` 和 `AdminLayout.vue` 分别承载 TDesign Menu、HeadMenu，`MenuTree.vue` 与 `TopMenuItems.vue` 递归处理子菜单。`WorkspaceTabs.vue` 用 `useContextMenu.ts` 和 Floating UI 处理右键、长按、定位及键盘焦点 |
| 待办条 | `PendingBar.vue`：读取 `/workbench/pending-summary`，展示总数与分组链接，支持「稍后提醒」（`__LUXIU_PENDING_SNOOZE_MS__`，默认 900000ms）；失败时显示重试按钮 |
| 站内消息入口 | `InboxLink.vue`：未读角标来自 `activity.inbox` / `inboxBadge` |
| 实时刷新 | `useRealtimeHub.ts`：SignalR 连接 `/hubs/realtime`，处理 `forceLogout`（派发 `luxiu:expired` + 提示）、`notificationChanged`（更新未读数）、`pendingChanged`（按租户匹配后触发待办刷新）；断线按 `__LUXIU_RECONNECT_INITIAL_MS__ * 2^n` 退避至 `__LUXIU_HUB_RECONNECT_MAX_MS__`；401 不再重连；令牌/租户/会话代次变化时重建连接 |
| 页面快照 | `useActivity.ts` 的 `useSnapshot`（vue-query，`gcTime: 0`，按 `queryScope` + 语言 + 路径为键）与 `onPageVisit`（KeepAlive 页面返回时刷新） |
| 页面查找与最近访问 | `PageFinder.vue` + `useRecentPages.ts` |
| 锁屏 | `ScreenLock.vue`（`sessionStorage` 键 `luxiu:lock:[userId,tenantId]`，解锁调用 `POST /account/verify-password`） |
| 企业切换 | `TenantSwitcher.vue` 通过 `GET /api/v1/tenants/switchable` 读取候选。确认后 `POST /api/v1/auth/change-tenant` 发送目标 `tenantId`，超管返回宿主传 `"0"`。会话仓库的 `changeTenant` 核对目标域并重载身份、菜单和字典，强制改密进入 `/account`，其余进入 `/home`。代管期间顶栏下方常驻展示超管身份、完整企业名和审计提示，手机返回按钮独立成行。超管保留管理权限，审计区分操作者和目标企业 |
| 外观与密度 | `AppearanceControls.vue` + `WorkspacePreferences.vue`（主题/明暗/布局/页签样式/内容宽度/表格密度/动效），按 `luxiu:workspace:[userId,tenantId]` 持久化 |
| 水印 | `BrandWatermark.vue`（租户 `watermark` 文本 + `watermark.*` 参数控制间距、透明度、字号） |
| 全屏与移动端 | `useFullscreen`、`useMediaQuery('(max-width: 900px)')` 切换抽屉式侧栏 |

## 5. 常见注意事项与 `AGENTS.md` 红线关联

1. **默认按钮常显置灰**（一.5）：依赖勾选或筛选的默认操作始终保留，条件不足时禁用。`PendingBar.vue` 在无待办且无错误时不渲染提示条，`HomePage.vue` 在无快捷报表时不渲染该卡片。
2. **禁止裸露雪花 ID**（一.7）：工作台展示待办、告警、公告时使用标题、节点名、发起人姓名等可读字段；跳转链接中的 `taskId`/`noticeId` 仅作参数，不在界面展示。
3. **禁止写死业务数据**（二.1）：`HomePage.vue` 的 `greeting()` 按浏览器本地时间在 11、14、18 时切换问候词条，姓名取工作台身份或当前会话。待办分组、快捷入口与统计数字来自接口；分组文案用 `t('business.' + businessType)` 动态解析。
4. **无代码默认值**（二.2）：快捷入口未保存时不硬编码默认菜单集合，取当前可用菜单前 6 个（排除 `home`/`account`）。
5. **实时与轮询边界**：`pendingChanged` 只在 `tenantId` 与当前租户一致时生效；401 停止重连并交由全局 `luxiu:expired` 处理，避免无效重连风暴。
6. **归档并发**：趋势与健康度必须在线 + 归档合并（同一读事务），否则归档搬移期间会重复或漏计。
