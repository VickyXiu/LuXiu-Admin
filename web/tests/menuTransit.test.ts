import { expect, it } from 'vitest'
import { headingToPanel } from '../src/layout/floating'

const point = (clientX: number, clientY: number) => ({ clientX, clientY })

it('保留斜跨相邻菜单进入子层的路径，垂直切换、远离和越过子层时不延迟', () => {
  const right = { left: 292, right: 505, top: 215, bottom: 350 }
  expect(headingToPanel(point(231, 257), point(248, 263), right)).toBe(true)
  expect(headingToPanel(point(248, 230), point(248, 263), right)).toBe(false)
  expect(headingToPanel(point(255, 238), point(248, 263), right)).toBe(false)
  expect(headingToPanel(point(243, 231), point(248, 263), right)).toBe(false)
})

it('向左弹出和短屏向上避让时仍以真实子层矩形为准', () => {
  const left = { left: 24, right: 237, top: 12, bottom: 260 }
  expect(headingToPanel(point(360, 260), point(320, 239), left)).toBe(true)
  expect(headingToPanel(point(300, 200), point(320, 220), left)).toBe(false)
})
