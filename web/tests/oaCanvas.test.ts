import { afterEach, expect, it, vi } from 'vitest'
import { mount, enableAutoUnmount } from '@vue/test-utils'
import { nextTick } from 'vue'
import FlowCanvas from '../src/modules/oa/FlowCanvas.vue'
import { t } from '../src/modules/localization/messages'

const engine = vi.hoisted(() => ({
  register:vi.fn(), setTheme:vi.fn(), render:vi.fn(), zoom:vi.fn(), focusOn:vi.fn(),
  resize:vi.fn(), fitView:vi.fn(), destroy:vi.fn(),
}))
vi.mock('@logicflow/core',()=>({
  default:class { constructor() { Object.assign(this,engine) } },
  HtmlNode:class {}, HtmlNodeModel:class {},
}))
vi.mock('@logicflow/extension/es/materials/curved-edge',()=>({default:{}}))

enableAutoUnmount(afterEach)
afterEach(()=>{vi.unstubAllGlobals(); vi.clearAllMocks()})

it('reveals the graph in a scrolling dialog and preserves Fit to view when the dialog finishes resizing',async()=>{
  let resize:()=>void
  vi.stubGlobal('ResizeObserver',class {
    constructor(private notify:()=>void) {}
    observe(el:Element) { if (el.classList.contains('lf-host')) resize=this.notify }
    disconnect() {}
  })
  const view=mount(FlowCanvas,{attachTo:document.body,props:{graph:{
    nodes:[{key:'a',type:'APPROVAL',name:'Budget',status:'CURRENT'}],edges:[],
  }}})
  await nextTick()
  await nextTick()
  const host=view.get('.lf-host').element
  Object.defineProperties(host,{clientWidth:{value:300},clientHeight:{value:339}})
  const reveal=vi.fn()
  view.element.scrollIntoView=reveal
  resize!()
  const control=(key:string)=>view.findAll('button').find(btn=>btn.text()===t(key))!
  expect(engine.fitView).toHaveBeenCalledOnce()
  expect(engine.focusOn).not.toHaveBeenCalled()
  expect(reveal).not.toHaveBeenCalled()
  const fit=control('oa.fit')
  fit.element.focus()
  await fit.trigger('click')
  expect(reveal).toHaveBeenCalledWith(expect.objectContaining({block:'nearest'}))
  resize!()
  expect(engine.fitView).toHaveBeenCalledTimes(3)
  expect(engine.focusOn).not.toHaveBeenCalled()
  expect(reveal).toHaveBeenCalledTimes(2)
  fit.element.blur()
  resize!()
  expect(reveal).toHaveBeenCalledTimes(2)
  await control('oa.center').trigger('click')
  resize!()
  expect(engine.fitView).toHaveBeenCalledTimes(4)
  expect(engine.focusOn).toHaveBeenCalledTimes(2)
  view.unmount()
  expect(engine.destroy).toHaveBeenCalledOnce()
})
