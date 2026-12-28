import { expect, it } from 'vitest'
import { parse } from 'vue/compiler-sfc'
import { CircleCheck, CircleClose, Connection, Delete, DocumentChecked,
  Download, EditPen, Key, Promotion, Refresh, RefreshRight, Search, Tickets, User, View } from '@element-plus/icons-vue'
import { tableIcons } from '../src/components/tableActions'
import { vueSnippet } from '../src/modules/devtools/formSchema'

const views = import.meta.glob<string>('../src/**/*.vue', { query: '?raw', import: 'default', eager: true })

it('pins operation columns to the right on wide tables', () => {
  const operations = Object.entries(views).flatMap(([path, source]) =>
    [...source.matchAll(/<el-table-column\b[^>]*class-name="operation-column"[^>]*>/g)].map(match => [path, match[0]]))
  expect(operations.length).toBeGreaterThanOrEqual(19)
  for (const [path, tag] of operations) expect(tag, path).toContain('fixed="right"')
})

// Native controls are limited to compound navigation, embedded inputs and interactive surfaces.
const nativeLimits: Record<string, number> = {
  AppearanceControls: 1, ClearableInput: 1, FacetNavigation: 3, MenuTree: 1,
  PageFinder: 1, WorkspaceSidebar: 4, WorkspaceTabs: 4, MenuChoices: 1,
  TreeTitle: 1, RegionsPage: 1, TenantDictionaryPage: 1, FormBuilderPage: 2,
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
      if (['el-button', 'ElButton', 'el-dropdown-item', 'ElDropdownItem'].includes(tag)) {
        checked++
        const icon = props.find(prop => prop.name === 'icon' ||
          (prop.name === 'bind' && 'arg' in prop && prop.arg?.loc.source === 'icon'))
        const compact = props.some(prop => prop.name === 'bind' && 'arg' in prop && prop.arg?.loc.source === 'aria-label')
        const customIcon = /<(?:svg|AccountAvatar|Link)\b/.test(content)
        const componentAction = /<(?:AuthProviderIcon|OfflineIcon)\b/.test(content) && /{{.+}}/.test(content)
        if (!componentAction && !(icon && content) && !(compact && (icon || customIcon))) violations.push(location)
      }
      if (tag === 'button' && ++nativeCount > (nativeLimits[component] ?? 0)) violations.push(location)
      if (['button', 'router-link', 'RouterLink'].includes(tag) && content) {
        // 壳层与图表还会使用头像、色块、动态菜单图标和图例。
        const visual = /<(?:[A-Z]\w*|svg|img|el-icon|component|i)\b|class="theme-swatch"/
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
    edit: EditPen, delete: Delete, detail: View, preview: View, download: Download,
    search: Search, enable: CircleCheck, disable: CircleClose, publish: Promotion,
    keys: Key, assign: User, sync: Refresh, test: Connection, send: Promotion,
    read: DocumentChecked, receipts: Tickets, rotate: RefreshRight,
  })
  const dropdown = views['../src/components/ExportDropdown.vue']
  expect(dropdown).toContain('<el-button :icon="Download"')
  expect(dropdown).toContain('command="xlsx" :icon="Download"')
  expect(dropdown).toContain('command="csv" :icon="Document"')
  expect(views['../src/modules/devtools/components/CodePreviewDialog.vue']).toContain(':icon="CopyDocument"')
})
