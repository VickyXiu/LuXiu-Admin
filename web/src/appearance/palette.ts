import type { LoginTheme, LoginMode } from './preferences'

/** 主操作填色与文字强调色分开配置，浅色使用白色按钮前景，暗色使用相应色相的深色前景。 */
export const accentProperties = ['accent', 'accent-hover', 'accent-active', 'accent-ink', 'accent-text', 'accent-text-hover'] as const
type AccentColors = readonly [normal: string, hover: string, active: string, ink: string, text: string, textHover: string]
export const palette: Record<LoginTheme, Record<LoginMode, AccentColors>> = {
  red: {
    light: ['#c53844', '#ac2b39', '#942331', '#ffffff', '#af2633', '#951e2b'],
    dark: ['#fa8587', '#ff9c9c', '#e16d73', '#260f13', '#ff9da0', '#ffbabb'],
  },
  amber: {
    light: ['#a95116', '#93420e', '#7b360c', '#ffffff', '#93400d', '#783209'],
    dark: ['#eda265', '#f5b57f', '#d98949', '#261609', '#f6b67d', '#fbcba4'],
  },
  yellow: {
    light: ['#886911', '#745609', '#614704', '#ffffff', '#705504', '#5e4503'],
    dark: ['#e3bf58', '#f1cf74', '#caa23a', '#221b09', '#edcc70', '#f4dc99'],
  },
  green: {
    light: ['#23764c', '#1b653f', '#155536', '#ffffff', '#19643d', '#115330'],
    dark: ['#67c697', '#82d3ac', '#48ad80', '#0c2018', '#87d4aa', '#a9e4c6'],
  },
  celadon: {
    light: ['#04766e', '#04645f', '#06534f', '#ffffff', '#06625c', '#064f4b'],
    dark: ['#52bfb3', '#71d0c5', '#36a99f', '#071c1b', '#78d2c6', '#9bdfd5'],
  },
  sky: {
    light: ['#176dae', '#125e9b', '#0f5085', '#ffffff', '#105d99', '#0b4d82'],
    dark: ['#6fb6ed', '#8cc7f4', '#539fd8', '#0b1b2b', '#91cbf4', '#b1dbfa'],
  },
  purple: {
    light: ['#7651bd', '#6542aa', '#52358e', '#ffffff', '#6640aa', '#51328f'],
    dark: ['#b297ed', '#c4acfa', '#9f82df', '#1c122d', '#c8b0f8', '#dac7fc'],
  },
}
