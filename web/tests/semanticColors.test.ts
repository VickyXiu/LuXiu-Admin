import { compileStyle, parse } from 'vue/compiler-sfc'
import { palette } from '../src/appearance/palette'
import { LOGIN_THEMES } from '../src/appearance/preferences'
import source from '../src/assets/styles/palettes.css?raw'
import tokensCss from '../src/assets/styles/tokens.css?raw'
import workbench from '../src/modules/collaboration/pages/HomePage.vue?raw'
import { describe, expect, it } from 'vitest'

const overrides = [...source.matchAll(/:root\[data-theme="(\w+)"\]\[data-mode="(\w+)"\]\s*\{([^}]+)\}/g)]
const palettes = LOGIN_THEMES.flatMap(theme => (['light', 'dark'] as const).map(mode => ({
  theme, mode, css: overrides.find(([, key, kind]) => key === theme && kind === mode)?.[3] ?? '',
})))
const colors = (css: string) => Object.fromEntries(
  [...css.matchAll(/--lx-([\w-]+):\s*#([0-9a-f]{6});/g)].map(([, key, value]) => [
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
        expect(contrast(accent, bg)).toBeGreaterThanOrEqual(mode === 'dark' ? 4.5 : 2.1)
      }
    })
  }
})

describe('三种导航、折叠菜单和工作区页签', () => {
  for (const {theme, mode} of palettes) {
    it(theme + ' ' + mode + ' 的导航与页签采用同色系清亮主色并保持清晰可读', () => {
      const tokens = surfaces(mode)
      const [normal, hover, , , accentText, accentTextHover] = palette[theme][mode]
      if (mode === 'light') {
        expect([accentText, accentTextHover]).toEqual([normal, hover])
      }
      const accent = rgb(accentText)
      const rail = mode === 'light' ? rgb('#f8fafc') : tokens.surface
      const minAccent = mode === 'dark' ? 4.5 : 2.0
      expect(contrast(tokens['ink-secondary'], rail)).toBeGreaterThanOrEqual(4.5)
      expect(contrast(tokens.ink, mix(rail,tokens.ink,.05))).toBeGreaterThanOrEqual(4.5)
      expect(contrast(accent, mix(rail,accent,.12))).toBeGreaterThanOrEqual(minAccent)
      expect(contrast(mix(tokens['ink-secondary'],tokens.ink,.78), tokens.surface)).toBeGreaterThanOrEqual(4.5)
      expect(contrast(accent, mix(tokens.surface,accent,.05))).toBeGreaterThanOrEqual(minAccent)
      expect(contrast(accent, mix(tokens.surface,accent,.10))).toBeGreaterThanOrEqual(minAccent)
    })
  }
})

describe('浅深色下的校验与危险操作', () => {
  it('七种主题均包含浅色和深色', () => {
    expect(new Set(palettes.map(({ theme, mode }) => theme + mode)).size).toBe(14)
  })
  for (const { theme, mode, css } of palettes) {
    it(theme + ' ' + mode + ' 采用红色警示并保留文本对比度', () => {
      const tokens = { ...common, ...(mode === 'dark' ? dark : {}), ...colors(css) }
      const [red, green, blue] = tokens.danger
      expect(red).toBeGreaterThan(Math.max(green, blue))
      for (const bg of ['surface', 'surface-subtle', 'input-bg', 'danger-bg']) {
        expect(contrast(tokens.danger, tokens[bg]), bg).toBeGreaterThanOrEqual(4.5)
      }
      for (const bg of ['danger', 'danger-hover']) {
        expect(contrast(tokens['danger-ink'], tokens[bg]), bg).toBeGreaterThanOrEqual(4.5)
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
          expect(contrast(ink, action)).toBeGreaterThanOrEqual(4.5)
          expect(contrast(hoverInk, hover)).toBeGreaterThanOrEqual(4.5)
          expect(contrast(pressedInk, pressed)).toBeGreaterThanOrEqual(4.5)
        }
        const canvas = rgb(mode === 'dark' ? '#181818' : '#f4f7fb')
        const minAccent = mode === 'dark' ? 4.5 : 2.0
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
