import type { LoginTheme, LoginMode } from './preferences'

/** 实心控件与白底强调文字分别配色。悬停、按下未单独指定前景时沿用普通态。 */
export const accentProperties = ['accent', 'accent-hover', 'accent-active', 'accent-ink', 'accent-text', 'accent-text-hover', 'accent-ink-hover', 'accent-ink-active'] as const
type AccentColors = readonly [
  normal: string, hover: string, active: string, ink: string, text: string, textHover: string,
  hoverInk?: string, activeInk?: string,
]
// Canvas 初始化早于文档样式时沿用全局明暗色板，样式就绪后由 CSS 变量接管。
export const chartFallback = {
  light: { good:'#10b981', bad:'#f53f3f', ink:'#1d2129', muted:'#606671', panel:'#ffffff', border:'#e4e7ee' },
  dark: { good:'#72daba', bad:'#ffa6a8', ink:'#f3f4f6', muted:'#b3b3b3', panel:'#242424', border:'#393939' },
} as const

export const palette: Record<LoginTheme, Record<LoginMode, AccentColors>> = {
  red: {
    light: ['#e53945', '#cf2331', '#b31926', '#ffffff', '#bb2230', '#a11625', '#ffffff', '#ffffff'],
    dark: ['#be283a', '#d12d3d', '#a51d2f', '#ffffff', '#ff9da0', '#ffbabb'],
  },
  amber: {
    light: ['#f57c20', '#dc6610', '#bd5308', '#ffffff', '#a24704', '#873900', '#ffffff', '#ffffff'],
    dark: ['#ad4d0b', '#bc570e', '#933f09', '#ffffff', '#f6b67d', '#fbcba4'],
  },
  yellow: {
    light: ['#d99b00', '#bc8400', '#9c6c00', '#ffffff', '#805900', '#684900', '#ffffff', '#ffffff'],
    dark: ['#926800', '#9b6e00', '#7e5800', '#ffffff', '#edcc70', '#f4dc99'],
  },
  green: {
    light: ['#00a870', '#008e5d', '#00754c', '#ffffff', '#006c49', '#005539', '#ffffff', '#ffffff'],
    dark: ['#007856', '#00845d', '#006748', '#ffffff', '#87d4aa', '#a9e4c6'],
  },
  celadon: {
    light: ['#00a3b4', '#008898', '#006f7d', '#ffffff', '#006a77', '#00535e', '#ffffff', '#ffffff'],
    dark: ['#007583', '#007f8c', '#006573', '#ffffff', '#78d2c6', '#9bdfd5'],
  },
  sky: {
    light: ['#1677ff', '#0958d9', '#003eb3', '#ffffff', '#0958ce', '#0644a5', '#ffffff', '#ffffff'],
    dark: ['#1360ce', '#176adf', '#104fac', '#ffffff', '#91cbf4', '#b1dbfa'],
  },
  purple: {
    light: ['#7c3aed', '#6d28d9', '#5b21b6', '#ffffff', '#7130d9', '#5921b0', '#ffffff', '#ffffff'],
    dark: ['#7536cf', '#8242dd', '#6027b8', '#ffffff', '#c8b0f8', '#dac7fc'],
  },
}
