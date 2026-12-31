# LuXiu Vue 3 前端

本目录为 LuXiu 多租户后台管理系统的 Web 前端工程，基于 **Vue 3 + TypeScript + Vite 8 + TDesign Vue Next + Tailwind CSS v4** 构建，面向纯内网离线环境（静态资源与图标体系 0 外网请求）。

---

## 技术栈

| 领域 | 选型（见 `package.json`） |
| --- | --- |
| 框架与构建 | `vue@3.5`、`typescript@6`、`vite@8`、`vue-router@5`、`pinia@4` |
| UI 与样式 | `tdesign-vue-next@1.21.1`（菜单、浮层、树与增强表格）、`@tailwindcss/vite`（Tailwind CSS v4）、CSS Flex/Grid 自适应列表与折叠过渡、`4px` 间距栅格 |
| 动态表单 | `@form-create/tdesign@3.3.8`（TDesign 原生规则、联动、分组、子表、校验与只读展示） |
| 语言包 | `vue-i18n@11.7.3`，离线双语与服务端语言包热更新 |
| 定位与操作 | `@floating-ui/vue@2.0.2`（指针与键盘菜单）、`@vueuse/core@15.1.0`（长按、外部点击与剪贴板） |
| 人机校验与头像 | `altcha@3.9.2`（v2 挑战协议，计算线程随站点离线部署）、`cropperjs@2.3.1`（平移、缩放与圆形预览） |
| 定时任务 | `cron-parser@5.12.1` 校验调度表达式，`cronstrue@3.71.0` 提供中英文说明 |
| 纯离线图标 | `tdesign-icons-vue-next` + `@iconify/vue` + `@iconify-json/{tdesign,ri,icon-park-outline,ant-design,simple-icons}` + `src/assets/icons/custom/` |
| 接口与实时通信 | `openapi-typescript` + `openapi-fetch`（`src/types/v1.generated.ts`）、`@tanstack/vue-query`、`@microsoft/signalr` |
| 专业控件 | `echarts`（图表）、`@tiptap/vue-3` + `dompurify`（富文本/XSS）、`@logicflow/core`（流程画布）、`@logicflow/layout@2.1.5`（Dagre 自动布局，开发类型 `@types/dagre@0.7.54`）、`vue-plugin-hiprint`（打印设计）、`vue-draggable-plus`（拖拽）、`signature_pad`（签名）、`highlight.js`（代码高亮） |
| 测试与校验 | `vitest`、`@vue/test-utils`、`jsdom`、`vue-tsc`、`scripts/check_locale_keys.mjs` |

表单设计器、预览及 OA 申请共用 24 栅格和 FormCreate 规则，窄屏自动切换为单列。接口与导入导出沿用既有字段 JSON，前端只将允许的字段属性转换成控件规则。

Wave A 新增 `vue-i18n`、`@floating-ui/vue`、`altcha`、`cropperjs`、`cron-parser` 和 `cronstrue` 六项直接依赖。复用已有 TDesign 与 VueUse，移除原自研拼图、树行展开、弹层定位、头像裁剪、视口测高及折叠测高实现，无直接依赖移除。

---

## 目录结构

```text
web/
├── scripts/                 OpenAPI 类型生成与双语键校验脚本
├── src/
│   ├── appearance/          主题、色板与明暗外观配置
│   ├── assets/              全局样式、Tailwind 入口与自定义离线 SVG 图标
│   ├── components/          跨模块公共组件（表格、分页、弹窗、表单等）
│   ├── config/              运行期配置与常量
│   ├── hooks/               通用组合式函数
│   ├── layout/              管理端主壳层、顶栏、侧栏、多页签
│   ├── modules/             业务模块（见下表）
│   ├── router/              路由表、权限守卫与动态菜单映射
│   ├── types/               OpenAPI 生成类型（v1.generated.ts）与公共类型
│   └── utils/               通用工具方法
└── tests/                   Vitest 单元与组件测试
```

### 业务模块（`src/modules/`）

| 模块 | 职责 |
| --- | --- |
| `identity` / `menu` | 登录认证、个人账号、外部绑定、菜单与会话 |
| `organization` / `directory` | 组织架构、岗位、角色、账号与目录树 |
| `configuration` / `localization` / `settings` | 菜单管理、数据字典、多语言与翻译词条、系统参数、品牌、区划、认证集成 |
| `file` | 对象存储配置与文件资料管理 |
| `collaboration` / `notice` | 公告管理、站内消息中心、通知规则与消息模板 |
| `oa` | 流程定义与设计器、发起申请、我的申请、审批中心、离岗代理 |
| `reporting` / `reports` / `printing` | 数据集目录、统计报表设计与查询、打印模板设计 |
| `operations` | 审计中心、运行日志、运维监控、定时任务、在线用户、缓存监控、接口文档与结构浏览 |
| `openapi` | 开放应用、密钥、策略与调用记录 |
| `devtools` | 代码生成器、表单构建器、离线图标库 |

---

## 常用命令

```powershell
# 安装依赖（pnpm 12）
pnpm install

# 启动本地开发服务（默认 http://127.0.0.1:5173）
pnpm run dev

# 将 OPENAPI_FILE 指向后端导出的 OpenAPI 3.0.4 JSON，或直接把文件路径作为参数传入
pnpm run generate:v1 $env:OPENAPI_FILE

# 双语键一致性校验 + TypeScript 类型检查
pnpm run typecheck

# 生产构建（含 typecheck）
pnpm run build

# 运行定向单测（默认只跑受影响测试文件）
pnpm exec vitest run tests/currentIdentity.test.ts tests/tenantOverrides.test.ts
```

---

## 前端开发红线（摘要，完整版见 [AGENTS.md](../AGENTS.md)）

1. **严禁手绘业务控件与手写业务 `<svg>`**：统一使用 TDesign 组件与纯离线图标库，所有业务按钮采用「图标 + 文字（4px 间距）」。
2. **禁止写死业务选项与表单默认值**：下拉选项必须来自数据字典或后端接口；新建表单无系统参数/字典默认项时保持为空。
3. **三端双语零差异**：`src/modules/localization/localeTexts.ts`、`englishFallbacks.ts` 与后端 `InterfaceTexts.json` 必须同键同值。`node scripts/check_locale_keys.mjs` 校验前端词库与引用，另按[验收手册](../ops/工程对照与验收.md)逐值核对后端种子。
4. **双端布局零退化**：桌面与手机（`390×844`）均保证 0 整页横向溢出、0 按钮裁切、列表主容器内部滚动且分页贴底；严禁界面裸露雪花数字 ID 或内部枚举码。
5. **契约先行**：后端接口变动后须先同步 OpenAPI 并传入导出文件运行 `pnpm run generate:v1`，严禁手改 `src/types/v1.generated.ts`。
