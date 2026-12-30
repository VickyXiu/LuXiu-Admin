import { expect } from 'vitest'
import { flushPromises } from '@vue/test-utils'

/** 点击字段留白、标题、滑轨，只有滑轨改变值。最后恢复初始状态。 */
export async function checkSwitchField(control: HTMLElement) {
  const field = control.parentElement!
  const checked = () => control.getAttribute('aria-checked') === 'true'
  const initial = checked()
  expect(control.getAttribute('aria-label')).toBe(field.querySelector(':scope > span')!.textContent?.trim())
  field.click()
  await flushPromises()
  expect(checked()).toBe(initial)
  field.querySelector('span')!.click()
  await flushPromises()
  expect(checked()).toBe(initial)
  control.click()
  await flushPromises()
  expect(checked()).toBe(!initial)
  control.click()
  await flushPromises()
  expect(checked()).toBe(initial)
}
