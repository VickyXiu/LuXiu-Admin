import { compileStyle, parse } from 'vue/compiler-sfc'
import { accentProperties, chartFallback, palette } from '../src/appearance/palette'
import { h } from 'vue'
import { createPinia } from 'pinia'
import { flushPromises, mount } from '@vue/test-utils'
import { Button } from 'tdesign-vue-next'
import ListPagination from '../src/components/ListPagination.vue'
import baseCss from '../src/assets/styles/base.css?raw'
import recordsCss from '../src/assets/styles/records.css?raw'
import { AddIcon } from 'tdesign-icons-vue-next'
import buttonCss from 'tdesign-vue-next/es/button/style/index.css?raw'
import paginationCss from 'tdesign-vue-next/es/pagination/style/index.css?raw'
import { LOGIN_THEMES } from '../src/appearance/preferences'
import source from '../src/assets/styles/palettes.css?raw'
import tokensCss from '../src/assets/styles/tokens.css?raw'
import MenuChoices from '../src/modules/configuration/components/MenuChoices.vue'
import MenuTypeBadge from '../src/modules/configuration/components/MenuTypeBadge.vue'
import type { Menu } from '../src/modules/tenancy/composables/sessionStore'
import BooleanTag from '../src/components/BooleanTag.vue'
import StateTag from '../src/modules/oa/components/StateTag.vue'
import booleanTag from '../src/components/BooleanTag.vue?raw'
import tagCss from 'tdesign-vue-next/es/tag/style/index.css?raw'
import checkboxCss from 'tdesign-vue-next/es/checkbox/style/index.css?raw'
import menuChoices from '../src/modules/configuration/components/MenuChoices.vue?raw'
import menuBadge from '../src/modules/configuration/components/MenuTypeBadge.vue?raw'
import progress from '../src/router/progress.css?raw'
import workspaceCss from '../src/layout/workspace.css?raw'
import workbench from '../src/modules/collaboration/pages/HomePage.vue?raw'
import { describe, expect, it } from 'vitest'

const overrides = [...source.matchAll(/:root\[data-theme="(\w+)"\]\[data-mode="(\w+)"\]\s*\{([^}]+)\}/g)]
const palettes = LOGIN_THEMES.flatMap(theme => (['light', 'dark'] as const).map(mode => ({
  theme, mode, css: overrides.find(([, key, kind]) => key === theme && kind === mode)?.[3] ?? '',
})))
const colors = (css: string) => Object.fromEntries(
  [...css.matchAll(/--(?:lx-)?([\w-]+):\s*#([0-9a-f]{6});/g)].map(([, key, value]) => [
    key, value.match(/../g)!.map(channel => parseInt(channel, 16)),
  ]),
)
const common = colors(source.match(/:root\s*\{([^}]+)\}/)![1])
const dark = colors(source.match(/:root\[data-mode="dark"\]\s*\{([^}]+)\}/)![1])
const rgb = (hex: string) => hex.slice(1).match(/../g)!.map(channel => parseInt(channel, 16))
const mix = (base: number[], tint: number[], amount: number) =>
  base.map((channel, i) => channel * (1 - amount) + tint[i] * amount)
const surfaces = (mode: string) => mode === 'dark' ? dark : common

function contrast(fg: number[], bg: number[]) {
  function luminance(rgb: number[]) {
    return rgb.reduce((sum, value, i) => {
      const x = value / 255
      return sum + [0.2126, 0.7152, 0.0722][i] * (x <= 0.04045 ? x / 12.92 : ((x + 0.055) / 1.055) ** 2.4)
    }, 0.05)
  }
  const x = luminance(fg)
  const y = luminance(bg)
  return Math.max(x, y) / Math.min(x, y)
}

describe('平台概览和企业工作台共用欢迎条', () => {
  it('文字与链接只使用当前主题的强调色及中性文字色', () => {
    expect(workbench).toContain('--work-link:var(--accent)')
    expect(workbench).toContain('color-mix(in srgb,var(--accent) 6%,var(--panel))')
  })
  for (const { theme, mode } of palettes) {
    it(theme + ' ' + mode + ' 的欢迎条文字与链接在渐变两端均保持可读', () => {
      const tokens = surfaces(mode)
      const accent = rgb(palette[theme][mode][4])
      const glow = mix(tokens.surface, accent, .06)
      for (const bg of [tokens.surface, glow]) {
        for (const text of [tokens.ink, tokens['ink-secondary']]) {
          expect(contrast(text, bg)).toBeGreaterThanOrEqual(4.5)
        }
        expect(contrast(accent, bg)).toBeGreaterThanOrEqual(4.5)
      }
    })
  }
})

describe('三种导航、折叠菜单和工作区页签', () => {
  for (const {theme, mode} of palettes) {
    it(theme + ' ' + mode + ' 的导航与页签采用同色系清亮主色并保持清晰可读', () => {
      const tokens = surfaces(mode)
      const [normal, , , , accentText, hoverText] = palette[theme][mode]
      if (mode === 'light') {
        // 同色系文字保留主色的通道顺序，同时在浅底菜单和选中态保持足够对比。
        const order = (hex:string) => rgb(hex).map((_, i) => i).sort((a,b) => rgb(hex)[b]-rgb(hex)[a])
        expect(order(accentText)).toEqual(order(normal))
      }
      const accent = rgb(accentText)
      const rail = mode === 'light' ? rgb('#f8fafc') : tokens.surface
      const minAccent = 4.5
      expect(contrast(tokens['ink-secondary'], rail)).toBeGreaterThanOrEqual(4.5)
      expect(contrast(tokens.ink, mix(rail,tokens.ink,.05))).toBeGreaterThanOrEqual(4.5)
      expect(contrast(accent, mix(rail,accent,.12))).toBeGreaterThanOrEqual(minAccent)
      expect(contrast(mix(tokens['ink-secondary'],tokens.ink,.78), tokens.surface)).toBeGreaterThanOrEqual(4.5)
      expect(contrast(accent, mix(tokens.surface,accent,.05))).toBeGreaterThanOrEqual(minAccent)
      const selectedTab = mix(tokens.surface,accent,.10)
      expect(contrast(accent, selectedTab)).toBeGreaterThanOrEqual(minAccent)
      expect(contrast(rgb(hoverText),mix(selectedTab,rgb(normal),.12))).toBeGreaterThanOrEqual(minAccent)
    })
  }
})

describe('浅深色下的校验与危险操作', () => {
  it('浅色状态色保持明亮，图表样式就绪前后的成功和失败色一致', () => {
    const light = {
      good: '#10b981', warning: '#fa8c16', danger: '#f53f3f', 'danger-hover': '#e03131',
      info: '#2563eb', violet: '#8b5cf6', cyan: '#06b6d4', indigo: '#6366f1',
    }
    for (const [key, hex] of Object.entries(light)) expect(common[key], key).toEqual(rgb(hex))
    for (const mode of ['light', 'dark'] as const) {
      expect(rgb(chartFallback[mode].good)).toEqual(surfaces(mode).good)
      expect(rgb(chartFallback[mode].bad)).toEqual(surfaces(mode).danger)
    }
  })
  it('七种主题均包含浅色和深色', () => {
    expect(new Set(palettes.map(({ theme, mode }) => theme + mode)).size).toBe(14)
  })
  for (const { theme, mode, css } of palettes) {
    it(theme + ' ' + mode + ' 采用红色警示并保留文本对比度', () => {
      const tokens = { ...common, ...(mode === 'dark' ? dark : {}), ...colors(css) }
      const [red, green, blue] = tokens.danger
      expect(red).toBeGreaterThan(Math.max(green, blue))
      if (mode === 'light') {
        expect(tokens['danger-ink']).toEqual(rgb('#ffffff'))
        expect(tokens.danger).not.toEqual(rgb(palette[theme].light[0]))
        expect(contrast(tokens['danger-hover'], tokens.surface)).toBeGreaterThan(contrast(tokens.danger, tokens.surface))
      }
      for (const bg of ['surface', 'surface-subtle', 'input-bg', 'danger-bg']) {
        expect(contrast(tokens.danger, tokens[bg]), bg).toBeGreaterThanOrEqual(mode === 'light' ? 3 : 4.5)
      }
      for (const bg of ['danger', 'danger-hover']) {
        expect(contrast(tokens['danger-ink'], tokens[bg]), bg).toBeGreaterThanOrEqual(mode === 'light' ? 3.5 : 4.5)
      }
    })
  }
})

describe('全站共用中性表面和交互强调色', () => {
  it('七种浅色主操作色按普通、悬停和按下三态驱动品牌令牌，文字强调单独取色', () => {
    const expected = {
      sky: ['#1677ff', '#0958d9', '#003eb3'],
      red: ['#e53945', '#cf2331', '#b31926'],
      amber: ['#f57c20', '#dc6610', '#bd5308'],
      yellow: ['#d99b00', '#bc8400', '#9c6c00'],
      green: ['#00a870', '#008e5d', '#00754c'],
      celadon: ['#00a3b4', '#008898', '#006f7d'],
      purple: ['#7c3aed', '#6d28d9', '#5b21b6'],
    }
    for (const theme of LOGIN_THEMES) {
      const [normal, hover, pressed, ink, , , hoverInk, activeInk] = palette[theme].light
      expect([normal, hover, pressed]).toEqual(expected[theme])
      expect([ink, hoverInk, activeInk], theme + ' 实心主按钮的文字与图标始终保持纯白')
        .toEqual(['#ffffff', '#ffffff', '#ffffff'])
    }
    expect(tokensCss).toContain('--td-brand-color: var(--lx-accent)')
    expect(tokensCss).toContain('color: var(--lx-accent-ink)')
    expect(tokensCss).toContain('color: var(--lx-accent-ink-hover)')
    expect(tokensCss).toContain('color: var(--lx-accent-ink-active)')
    expect(tokensCss).toContain('color: var(--lx-accent-text)')
  })
  it('主题只能改变强调色与插画，不能覆盖公共表面、输入框、边线和文本', () => {
    expect(common.surface).toEqual(rgb('#ffffff'))
    expect(dark.surface).toEqual(rgb('#242424'))
    for (const [, , , css] of overrides) {
      expect(css).not.toMatch(/--lx-(surface|input|border|ink)(-|:)/)
    }
  })
  for (const theme of LOGIN_THEMES) {
    for (const mode of ['light', 'dark'] as const) {
      it(theme + ' ' + mode + ' 的链接、选中项和深色实心按钮文字对比度不低于 4.5', () => {
        const [action, hover, pressed, ink, text, textHover, hoverInk = ink, pressedInk = ink] =
          palette[theme][mode].map(color => rgb(color!))
        const tokens = surfaces(mode)
        if (mode === 'dark') {
          expect([ink,hoverInk,pressedInk]).toEqual(Array(3).fill(rgb('#ffffff')))
          expect(contrast(ink, action)).toBeGreaterThanOrEqual(4.5)
          expect(contrast(hoverInk, hover)).toBeGreaterThanOrEqual(4.5)
          expect(contrast(pressedInk, pressed)).toBeGreaterThanOrEqual(4.5)
        }
        expect(contrast(tokens['input-disabled-ink'],tokens['input-disabled-bg'])).toBeGreaterThanOrEqual(4.5)
        const canvas = rgb(mode === 'dark' ? '#181818' : '#f4f7fb')
        const minAccent = 4.5
        for (const bg of [canvas, tokens.surface, tokens['surface-subtle'], tokens['input-bg']]) {
          for (const fg of [tokens.ink, tokens['ink-secondary']]) {
            expect(contrast(fg, bg)).toBeGreaterThanOrEqual(4.5)
          }
          for (const fg of [text, textHover]) {
            expect(contrast(fg, bg)).toBeGreaterThanOrEqual(minAccent)
          }
          const selected = mix(bg, action, mode === 'dark' ? .16 : .10)
          expect(contrast(text, selected)).toBeGreaterThanOrEqual(minAccent)
        }
      })
    }
  }
})

describe('侧栏局部深色与 TDesign 控件', () => {
  it('keeps the rail, foot and teleported flyout readable in every light palette', () => {
    const local = workspaceCss.split('[data-mode=light]:has(.workspace-sidebar.dark-sidebar.is-rail) .group-fly {')[1].split('}')[0]
    const token = (name:string) => rgb(local.match(new RegExp('--'+name+':\\s*(#[0-9a-f]{6})'))![1])
    expect(local).toContain('--accent:color-mix(in srgb,var(--lx-accent) 40%,white)')
    for (const theme of LOGIN_THEMES) {
      const active = mix(rgb('#ffffff'),rgb(palette[theme].light[0]),.4)
      for (const bg of [token('td-bg-color-container'),token('panel'),token('hover')]) {
        for (const fg of ['ink','text','muted','quiet']) expect(contrast(token(fg),bg)).toBeGreaterThanOrEqual(4.5)
        expect(contrast(active,mix(bg,active,.12))).toBeGreaterThanOrEqual(4.5)
      }
    }
  })
  it('keeps TDesign primary labels, icons and selected page numbers white across dark palette changes', () => {
    const root = document.documentElement
    const previous = root.getAttribute('theme-mode')
    root.setAttribute('theme-mode','dark')
    const style = document.createElement('style')
    const variables = document.createElement('style')
    style.textContent = [buttonCss, paginationCss, tokensCss, baseCss.replace(/@import [^;]*;/g,''), recordsCss].join('\n')
    document.head.append(style,variables)
    const view = mount({
      render: () => h('section', [
        h(Button,{theme:'primary'},{icon:()=>h(AddIcon),default:()=>'Add'}),
        h(ListPagination,{total:80,size:10,page:2,fixedSize:true,jumper:false,pagination:{defaultSize:10,maxSize:100,sizes:[10,20]}}),
      ]),
    }, { attachTo: document.body, global: { plugins: [createPinia()] } })
    try {
      const button = view.get('.t-button--theme-primary.t-button--variant-base')
      const current = view.get('.t-pagination__number.t-is-current')
      for (const theme of LOGIN_THEMES) {
        const values = palette[theme].dark
        variables.textContent = ':root{' + accentProperties.map((key,i)=>'--lx-'+key+':'+(values[i] ?? values[3])).join(';') + '}'
        for (const el of [button, current]) {
          const computed = getComputedStyle(el.element)
          expect(computed.color, theme + ' ' + el.classes()[0]).toBe('rgb(255, 255, 255)')
          expect(computed.backgroundColor, theme).toBe('rgb(' + rgb(values[0]).join(', ') + ')')
        }
        expect(getComputedStyle(button.get('.t-icon').element).color,theme).toBe('rgb(255, 255, 255)')
      }
    } finally {
      view.unmount()
      variables.remove()
      style.remove()
      if (previous == null) root.removeAttribute('theme-mode')
      else root.setAttribute('theme-mode',previous)
    }
  })
  it('scopes foregrounds to solid brand controls, and shares form focus, floating layers and progress tokens', () => {
    for (const name of ['t-switch.t-is-checked','t-pagination__number','t-checkbox__input','t-radio-group--primary-filled','t-tag--primary.t-tag--dark','t-progress--over-ten']) {
      expect(tokensCss).toContain('.'+name)
    }
    expect(tokensCss).toContain('--td-text-color-anti: var(--lx-accent-ink)')
    expect(tokensCss).toContain('--td-brand-color-focus: var(--lx-accent-ring)')
    expect(source).toContain('--lx-accent-focus: var(--lx-accent-text)')
    expect(tokensCss).toMatch(/\.t-input--focused,.t-input:focus,.t-textarea__inner:focus\) \{\s*--td-brand-color: var\(--lx-accent-focus\)/)
    expect(tokensCss).toMatch(/\.t-button--theme-primary\.t-is-disabled:not\(\.t-button--ghost\) \{\s*color: var\(--lx-input-disabled-ink\)/)
    expect(workspaceCss).toMatch(/\.sheet :is\(\.sheet-refresh,\.sheet-x\):is\(:hover,:focus-visible\) \{[^}]*color: var\(--lx-accent-text-hover\)/)
    expect(tokensCss).toContain('--td-bg-color-container: var(--panel)')
    expect(tokensCss).toContain('--td-bg-color-specialcomponent: var(--lx-input-bg)')
    expect(tokensCss).toContain('--td-scroll-track-color: var(--panel)')
    expect(tokensCss).toContain('--td-scrollbar-color: var(--thumb)')
    expect(progress).toContain('background: var(--td-brand-color)')
    expect(menuChoices).toContain('--td-brand-color: var(--check-success)')
    expect(menuChoices).toMatch(/\.action-pill\.t-is-checked \{[^}]*background:[^;]*--tag-success[^}]*border-color:[^;]*--tag-success/)
    expect(menuChoices).toMatch(/\.action-pill:not\(\.t-is-disabled\):hover[^}]*border-color: var\(--tag-success\)/)
    expect(menuBadge).not.toMatch(/OfflineIcon|#[\da-f]{6}/i)
  })
  it('shares medium outlined tags between flags and categories and never coerces missing values to No', () => {
    expect(booleanTag).toContain('variant="light-outline"')
    expect(booleanTag).not.toContain('size="small"')
    expect(recordsCss).not.toContain('.table-badge')
    const rule = tokensCss.match(/\.t-tag\.t-tag--light-outline \{[^}]+\}/)![0]
    for (const prop of ['--td-comp-size-xs','--td-comp-paddingLR-m','--td-font-size-body-small','--td-line-height-body-small']) {
      expect(rule).toContain(`var(${prop})`)
    }
    expect(rule).toContain('height: auto')
    expect(rule).toContain('border-radius: 4px')
    expect(rule).toContain('border-color: color-mix(in srgb, currentColor 18%, transparent)')
    expect(rule).toContain('background-color: color-mix(in srgb, var(--tag-color) 8%, var(--panel))')
    expect(tokensCss).toContain('var(--tag-color) 4%, var(--panel)')
    expect(tokensCss).toContain('var(--border) 60%, transparent)')
    const view = mount(BooleanTag,{props:{value:null}})
    expect(view.text()).toBe('—')
    expect(view.find('.t-tag').exists()).toBe(false)
    view.unmount()
  })
  it.each([['RUNNING','primary'],['PENDING','primary'],['APPROVED','success'],['RETURNED','warning'],
    ['REJECTED','danger'],['CANCELLED','default']])('uses a distinct OA state tone for %s', (state,theme)=>{
    const tag = mount(StateTag,{props:{state}})
    try {
      expect(tag.classes()).toContain('t-tag--'+theme)
      if (theme==='primary') expect(tag.attributes('data-tone')).toBe('info')
    } finally { tag.unmount() }
  })
  it('keeps five distinct menu types and separates action controls from route selection in all 14 palettes', async () => {
    const root = document.documentElement
    const { theme, mode } = root.dataset
    const styles = document.createElement('style')
    const vars = document.createElement('style')
    const scoped = (component: object, raw: string) => compileStyle({
      filename: 'menus.vue', source: parse(raw).descriptor.styles[0].content,
      id: Reflect.get(component, '__scopeId'), scoped: true,
    }).code
    styles.textContent = [buttonCss, checkboxCss, tagCss, source, tokensCss, recordsCss, scoped(MenuChoices,menuChoices)].join('\n')
    document.head.append(styles,vars)
    const node = (menuType: Menu['menuType'], children: Menu[] = []): Menu => ({
      id:menuType, code:menuType, title:menuType, menuType, children, sortNo:0, visible:true, superAdminOnly:false,
    })
    const menus = [node('GROUP',[node('ROUTE',[node('BUTTON')]),node('REPORT'),node('EXTERNAL')])]
    const view = mount(MenuChoices,{ attachTo:document.body, props:{ menus, modelValue:['GROUP','ROUTE','BUTTON'] },
      global:{ plugins:[createPinia()], stubs:{OfflineIcon:true} } })
    const restriction = mount(BooleanTag,{ attachTo:document.body, props:{value:true, warning:true} })
    const style = (selector:string) => getComputedStyle(view.get(selector).element)
    try {
      await flushPromises()
      for (const entry of palettes) {
        const values = palette[entry.theme][entry.mode]
        root.dataset.theme = entry.theme
        root.dataset.mode = entry.mode
        vars.textContent = `:root { --accent: ${values[4]}; --action: ${values[0]}; --td-brand-color: ${values[0]}; --lx-accent-ink: ${values[3]} }`
        const context = entry.theme + ' ' + entry.mode
        const types = ['GROUP','ROUTE','BUTTON','REPORT','EXTERNAL']
        const tones = types.map(key => {
          const tag = view.get(`.menu-type-badge[data-type="${key}"]`)
          expect(tag.classes()).toContain('t-tag--light-outline')
          expect(tag.find('svg').exists()).toBe(false)
          return getComputedStyle(tag.element).getPropertyValue('--tag-color').trim()
        })
        const rootCss = getComputedStyle(root)
        const token = (name:string) => rootCss.getPropertyValue('--'+name).trim()
        expect(tones,context).toEqual(['warning','info','success','violet','sky'].map(tone => token('tag-'+tone)))
        expect(new Set(tones).size,context).toBe(5)
        expect(rgb(tones[0])[1]).toBeGreaterThan(rgb(tones[0])[2])
        const flag = getComputedStyle(restriction.element).getPropertyValue('--tag-color').trim()
        expect(flag).toBe(token('tag-flag'))
        const tagColors = [...tones, flag, token('tag-danger')]
        expect(new Set(tagColors).size, context).toBe(7)
        for (const text of tagColors) {
          const background = mix(surfaces(entry.mode).surface,rgb(text),.08)
          expect(contrast(rgb(text),background),context+' '+text).toBeGreaterThanOrEqual(entry.mode==='light' ? 3 : 4.5)
        }
        const button = rgb(token('check-success'))
        expect(contrast(rgb('#ffffff'),button)).toBeGreaterThanOrEqual(entry.mode === 'light' ? 3 : 4.5)
        expect(contrast(button,surfaces(entry.mode).surface)).toBeGreaterThanOrEqual(3)
        const buttonFill = 'rgb(' + button.join(', ') + ')'
        expect(style('.action-pill .t-checkbox__input').backgroundColor,context).toBe(buttonFill)
        expect(style('.node .t-checkbox__input').backgroundColor,context).toBe('rgb(' + rgb(values[0]).join(', ') + ')')
        expect(style('.row-batch').color,context).toBe(style('.action-pill .choice-text').color)
        expect(style('.row-batch').color,context).toBe('rgb(' + rgb(token('tag-success')).join(', ') + ')')
      }
    } finally {
      view.unmount()
      restriction.unmount()
      styles.remove()
      vars.remove()
      if (theme == null) delete root.dataset.theme
      else root.dataset.theme = theme
      if (mode == null) delete root.dataset.mode
      else root.dataset.mode = mode
    }
  })
})

it('全局样式、组件与打印框架仅使用四像素间距和标准字重', () => {
  const styles = import.meta.glob<string>(['../src/**/*.css', '../src/**/*.vue'], {
    query:'?raw', import:'default', eager:true,
  })
  const failures: string[] = []
  for (const [filename, raw] of Object.entries(styles)) {
    const source = filename.endsWith('.vue')
      ? parse(raw,{ filename }).descriptor.styles.map(block=>block.content).join('\n')
      : raw
    if (!source.trim()) continue
    const result = compileStyle({ filename, source, id:'theme-audit', trim:false })
    expect(result.errors, filename).toEqual([])
    result.rawResult!.root.walkDecls(({ prop, value }) => {
      const spacing = /^(?:gap|row-gap|column-gap|(?:scroll-)?(?:margin|padding)(?:-|$))/.test(prop)
      if (spacing && [...value.matchAll(/(-?[\d.]+)px/g)].some(([, px]) => Number(px) % 4 !== 0)) {
        failures.push(filename + ' ' + prop + ' ' + value)
      }
      if (/^font(?:-weight)?$/.test(prop) && /\b(?![4-7]00)\d{3}\b/.test(value)) {
        failures.push(filename + ' ' + prop + ' ' + value)
      }
    })
  }
  expect(styles['../src/layout/workspace.css']).toContain('.workspace-header')
  expect(styles['../src/modules/reporting/styles/printFrame.css']).toContain('#tools')
  expect(workbench).toMatch(/\.workbench b\s*\{\s*font-weight:\s*[4-7]00\b/)
  expect(failures).toEqual([])
})
