import type { LoginTheme, LoginMode } from './preferences'

/** 实心控件与白底强调文字分别配色。悬停、按下未单独指定前景时沿用普通态。 */
export const accentProperties = ['accent', 'accent-hover', 'accent-active', 'accent-ink', 'accent-text', 'accent-text-hover', 'accent-ink-hover', 'accent-ink-active'] as const
type AccentColors = readonly [
  normal: string, hover: string, active: string, ink: string, text: string, textHover: string,
  hoverInk?: string, activeInk?: string,
]
export const palette: Record<LoginTheme, Record<LoginMode, AccentColors>> = {
  red: {
    light: ['#e53945', '#cf2331', '#b31926', '#ffffff', '#e53945', '#cf2331', '#ffffff', '#ffffff'],
    dark: ['#fa8587', '#ff9c9c', '#e16d73', '#260f13', '#ff9da0', '#ffbabb'],
  },
  amber: {
    light: ['#f57c20', '#dc6610', '#bd5308', '#ffffff', '#f57c20', '#dc6610', '#ffffff', '#ffffff'],
    dark: ['#eda265', '#f5b57f', '#d98949', '#261609', '#f6b67d', '#fbcba4'],
  },
  yellow: {
    light: ['#d99b00', '#bc8400', '#9c6c00', '#ffffff', '#d99b00', '#bc8400', '#ffffff', '#ffffff'],
    dark: ['#e3bf58', '#f1cf74', '#caa23a', '#221b09', '#edcc70', '#f4dc99'],
  },
  green: {
    light: ['#00a870', '#008e5d', '#00754c', '#ffffff', '#00a870', '#008e5d', '#ffffff', '#ffffff'],
    dark: ['#67c697', '#82d3ac', '#48ad80', '#0c2018', '#87d4aa', '#a9e4c6'],
  },
  celadon: {
    light: ['#00a3b4', '#008898', '#006f7d', '#ffffff', '#00a3b4', '#008898', '#ffffff', '#ffffff'],
    dark: ['#52bfb3', '#71d0c5', '#36a99f', '#071c1b', '#78d2c6', '#9bdfd5'],
  },
  sky: {
    light: ['#1677ff', '#0958d9', '#003eb3', '#ffffff', '#1677ff', '#0958d9', '#ffffff', '#ffffff'],
    dark: ['#6fb6ed', '#8cc7f4', '#539fd8', '#0b1b2b', '#91cbf4', '#b1dbfa'],
  },
  purple: {
    light: ['#7c3aed', '#6d28d9', '#5b21b6', '#ffffff', '#7c3aed', '#6d28d9', '#ffffff', '#ffffff'],
    dark: ['#b297ed', '#c4acfa', '#9f82df', '#1c122d', '#c8b0f8', '#dac7fc'],
  },
}
