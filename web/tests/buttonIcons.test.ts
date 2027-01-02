import { expect, it } from 'vitest'
import { parse } from 'vue/compiler-sfc'
import buttonCss from 'tdesign-vue-next/es/button/style/index.css?raw'
import loginCss from '../src/modules/tenancy/styles/login.css?raw'
import workspaceCss from '../src/layout/workspace.css?raw'
import { CheckCircleIcon, CloseCircleIcon, ApiIcon, DeleteIcon, CheckDoubleIcon, DownloadIcon, EditIcon, KeyIcon, SendIcon, RefreshIcon, SearchIcon, TaskIcon, UserIcon, BrowseIcon } from 'tdesign-icons-vue-next'
import { tableIcons } from '../src/components/tableActions'
import { vueSnippet } from '../src/modules/devtools/model/formSchema'

const views = import.meta.glob<string>('../src/**/*.vue', { query: '?raw', import: 'default', eager: true })

it('keeps all business modules, components and boot code on the offline TDesign stack', () => {
  const modules = import.meta.glob<string>('../src/**/*.{vue,ts}', {
    query: '?raw', import: 'default', eager: true,
  })
  expect(Object.keys(modules).length).toBeGreaterThan(200)
  for (const [path, source] of Object.entries(modules)) {
    // 页面和代码生成器的基础控件统一使用 TDesign，保留 Vue 内置标签与专业编辑器。
    for (const [, prefix] of source.matchAll(/<([a-z][\w]*)-(?:button|table|dialog|drawer|pagination|input|form|select|checkbox|radio|switch|tag|tabs|date-picker)\b/g)) {
      expect(prefix, path).toBe('t')
    }
    if (!path.endsWith('/AdaptiveSelect.ts')) {
      expect(source, path).not.toMatch(/<(?:t-select|TSelect)(?=[\s/>])|import\s*\{[^}]*\bSelect\b[^}]*\}\s*from\s*['"]tdesign-vue-next['"]/)
    }
    for (const [node] of source.matchAll(/<t-dropdown(?=\s)[^>]+/g)) {
      expect(node, path).toContain('max-column-width="var(--lx-dropdown-width)"')
    }
    expect(source, path).not.toMatch(/from ['"]@iconify\/vue['"]/)
    if (!path.endsWith('/AccountLoginPage.vue')) expect(source, path).not.toMatch(/<svg\b/)
  }
})

it('uses semantic outlined tags without fixed sizes, inline theme colors or legacy badges', () => {
  const missing: string[] = []
  let labels = 0
  for (const [file, source] of Object.entries(views)) {
    expect(source,file).not.toMatch(/#[\da-f]{6}\b|\b(?:table-badge|enum-badge)\b/i)
    const root = parse(source).descriptor.template?.ast
    if (!root) continue
    function visit(node: NonNullable<typeof root>['children'][number]) {
      if (!('tag' in node)) return
      if (node.tag === 't-tag' || node.tag === 'TTag') {
        labels++
        const attrs = node.props.map(prop => prop.loc.source)
        if (!attrs.includes('variant="light-outline"') ||
          attrs.some(a=>/^:?(?:size|shape)=/.test(a) || a==='theme="default"') ||
          !attrs.some(a=>/^(?::?theme|v-bind)=/.test(a))) {
          missing.push(file+'#'+node.loc.start.line)
        }
      }
      node.children.forEach(visit)
    }
    root.children.forEach(visit)
  }
  expect(labels).toBeGreaterThanOrEqual(50)
  expect(missing).toEqual([])
})

it('preserves dialog preparation, shared empty states and stable action slots across modules',()=>{
  const template = (component:string) => {
    const source = Object.entries(views).find(([file])=>file.endsWith('/'+component+'.vue'))![1]
    return parse(source).descriptor.template!.content
  }
  for (const name of ['PageFinder','TenantSwitcher','AccountBindings','ProfileAvatar','AccountLoginPage']) {
    expect(template(name),name).toContain('<PageDialog')
    expect(template(name),name).not.toContain('<t-dialog')
  }
  for (const name of ['ApprovalDetail','NoticeDetail','RecordDetails','Designer','Statistics']) {
    expect(template(name),name).toMatch(/<PageDialog\b[^>]*\s:preparing="/)
  }
  for (const name of ['StartPage','Statistics','TenantSwitcher','WorkbenchCharts','MenuChoices','CodePreviewDialog',
    'GeneratorCatalog','ApprovalProgress','RoutePreview','FleetView','LogDetail']) {
    expect(template(name).match(/<TableEmpty\b/g),name).toHaveLength(name==='Statistics' ? 2 : 1)
  }
  for (const name of ['MessagesPage','FileTrash','CacheKeys','EmployeeSessions','RoleMembers']) {
    const query = template(name).match(/<t-button\b[\s\S]*?<\/t-button>/g)!.find(el=>el.includes("'common.search'"))
    expect(query,name).toContain('theme="primary"')
  }
  for (const [name,click] of [['SiteSettingsPage','form[field] = null'],['ProfileAvatar','clearAvatar'],
    ['InboxLink','read(row)'],['InboxLink','read(row,true)']]) {
    const action = template(name).match(/<t-button\b[^>]*>/g)!.find(el=>el.includes('@click="'+click+'"'))
    expect(action,name).toContain(':disabled=')
    expect(action,name).not.toMatch(/v-if=|v-show=/)
  }
  expect(template('IconLibraryPage')).toContain('page-section-tabs section-switcher')
  expect(template('SiteSettingsPage')).toContain('class="heading-actions"')
})

it('keeps workbench tab feedback on the underline and leaves room around text-button highlights', () => {
  const scoped = (file:string) => parse(views['../src/modules/' + file + '.vue']).descriptor.styles[0].content
  const style = document.createElement('style')
  // 在 jsdom 中使悬停、键盘聚焦和按下态都能与 TDesign 的选择器一起参与级联。
  style.textContent = [
    buttonCss, loginCss, workspaceCss, scoped('collaboration/pages/HomePage'), scoped('collaboration/components/InboxLink'),
    scoped('collaboration/components/PendingBar'), scoped('devtools/pages/FormBuilderPage'),
  ].join('\n').replace(/:(hover|focus-visible|active)\b/g, '[data-state="$1"]')
  const sample = document.createElement('div')
  sample.style.cssText = '--accent:#b82030;--ink:#101010;--border:#cccccc;--td-bg-color-container-hover:#ededed;--panel-inset:16px;--radius:8px'
  sample.innerHTML = `
    <div class="workbench">
      <nav class="metrics"><a class="panel metric"></a><button class="panel metric t-button t-button--variant-outline"></button></nav>
      <button role="tab" aria-selected="false"><b>0</b></button>
    </div>
    <div class="workspace-tools"><span class="account-separator"></span><button class="account-toggle"></button></div>
    <div class="login-form"><button class="login-forgot"></button></div>
    <div class="inbox-preview"><button class="mark-all"></button><button class="all-messages"></button></div>
    <div class="pending-bar"><button></button></div><div class="field-actions"><button></button></div>`
  for (const button of sample.querySelectorAll('button:not(.metric)')) button.classList.add('t-button','t-button--variant-text')
  document.head.append(style)
  document.body.append(sample)
  try {
    const tab = sample.querySelector<HTMLElement>('[role=tab]')!
    for (const state of ['hover','focus-visible','active']) {
      tab.dataset.state = state
      tab.setAttribute('aria-selected','false')
      expect(getComputedStyle(tab).height).toBe('auto')
      expect(getComputedStyle(tab).backgroundColor).toBe('rgba(0, 0, 0, 0)')
      expect(getComputedStyle(tab).borderBottomColor).toBe('rgb(204, 204, 204)')
      tab.setAttribute('aria-selected','true')
      expect(getComputedStyle(tab).borderBottomColor).toBe('rgb(184, 32, 48)')
    }
    for (const card of sample.querySelectorAll('.metrics .metric')) {
      const metric = getComputedStyle(card)
      expect(metric.padding).toBe('16px')
      expect(metric.borderRadius).toBe('12px')
      expect(metric.borderLeftColor).toBe('rgb(204, 204, 204)')
      expect(metric.whiteSpace).toBe('normal')
      expect(metric.flexDirection).toBe('column')
    }
    for (const control of sample.querySelectorAll('button:not([role=tab],.metric)')) {
      const css = getComputedStyle(control)
      expect(css.padding, control.className).toBe('4px 8px')
      expect(css.borderRadius, control.className).toBe('8px')
    }
  } finally { sample.remove(); style.remove() }
})

it('pins operation columns to the right on wide tables', () => {
  const operations = Object.entries(views).flatMap(([path, source]) =>
    [...source.matchAll(/<RecordColumn\b[^>]*class-name="operation-column"[^>]*>/g)].map(match => [path, match[0]]))
  expect(operations.length).toBeGreaterThanOrEqual(19)
  for (const [path, tag] of operations) expect(tag, path).toContain('fixed="right"')
})

// Native controls are limited to compound navigation, embedded inputs and interactive surfaces.
const nativeLimits: Record<string, number> = {
  AppearanceControls: 1, FacetNavigation: 3, MenuTree: 1,
  PageFinder: 1, WorkspaceSidebar: 4, WorkspaceTabs: 4, MenuChoices: 1,
  TreeTitle: 1, RegionsPage: 1, TenantDictionaryPage: 1, FormBuilderPage: 1,
  AccountLoginPage: 1, CacheCharts: 1,
}

it('keeps text and leading icons on business actions across all Vue templates', () => {
  const violations: string[] = []
  let checked = 0
  for (const [file, source] of Object.entries({ ...views, 'generated-form.vue': vueSnippet([]) })) {
    const root = parse(source).descriptor.template?.ast
    if (!root) continue
    const component = file.split('/').pop()!.replace(/\.vue$/, '')
    let nativeCount = 0
    function visit(node: NonNullable<typeof root>['children'][number]) {
      if (!('tag' in node)) return
      const { tag, children, loc, props } = node
      const content = children.map(child => child.loc.source).join('').trim()
      const location = file + '#' + loc.start.line
      if (['t-button', 'TButton'].includes(tag)) {
        checked++
        const icon = children.some(child => /<template\b[^>]*#icon\b/.test(child.loc.source)) || props.find(prop => prop.name === 'icon' ||
          (prop.name === 'bind' && 'arg' in prop && prop.arg?.loc.source === 'icon'))
        const compact = props.some(prop => prop.name === 'bind' && 'arg' in prop && prop.arg?.loc.source === 'aria-label')
        const customIcon = /<(?:svg|AccountAvatar|Link)\b/.test(content)
        const componentAction = /<(?:AuthProviderIcon|OfflineIcon)\b/.test(content) && /{{.+}}/.test(content)
        if (!componentAction && !(icon && content) && !(compact && (icon || customIcon))) violations.push(location)
      }
      if (tag === 'button' && ++nativeCount > (nativeLimits[component] ?? 0)) violations.push(location)
      if (['button', 'router-link', 'RouterLink'].includes(tag) && content) {
        // 壳层与图表还会使用头像、色块、动态菜单图标和图例。
        const visual = /<(?:[A-Z]\w*|svg|img|component|i)\b|class="theme-swatch"/
        if (!visual.test(content)) violations.push(location)
      }
      children.forEach(visit)
    }
    root.children.forEach(visit)
  }
  expect(checked).toBeGreaterThan(200)
  expect(violations).toEqual([])
})

it('uses consistent icons for common commands, including row menus and exports', () => {
  expect(tableIcons).toMatchObject({
    edit: EditIcon, delete: DeleteIcon, detail: BrowseIcon, preview: BrowseIcon, download: DownloadIcon,
    search: SearchIcon, enable: CheckCircleIcon, disable: CloseCircleIcon, publish: SendIcon,
    keys: KeyIcon, assign: UserIcon, sync: RefreshIcon, test: ApiIcon, send: SendIcon,
    read: CheckDoubleIcon, receipts: TaskIcon, rotate: RefreshIcon,
  })
  const dropdown = views['../src/components/ExportDropdown.vue']
  expect(dropdown).toContain('<template #icon><DownloadIcon />')
  expect(dropdown).toContain('h(FileExcelIcon)')
  expect(dropdown).toContain('h(FileCsvIcon)')
  expect(views['../src/modules/devtools/components/CodePreviewDialog.vue']).toContain('<template #icon><CopyDocument />')
})

it('uses compact adaptive tables for structured log, history, grant and delivery records', () => {
  for (const [name,count] of Object.entries({
    TaskExecutionHistory:2, AuditTrace:2, LogDetail:1, FleetView:3, NotificationRulesPage:2, EndpointGrants:1,
    MessagesPage:1, HistoryDialog:1, ReceiptList:1, CallTimeline:1, PrintRecordPicker:1,
  })) {
    const source=Object.entries(views).find(([file])=>file.endsWith('/'+name+'.vue'))?.[1]
    expect(source,name).toBeDefined()
    expect(source,name).not.toMatch(/<article\b[^>]*v-for=/)
    expect(source?.match(/<AdaptiveTable\b/g)?.length,name).toBeGreaterThanOrEqual(count)
    expect(source?.match(/<ListPagination\b/g)?.length,name).toBeGreaterThanOrEqual(count)
  }
})
