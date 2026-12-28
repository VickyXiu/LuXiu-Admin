import { expect } from 'vitest'
import { flushPromises } from '@vue/test-utils'

/** 点击字段留白、标题、滑轨，只有滑轨改变值。最后恢复初始状态。 */
export async function checkSwitchField(input: HTMLInputElement) {
  const control = input.closest<HTMLElement>('.el-switch')!
  const field = control.parentElement!
  const initial = input.checked
  expect(input.labels).toHaveLength(0)
  expect(input.getAttribute('aria-label')).toBe(field.querySelector(':scope > span')!.textContent?.trim())
  field.click()
  await flushPromises()
  expect(input.checked).toBe(initial)
  field.querySelector('span')!.click()
  await flushPromises()
  expect(input.checked).toBe(initial)
  const track = control.querySelector<HTMLElement>('.el-switch__core')!
  track.click()
  await flushPromises()
  expect(input.checked).toBe(!initial)
  track.click()
  await flushPromises()
  expect(input.checked).toBe(initial)
}
