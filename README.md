# LuXiu 多租户后台管理系统

LuXiu 是面向纯内网/私有化部署场景的企业级多租户后台管理平台，采用 **.NET 10 + Vue 3（TDesign Vue Next + Tailwind CSS v4）** 前后端分离架构，支持宿主超管 + 真实企业租户（共享库 / 独立库双模式）、反射自动建表与种子同步、全局基线 + 租户增量覆盖。

---

## 仓库结构

| 目录 / 文件 | 说明 | 详细文档 |
| --- | --- | --- |
| `server/` | .NET 10 后端（`LuXiu.Core` / `LuXiu.Application` / `LuXiu.Web.Entry` / `LuXiu.Tests`） | [server/README.md](server/README.md) |
| `web/` | Vue 3 + TypeScript + TDesign Vue Next + Tailwind CSS v4 前端 | [web/README.md](web/README.md) |
| `wiki/` | 架构、模块、契约与运维知识库（以现行代码为准） | [wiki/README.md](wiki/README.md) |
| `ops/` | 部署恢复、工程对照与验收手册 | [ops/部署与恢复.md](ops/部署与恢复.md) |
| `AGENTS.md` | 全栈工程红线、分层规范、测试门禁与协作纪律 | [AGENTS.md](AGENTS.md) |

---

## 技术栈概览

- **后端**：.NET 10、ASP.NET Core Web API、SqlSugarCore（支持 MySQL / SQL Server / SQLite / Oracle / PostgreSQL）、StackExchange.Redis、SignalR、Serilog、Swagger / OpenAPI 3.0.4、xUnit。
- **前端**：Vue 3.5、TypeScript 6、Vite 8、TDesign Vue Next、Tailwind CSS v4、Pinia、Vue Router、TanStack Vue Query、openapi-fetch、ECharts 6、Tiptap 3、LogicFlow、vue-plugin-hiprint、纯离线 Iconify 图标体系（0 外网请求）。

---

## 本地快速启动

1. **后端**（默认开发端口 `http://127.0.0.1:5180`，Swagger `/swagger`）：
   - 详见 [server/README.md](server/README.md) 的数据库与 Redis 环境配置，启动 `server/src/LuXiu.Web.Entry`。
2. **前端**（默认开发端口 `http://127.0.0.1:5173`）：
   ```powershell
   cd web
   pnpm install
   pnpm run dev
   ```

---

## 开发与协作规范

所有前后端开发、重构、测试与文档同步均须严格遵守 [AGENTS.md](AGENTS.md)：
- **后端分层**：模块内严格单向 `Api/ → Services/ → Domain/ & Entity/`，跨工程 `Web.Entry → Application → Core`。
- **前端规范**：统一 TDesign Vue Next + Tailwind CSS v4 + 纯离线图标，业务选项动态读取，三端双语零差异。
- **Git 纪律**：每个独立阶段经 diff 审核与定向测试通过后立即以中文备注提交并推送。
