import type { LoginTheme, LoginMode } from './preferences'

/** 主操作填色与文字强调色分开配置，亮黄和天蓝按钮使用深色前景。 */
export const accentProperties = ['accent', 'accent-hover', 'accent-active', 'accent-ink', 'accent-text', 'accent-text-hover'] as const
type AccentColors = readonly [normal: string, hover: string, active: string, ink: string, text: string, textHover: string]
export const palette: Record<LoginTheme, Record<LoginMode, AccentColors>> = {
  red: {
    light: ['#bd3431', '#a12725', '#871918', '#ffffff', '#ad2523', '#8b1715'],
    dark: ['#ff8379', '#ffa294', '#ee6258', '#1b0302', '#ff9188', '#ffb4ad'],
  },
  amber: {
    light: ['#a65b21', '#8d4b18', '#733c11', '#fffdf9', '#884415', '#713509'],
    dark: ['#e59a54', '#eeac6e', '#cf843d', '#1a1006', '#f0b278', '#f7cba2'],
  },
  yellow: {
    light: ['#efca32', '#e7b917', '#dea608', '#292000', '#755800', '#583f00'],
    dark: ['#ffde59', '#ffe97c', '#efc61a', '#302800', '#ffe261', '#ffe866'],
  },
  green: {
    light: ['#29732e', '#1b5d22', '#134d17', '#ffffff', '#236528', '#145715'],
    dark: ['#72d96d', '#88e881', '#31af33', '#041904', '#83e87c', '#aff5ad'],
  },
  celadon: {
    light: ['#1b6b63', '#145750', '#0e433e', '#ffffff', '#1b6b63', '#145750'],
    dark: ['#47c5b4', '#60d1c1', '#32ae9d', '#041917', '#60d1c1', '#8be0d4'],
  },
  sky: {
    light: ['#7cc4f5', '#64b7f0', '#50a8e6', '#0b2438', '#115887', '#0e466e'],
    dark: ['#58b2ec', '#70bff1', '#3fa0df', '#061421', '#7cc4f5', '#a1d6f8'],
  },
  purple: {
    light: ['#8b31a8', '#742489', '#5d136e', '#ffffff', '#8b31a8', '#481358'],
    dark: ['#d989f1', '#e7a0ff', '#c462e3', '#140419', '#e9a6fd', '#f2c7ff'],
  },
}
