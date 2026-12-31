import { init, use, type ComposeOption } from 'echarts/core'
import {
  BarChart, GaugeChart, LineChart, PieChart,
  type BarSeriesOption, type GaugeSeriesOption, type LineSeriesOption, type PieSeriesOption,
} from 'echarts/charts'
import {
  GridComponent, LegendComponent, TooltipComponent,
  type GridComponentOption, type LegendComponentOption, type TooltipComponentOption,
} from 'echarts/components'
import { CanvasRenderer } from 'echarts/renderers'

use([GaugeChart, PieChart, BarChart, LineChart, TooltipComponent, LegendComponent, GridComponent, CanvasRenderer])

export { init }
export type ChartOption = ComposeOption<
  GaugeSeriesOption | PieSeriesOption | BarSeriesOption | LineSeriesOption |
  TooltipComponentOption | LegendComponentOption | GridComponentOption
>
export interface ChartPalette {
  accent: string
  good: string
  bad: string
  ink: string
  muted: string
  border: string
  panel: string
}
