import { afterEach, onTestFinished, vi } from 'vitest'
import { nextTick } from 'vue'
import type { DOMWrapper, VueWrapper } from '@vue/test-utils'
import { Select, Table, type TdOptionProps } from 'tdesign-vue-next'

/** 下拉菜单延迟挂载，直接检查交给组件库的当前选项。 */
export function selectOptions(view: Pick<VueWrapper, 'getComponent'>) {
  return (view.getComponent(Select).props('options') ?? []) as TdOptionProps[]
}

export function tableColumn(view: Pick<VueWrapper, 'getComponent'>, key: string) {
  const column = view.getComponent(Table).props('columns')?.find(column => column.colKey === key)
  if (!column) throw new Error('Missing column ' + key)
  return column
}

/** jsdom 没有 Clipboard API，核对 VueUse 离线回退实际选中的文本。 */
export function mockClipboardCopy() {
  const writeText = vi.fn()
  const previous = Object.getOwnPropertyDescriptor(document, 'execCommand')
  onTestFinished(() => {
    if (previous) Object.defineProperty(document, 'execCommand', previous)
    else Reflect.deleteProperty(document, 'execCommand')
  })
  Object.defineProperty(document, 'execCommand', { configurable:true, value:(command:string) => {
    if (command !== 'copy') return false
    writeText(document.querySelector<HTMLTextAreaElement>('body > textarea[readonly]')?.value)
    return true
  } })
  return writeText
}

// TDesign 会关闭脱离文档或无尺寸的浮层，为 jsdom 触发器提供可见布局。
const attached = new Set<HTMLElement>()
afterEach(() => {
  for (const root of attached) root.remove()
  attached.clear()
})
export async function openPopup(trigger: Pick<DOMWrapper<Element>, 'element' | 'trigger'>, opened: () => boolean) {
  let node = trigger.element as HTMLElement
  const root = node.getRootNode()
  if (root instanceof HTMLElement) {
    document.body.append(root)
    attached.add(root)
  }
  while (node && node !== document.body) {
    if (!node.getBoundingClientRect().width) node.getBoundingClientRect = () => new DOMRect(0, 0, 180, 32)
    node = node.parentElement!
  }
  await nextTick()
  if (!opened()) await trigger.trigger('click')
  await vi.waitFor(() => { if (!opened()) throw new Error('Popup did not open') }, { timeout: 600, interval: 5 })
}
