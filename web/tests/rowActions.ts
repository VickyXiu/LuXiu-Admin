import { openPopup } from './controlQueries'
import { Dropdown, DropdownItem } from 'tdesign-vue-next'
import { flushPromises, type DOMWrapper, type VueWrapper } from '@vue/test-utils'
import ExportDropdown from '../src/components/ExportDropdown.vue'

export async function chooseFormat(view: VueWrapper, label: string) {
  const menu = view.getComponent(ExportDropdown)
  await openPopup(menu.get('button'), () => menu.findComponent(DropdownItem).exists())
  const item = menu.findAllComponents(DropdownItem).find(entry => entry.text() === label)
  if (!item) throw new Error('Missing download format: ' + label)
  await item.trigger('click')
  await flushPromises()
}

export function actionName(button: DOMWrapper<Element>) {
  return button.attributes('aria-label') || button.text()
}

// 下拉弹层会 teleport 到 body，通过行内的组件树定位，避免点到其他行的同名动作。
export async function moreItem(view: VueWrapper, label: string, row = 0) {
  const dropdown = view.findAllComponents(Dropdown).filter(d => d.find('.row-more').exists())[row]
  if (!dropdown) throw new Error('Missing row menu: ' + label)
  await openPopup(dropdown.get('.row-more'), () => dropdown.findComponent(DropdownItem).exists())
  const item = dropdown.findAllComponents(DropdownItem).find(entry => entry.text() === label)
  if (!item) throw new Error('Missing menu item: ' + label)
  return item
}

export async function clickAction(view: VueWrapper, label: string, row = 0) {
  const visible = view.findAll('button').find(btn => actionName(btn) === label)
  const action = visible ?? await moreItem(view,label,row)
  await action.trigger('click')
  await flushPromises()
}
