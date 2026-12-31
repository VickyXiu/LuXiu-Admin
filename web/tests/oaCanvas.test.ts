import { afterEach, expect, it, vi } from 'vitest'
import { mount, enableAutoUnmount, flushPromises } from '@vue/test-utils'
import LogicFlow from '@logicflow/core'
import { Dagre } from '@logicflow/layout/lib/dagre'
import { designerGraph, type Diagram } from '../src/modules/oa/model/graph'
import FlowCanvas from '../src/modules/oa/components/FlowCanvas.vue'
import { t } from '../src/modules/configuration/composables/messageStore'

enableAutoUnmount(afterEach)

async function mountGraph(graph:Diagram,current?:string) {
  let notify:()=>void
  vi.stubGlobal('ResizeObserver',class {
    constructor(private callback:()=>void) {}
    observe(el:Element) { if (el.classList.contains('lf-host')) notify=this.callback }
    disconnect() {}
  })
  const view=mount(FlowCanvas,{attachTo:document.body,props:{graph,current,interactive:true}})
  await flushPromises()
  const host=view.get('.lf-host').element
  function resize(width=300,height=339) {
    Object.defineProperties(host,{
      clientWidth:{value:width,configurable:true},clientHeight:{value:height,configurable:true},
    })
    notify()
  }
  return {view,resize}
}

it('reveals the graph in a scrolling dialog and preserves Fit to view when the dialog finishes resizing',async()=>{
  const fitView=vi.spyOn(LogicFlow.prototype,'fitView')
  const focusOn=vi.spyOn(LogicFlow.prototype,'focusOn')
  const destroy=vi.spyOn(LogicFlow.prototype,'destroy')
  const {view,resize}=await mountGraph({
    nodes:[{key:'a',type:'APPROVAL',name:'Budget',status:'CURRENT'}],edges:[],
  })
  const reveal=vi.fn()
  view.element.scrollIntoView=reveal
  resize()
  const control=(key:string)=>view.findAll('button').find(btn=>btn.text()===t(key))!
  expect(fitView).toHaveBeenCalledOnce()
  expect(focusOn).not.toHaveBeenCalled()
  expect(reveal).not.toHaveBeenCalled()
  const fit=control('oa.fit')
  fit.element.focus()
  await fit.trigger('click')
  expect(reveal).toHaveBeenCalledWith(expect.objectContaining({block:'nearest'}))
  resize()
  expect(fitView).toHaveBeenCalledTimes(3)
  expect(focusOn).not.toHaveBeenCalled()
  expect(reveal).toHaveBeenCalledTimes(2)
  fit.element.blur()
  resize()
  expect(reveal).toHaveBeenCalledTimes(2)
  await control('oa.center').trigger('click')
  resize()
  expect(fitView).toHaveBeenCalledTimes(4)
  expect(focusOn).toHaveBeenCalledTimes(2)
  view.unmount()
  expect(destroy).toHaveBeenCalledOnce()
})

it('renders parallel paths and retains the layout through resizes, selections and edits',async()=>{
  const layout=vi.spyOn(Dagre.prototype,'runDagreLayout')
  const render=vi.spyOn(LogicFlow.prototype,'render')
  const graph=designerGraph([
    {key:'start',type:'START',name:'Apply'},
    {key:'parallel',type:'PARALLEL',name:'Review',branches:
      ['finance','office','planning','sales','support','legal','admin','hr'].map(key=>({
        nodes:[{key,type:'APPROVAL',name:key}],
      }))},
    {key:'end',type:'END',name:'End'},
  ])
  const {view,resize}=await mountGraph(graph,'finance')
  resize(1000,480)
  const engine=render.mock.contexts[0] as LogicFlow
  // jsdom 没有布局引擎。LogicFlow 仅对可见、已有定位父元素的容器执行 resize。
  Object.defineProperty(engine.graphModel.rootEl,'offsetParent',{value:view.element})
  for (const width of [330,1000]) {
    resize(width,480)
    await flushPromises()
    expect(engine.graphModel.width).toBe(width)
    const bounds=engine.graphModel.getVirtualRectSize()
    const {SCALE_X,SCALE_Y}=engine.getTransform()
    expect(SCALE_X).toBeGreaterThan(0)
    expect(SCALE_Y).toBe(SCALE_X)
    expect(bounds.width*SCALE_X).toBeLessThanOrEqual(width)
    expect(bounds.height*SCALE_Y).toBeLessThanOrEqual(480)
    expect(view.findAll('[data-step]')).toHaveLength(graph.nodes.length)
    expect(view.findAll('.lf-edge')).toHaveLength(graph.edges.length)
    expect(view.get('[data-step="finance"]').attributes('aria-pressed')).toBe('true')
  }
  await view.get('[data-step="office"]').trigger('click')
  expect(view.emitted('select')?.[0][0]).toMatchObject({key:'office'})
  const nodes=graph.nodes.map(n=>n.key==='office' ? {...n,name:'Admin review'} : n)
  await view.setProps({current:'office',graph:{...graph,nodes}})
  await flushPromises()
  expect(view.get('[data-step="office"]').text()).toContain('Admin review')
  expect(view.get('[data-step="office"]').attributes('aria-pressed')).toBe('true')
  expect(render).toHaveBeenCalledOnce()
  expect(layout).toHaveBeenCalledOnce()
  await view.setProps({graph:{nodes:[nodes[0]],edges:[]}})
  await flushPromises()
  expect(layout).toHaveBeenCalledTimes(2)
  expect(view.findAll('[data-step]')).toHaveLength(1)
  expect(view.findAll('.lf-edge')).toHaveLength(0)
})
