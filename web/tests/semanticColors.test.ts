import { palette } from '../src/appearance/palette'
import { LOGIN_THEMES, type LoginMode } from '../src/appearance/preferences'
import source from '../src/assets/styles/palettes.css?raw'
import { describe, expect, it } from 'vitest'

const palettes = [...source.matchAll(/:root\[data-theme="(\w+)"\]\[data-mode="(\w+)"\]\s*\{([^}]+)\}/g)]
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

describe('平台概览和企业工作台共用横幅', () => {
  const soft = new Map([...source.matchAll(/:root\[data-theme="(\w+)"\]\[data-mode="light"\] \.panorama\s*\{([^}]+)\}/g)]
    .map(([, theme, css]) => [theme, css]))
  it('七套浅色横幅均有单独的浅色风景主题', () => {
    expect(soft.size).toBe(7)
  })
  for (const [, theme, mode, css] of palettes) {
    it(theme + ' ' + mode + ' 的指标文字和悬停色在横幅底色上均保持可读', () => {
      const tokens = surfaces(mode)
      const accent = rgb(palette[theme as keyof typeof palette][mode as LoginMode][4])
      const art = mode === 'light' ? soft.get(theme)! : css
      const base = colors(art.replaceAll('--art-', '--lx-')).base
      const hover = tokens.ink.map((channel, index) => channel * .6 + accent[index] * .4)
      for (const text of [tokens.ink, hover]) {
        expect(contrast(text, base)).toBeGreaterThanOrEqual(4.5)
      }
    })
  }
})

describe('浅深色下的校验与危险操作', () => {
  it('七种主题均包含浅色和深色', () => {
    expect(new Set(palettes.map(([, theme, mode]) => theme + mode)).size).toBe(14)
  })
  for (const [, theme, mode, css] of palettes) {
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
  it('主题只能改变强调色与插画，不能覆盖公共表面、输入框、边线和文本', () => {
    expect(common.surface).toEqual(rgb('#ffffff'))
    expect(dark.surface).toEqual(rgb('#151820'))
    for (const [, , , css] of palettes) {
      expect(css).not.toMatch(/--lx-(surface|input|border|ink)(-|:)/)
    }
  })
  for (const theme of LOGIN_THEMES) {
    for (const mode of ['light', 'dark'] as const) {
      it(theme + ' ' + mode + ' 的按钮、链接和选中项文字对比度不低于 4.5', () => {
        const [action, hover, pressed, ink, text, textHover] = palette[theme][mode].map(rgb)
        const tokens = surfaces(mode)
        for (const bg of [action, hover, pressed]) expect(contrast(ink, bg)).toBeGreaterThanOrEqual(4.5)
        for (const bg of [tokens.surface, tokens['surface-subtle'], tokens['input-bg']]) {
          for (const fg of [tokens.ink, tokens['ink-secondary'], text, textHover]) {
            expect(contrast(fg, bg)).toBeGreaterThanOrEqual(4.5)
          }
          const selected = mix(bg, action, mode === 'dark' ? .16 : .10)
          expect(contrast(text, selected)).toBeGreaterThanOrEqual(4.5)
        }
      })
    }
  }
})
