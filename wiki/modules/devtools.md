---
title: 开发工具（补充模块）：代码生成器、表单构建器、离线图标库
module: modules.devtools
scope: fullstack
code_paths:
  - server/src/LuXiu.Core/Modules/Devtools/
  - web/src/modules/devtools/
  - web/src/modules/menu/
  - web/scripts/shellIcons.ts
updated: 2026-12-31
---

# 开发工具（补充模块）：代码生成器、表单构建器、离线图标库

**一句话结论**：开发工具模块包含「代码生成器（导入当前工作域的物理表元数据 → 保存配置 → 预览/下载 .NET + Vue 代码包，不写工作区、不执行 DDL）」「表单构建器（`sys_form_schema` 草稿与发布，24 栅格）」与「离线图标库浏览」三部分，均需 `ops.view` / `ops.manage` 权限，生成器在生产环境硬禁用。

> 本篇为实查后补充的独立核心模块文档（负责人确认的 5 个模块之外）。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 代码生成接口 | `server/src/LuXiu.Core/Modules/Devtools/Api/DevtoolsController.cs`（`/api/v1/devtools`） |
| 生成器服务 | `Services/DevelopmentTools.cs`（元数据与基础预览）、`Services/GeneratorCatalog.cs`（导入/保存/同步/删除/预览/下载）、`Services/GeneratorTemplates.cs`（`Render` 组装文件）、`Services/GeneratorPage.cs`（`VuePage` 输出页面） |
| 生成器规则 | `Domain/GeneratorPolicy.cs`（标识符正则）、`Dto/{CodegenDtos,CodegenInputs}.cs`、`Entity/GeneratorTable.cs` |
| 表单构建 | `Api/FormSchemasController.cs`（`/api/v1/form-schemas`）、`Services/FormSchemas.cs`、`Entity/FormSchema.cs`、`Dto/FormInput.cs` |
| 前端生成器 | `web/src/modules/devtools/pages/DatabasePreviewPage.vue`、`components/{GeneratorCatalog,GeneratorColumns,GeneratorEditor,QuickPreview,CodePreviewDialog,SchemaToolbar,FieldProperties}.vue`、`preview.ts`、`highlightCode.ts` |
| 前端表单构建器 | `web/src/modules/devtools/pages/FormBuilderPage.vue`、`formSchema.ts`、`fieldKinds.ts` |
| 前端图标库 | `web/src/modules/devtools/pages/IconLibraryPage.vue`、`web/src/modules/menu/{offlineIcons,iconRegistry,customIcons}.ts`、`OfflineIcon.vue`、`MenuIconPicker.vue`、`web/scripts/shellIcons.ts` |

## 2. 代码生成器

### 2.1 可用性开关

| 规则 | 实现 |
| --- | --- |
| 开关 | `Codegen:Enabled`（公共配置 `false`）；`DevelopmentTools.Enabled` 要求**环境不是 Production / prod 且开关显式为 true**，生产即使覆盖为 true 也拒绝 |
| 状态接口 | `GET /api/v1/devtools/codegen/status`（`ops.view`）返回 `{ enabled }`；关闭时所有元数据读取与预览/下载均拒绝 |
| 权限 | `GET /api/v1/devtools/tables`、`GET /api/v1/devtools/codegen/status` 需 `ops.view`；其余（`codegen/preview`、`codegen/db-tables`、`codegen/tables*`、`sync`、`preview`、`download`）需 `ops.manage` |

### 2.2 元数据与配置

| 环节 | 规则 |
| --- | --- |
| 物理表 | `Tables(keyword)` 读取当前库表与列元数据；表名必须匹配 `\A[A-Za-z_][A-Za-z0-9_]{0,99}\z` 且排除 `sqlite_*`；内置表的说明优先取实体 XML 文档 |
| 未导入表 | `GET /api/v1/devtools/codegen/db-tables` 过滤已存在配置的表 |
| 已导入配置 | `GET /api/v1/devtools/codegen/tables`、`GET /api/v1/devtools/codegen/tables/{id}` 需 `ops.manage`。`GeneratorCatalog.cs` 通过 `db.Context` 读取当前域配置 |
| 导入 | `POST /api/v1/devtools/codegen/tables/import`：`tableName`、`moduleName`（必填，≤64）、`templateCategory`（初次导入必须 `CRUD`）；表名唯一（冲突返回 `VERSION_CONFLICT`）；导入即生成基础预览校验 |
| 默认列配置 | 新列的控件类型与查询方式取启用字典 `codegen_control_type`、`codegen_query_type` 的**默认项**（`isDefault`）；`inList` 取参数 `codegen.in_list`，`inForm` 取 `codegen.in_form` 且主键与保留列不加入表单 |
| 保留列 | `EntityBaseTenant` 的公共列（`id`、`tenant_id`、`created_*`、`updated_*`、`is_deleted`、`version`）为保留列，属性名必须与 `Pascal(列名)` 一致 |
| 保存 | `PUT /api/v1/devtools/codegen/tables/{id}`：按 `version` 乐观锁；列数必须与物理列一致；校验模板与引用（被主子表引用时保护明细外键列与实体名） |
| 同步 | `POST /api/v1/devtools/codegen/tables/{id}/sync`：按列名合并物理结构变动，保留人工精调与顺序 |
| 删除 | `DELETE /api/v1/devtools/codegen/tables/{id}`：仅删除配置（保留物理表），被引用时拒绝（`GENERATOR_REFERENCE`），返回 204 |

### 2.3 模板与产物

即时预览与已保存模板共用 `GeneratorPage.cs` 的 `VuePage`。页面采用 TDesign Vue Next、`tdesign-icons-vue-next` 离线图标和 Tailwind CSS v4 工具类。`CRUD` 使用 `t-table`，`TREE` 使用 `t-enhanced-table` 和 `t-tree-select`，`SUB` 追加可编辑明细表。提供分页参数时使用 `ListPagination`。

`preview.ts` 的 `useTemplateCategories` 从 `codegen_template_category` 取选项。前端导入与快速预览只提供单表，树表和主子表的关联在已导入配置中维护。`POST /api/v1/devtools/codegen/preview` 需要 `ops.manage`。后端 `GeneratorCatalog.cs` 的 `Preview` 对单表调用 `PrepareSource` 和 `VuePage`，其他类型转给 `Render`。已保存配置走 `Generate → Render`。

| 模板 | 校验 | 产物 |
| --- | --- | --- |
| `CRUD` | 单表；实体名与模块名需匹配标识符规则；列名/属性名唯一且合法；控件与查询类型必须在字典允许值内 | 实体、Service、Controller、Vue 页面（`PrepareSource` 与 `VuePage`） |
| `TREE` | 需指定 `treeCodeColumn`、`treeParentCodeColumn`、`treeNameColumn`（均须存在、编码列与父编码列不同、父编码列非保留列） | 追加树校验（`ValidateTree`：编码唯一、父链无环）、`Tree()` 接口与前端树形表格/树选择 |
| `SUB` | 需指定已导入的子表 `subTableName` 与外键 `subTableFkName`；子表实体名不能与主表相同、外键列必须存在且非主键、属性类型为 `long`、子表含 `id`、主子表租户列一致、**不得形成循环引用** | 追加明细读取、整体替换与级联删除、Repository、模块注册、前端明细表格与菜单 JSON |

| 产物规则 | 说明 |
| --- | --- |
| 命名空间与路径 | `LuXiu.Generated.@{module}`，命名空间中的连字符替换为下划线。后端文件 `server/{module}/{Entity}*.cs`，前端 `web/src/modules/{module}/{Entity}Page.vue` |
| 工作域与软删除 | 生成代码按列追加 `tenant_id` 与 `is_deleted` 过滤。含 `tenant_id` 时使用 `access.Current`，否则须满足 `access.IsSystem`。生成的菜单配置使用 `superAdminOnly` 与 `permissionCode` |
| 审计基类 | 若表包含全部公共审计列则继承 `EntityBaseTenant`/`EntityBase`；否则按列拼装 `EntityBaseId` + `ITenantIdFilter` + `ISoftDelete` |
| 敏感列 | 列名匹配 `password\|secret\|token\|connection\|security_stamp\|encrypted\|hash\|access_key\|payload\|changes_json\|^ip$` 或实体上标 `[JsonIgnore]` 的列，生成属性时自动加 `JsonIgnore`，且不进入前端表单配置 |
| 权限与菜单 | 完整写入模板以 `{module}.view` / `{module}.manage` 控制读写，另生成 `{Entity}Module.cs` 服务注册扩展和 `{Entity}.menu.json` 菜单配置，见 [GeneratorTemplates.cs](../../server/src/LuXiu.Core/Modules/Devtools/Services/GeneratorTemplates.cs)。即时单表预览仅产出基础四文件，已保存的单表缺 `id` 时也仅输出基础四文件 |
| 预览与下载 | `GET /api/v1/devtools/codegen/tables/{id}/preview` 返回文件列表（路径、语言、内容）；`GET /api/v1/devtools/codegen/tables/{id}/download` 打包为 `code-{id}.zip`（UTF-8、无 BOM）；预览与下载同源，**服务端不写入项目文件、不自动执行生成代码** |
| 接入要求 | 下载后需按项目规范复核主键、租户与组织归属、审计列、真实 SQL 类型与长度、字典选项、数据范围，并手工接线菜单、路由、模块注册与业务校验 |

## 3. 表单构建器（24 栅格）

| 环节 | 规则 |
| --- | --- |
| 实体 | `sys_form_schema`：`code`（租户内唯一）、`name`、`schema_json`（草稿）、`published_schema_json`（发布冻结）、`status`、`published_version` |
| 接口 | `GET /api/v1/form-schemas`、`GET /api/v1/form-schemas/{id}`（`ops.view`）；`POST /api/v1/form-schemas`、`PUT /api/v1/form-schemas/{id}`、`DELETE /api/v1/form-schemas/{id}`、`POST /api/v1/form-schemas/{id}/publish`（`ops.manage`） |
| 校验 | `FormSchemas.ValidateSchema`：`Documents.Validate` 校验 JSON；数组字段逐项检查 `span`（大小写不敏感匹配），必须为 1–24 的整数或 `null`；与 OA 的 Web 反序列化保持相同属性名匹配规则 |
| 发布 | `PublishForm` 重新校验当前草稿并写入 `published_schema_json`，`published_version` 递增；编辑草稿不改写已发布内容 |
| 前端 | `FormBuilderPage.vue`：拖拽画布（`vue-draggable-plus`）+ `FieldProperties.vue`（含 `span` 1–24 选择）+ `SchemaToolbar.vue` + `QuickPreview.vue` + `CodePreviewDialog.vue`（生成 `DynamicFormDialog` 调用片段）；`formSchema.ts` 负责字段校验（键格式、保留键、类型专属属性、选项唯一）与 `vueSnippet` 生成 |
| 字段类型 | `fieldKinds.ts` 的 `useFieldKinds` 按 `form_field_kind` 读取名称与顺序，仅保留渲染器支持的 `text`、`textarea`、`integer`、`select`、`user`、`switch`、`date`（与后端 `OaForm` 允许类型一致） |
| 与 OA 的关系 | OA 流程绑定已发布表单（`binding_mode=FORM_SCHEMA`），发布流程时冻结 `form_json` 与 `form_version`；详见 [OA 审批与流程引擎](./oa-workflow.md) |

## 4. 离线图标库

| 能力 | 实现 |
| --- | --- |
| 图标来源 | `tdesign-icons-vue-next` 提供组件图标，图标库采用 `@iconify/vue/offline` + 5 个离线包（`ri`、`simple-icons`、`tdesign`、`icon-park-outline`、`ant-design`），各自独立动态 import；**不使用任何可联网的 Iconify 运行时** |
| 首屏图标 | `web/scripts/shellIcons.ts` 提取首屏及工具栏资源，通过 Vite `define` 注入 `__SHELL_ICONS__`，其他图标按包懒加载 |
| 搜索 | `offlineIcons.ts` 的 `searchIconNames(query, groups, perGroup)`：精确匹配优先，再跨包交错返回，避免单一图标包占满首页 |
| 页面 | `devtools/pages/IconLibraryPage.vue`（路由 `/devtools/icons`，`meta.menuCode='icon-library'`、`permission='ops.view'`，带子页签 `.page-section-tabs`）；菜单图标选择使用 `menu/MenuIconPicker.vue` |
| 自定义图标 | `web/src/assets/icons/custom/`（含 `luxiu-logo.svg` 与 README 说明） |

## 5. 常见注意事项与 `AGENTS.md` 红线关联

1. **严禁手绘业务控件**（一.1）：代码高亮用 `highlight.js`，拖拽用 `vue-draggable-plus`，表单画布与打印画布均复用成熟库。
2. **纯离线图标**（一.3）：图标库页面与菜单图标选择器只使用离线包与自定义 SVG 目录，禁止引用在线图标接口。
3. **禁止写死业务数据**（二.1）：生成器的新列控件与查询方式取字典默认项（`codegen_control_type`、`codegen_query_type`），不得在代码中硬编码控件清单。
4. **接入生成代码**。完整模板提供注册扩展和菜单配置，开发者须在宿主调用扩展、导入菜单、注册前端路由并补齐业务校验。生成器不向工作区写文件，不执行 DDL。
5. **生产硬禁用**：`Codegen:Enabled` 在生产环境即使被覆盖为 true 也拒绝读取元数据与预览；仅非生产环境且显式开启时可用。
6. **24 栅格一致**（一.6）：表单构建器画布与预览、OA 发起与详情共用 `components/formGrid.ts`。
