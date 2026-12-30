# LuXiu 多租户后台管理系统

LuXiu 是面向纯内网/私有化部署场景的企业级多租户后台管理平台，采用 **.NET 10 + Vue 3** 前后端分离架构，支持宿主超管与真实企业租户（共享库 / 独立库双模式）、反射自动建表与种子同步、全局基线与租户增量覆盖。

---

## 仓库结构与文档导航

| 目录 / 文件 | 职责 | 详细文档 |
| --- | --- | --- |
| `server/` | .NET 10 后端服务（架构、技术栈、分层规范、配置与启动） | [server/README.md](server/README.md) |
| `web/` | Vue 3 前端工程（技术栈、目录模块、命令与界面规范） | [web/README.md](web/README.md) |
| `wiki/` | 架构、数据模型、接口契约与各业务模块知识库 | [wiki/README.md](wiki/README.md) |
| `ops/` | 部署恢复、工程对照与验收手册 | [ops/部署与恢复.md](ops/部署与恢复.md) |
| `AGENTS.md` | 全栈通用工程红线、分层边界、测试门禁与 Git 纪律 | [AGENTS.md](AGENTS.md) |

---

## 本地联调入口

1. **后端**：默认监听 `http://127.0.0.1:5180`（Swagger：`/swagger`），数据库、Redis 与启动方式见 [server/README.md](server/README.md)。
2. **前端**：默认监听 `http://127.0.0.1:5173`，安装依赖与启动命令见 [web/README.md](web/README.md)。

---

## 协作总则

- 全局工程红线、架构选型优先级、测试与提交规范统一维护于 [AGENTS.md](AGENTS.md)；
- 后端与前端各自的技术栈、目录分层、常用命令与专项开发要求分别维护在 [server/README.md](server/README.md) 与 [web/README.md](web/README.md)，随代码与依赖变动同步更新。
