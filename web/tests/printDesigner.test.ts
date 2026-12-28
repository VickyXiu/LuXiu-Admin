import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { enableAutoUnmount, mount } from '@vue/test-utils'
import HiprintFrame from '../src/modules/printing/components/HiprintFrame.vue'
import { bindingKey, dimensions, emptyLayout, readLayout, saveLayout, toolsFor } from '../src/modules/printing/layout'

enableAutoUnmount(afterEach)
const fake = vi.hoisted(() => {
  const template = { getJson:vi.fn(), clear:vi.fn(), zoom:vi.fn(), setPaper:vi.fn(), update:vi.fn() }
  return { template, design:vi.fn(() => template), bindTools:vi.fn(), preview:vi.fn(), local:(data:object) => data }
})
vi.mock('../src/modules/printing/hiprint', () => ({ createEngine:async () => fake }))
beforeEach(() => vi.clearAllMocks())

it('loads the isolated designer, follows paper and zoom changes and serializes the current getJson document', async () => {
  const layout = emptyLayout()
  const view = mount(HiprintFrame, { attachTo:document.body, props:{
    layoutJson:JSON.stringify(layout), paperSize:'A4', orientation:'PORTRAIT', scale:1,
  } })
  const frame = view.get('iframe')
  expect(frame.attributes('srcdoc')).toContain("connect-src 'none'")
  expect(frame.attributes('srcdoc')).not.toContain('unsafe-eval')
  await frame.trigger('load')
  await vi.dynamicImportSettled()
  expect(view.emitted('ready')).toBeTruthy()
  const doc = (frame.element as HTMLIFrameElement).contentDocument!
  doc.dispatchEvent(new KeyboardEvent('keydown', {key:'Escape'}))
  const consumed = new KeyboardEvent('keydown', {key:'Escape', cancelable:true})
  consumed.preventDefault()
  doc.dispatchEvent(consumed)
  expect(view.emitted('escape')).toHaveLength(1)
  expect(fake.design).toHaveBeenCalledWith(layout, expect.anything(), expect.any(Function))
  await view.setProps({orientation:'LANDSCAPE',scale:0.8})
  expect(fake.template.setPaper).toHaveBeenCalledWith(297,210)
  expect(fake.template.zoom).toHaveBeenCalledWith(0.8)
  Object.assign(layout.panels[0], dimensions('A4','LANDSCAPE'))
  layout.panels[0].printElements.push({printElementType:{type:'text'},options:{field:'actor.name'}})
  fake.template.getJson.mockReturnValue(layout)
  expect(JSON.parse(view.vm.serialize())).toEqual(layout)
  view.vm.clear()
  expect(fake.template.clear).toHaveBeenCalledOnce()
})

it('uses the server printData without flattening record fields, variables or report rows',async()=>{
  const layout = emptyLayout()
  const printData = { tenant:{name:'Office'}, name:'Recipient', rows:[{qty:0}] }
  const view = mount(HiprintFrame,{ attachTo: document.body,props:{ layoutJson:JSON.stringify(layout), printData } })
  await view.get('iframe').trigger('load')
  await vi.dynamicImportSettled()
  expect(fake.preview).toHaveBeenCalledWith(layout,printData)
  expect(fake.design).not.toHaveBeenCalled()
})

it('builds the draggable types from the active source and server variable list',()=>{
  const box = toolsFor({type:'report',fields:[{key:'qty',label:'Quantity'}]}, {systemVariables:['tenant.name']})
  expect(box.tools.map(x=>x.type)).toEqual(['text','longText','text','table','hline','vline','rect','barcode','qrcode','text','text'])
  expect(box.tools[3]).toMatchObject({field:'rows',columns:[[{field:'qty',title:'Quantity'}]]})
  expect(box.fields).toContainEqual({ field:'qty', text:'Quantity' })
  expect(box.tools[9]).toMatchObject({field:'qty'})
  expect(box.tools[10]).toMatchObject({field:'tenant.name'})
  expect(toolsFor().tools).toHaveLength(9)
})

it('uses the visible OA source fields and maps records to a table with a signature image column',()=>{
  const box=toolsFor({type:'oa',definitionId:'11',fields:[
    {key:'process.title',label:'Title'}, {key:'form.amount',label:'Amount'},
    {key:'records',label:'History'}, {key:'records.operatorName',label:'Operator'},
    {key:'records.signature',label:'Signature'},
  ]})
  expect(box.tools[3]).toMatchObject({type:'table',field:'records',title:'History',
    columns:[[{field:'operatorName'},{field:'signature',tableTextType:'image'}]]})
  expect(box.fields.map(item=>item.field)).toEqual(['process.title','form.amount','records'])
  expect(box.tools.flatMap(item=>item.type==='text' && 'field' in item ? [item.field] : [])).toEqual(['process.title','form.amount'])
  expect(bindingKey({type:'oa'})).toBe('oa')
  expect(bindingKey({type:'oa',definitionId:'11'})).toBe('oa/11')
  expect(bindingKey({type:'report',reportId:'11'})).toBe('report/11')
  expect(toolsFor({type:'oa',fields:[{key:'process.title'}]}).fields).not.toContainEqual(expect.objectContaining({field:'form.amount'}))
})

it('rejects legacy and executable layouts and observes the tenant budget',()=>{
  expect(() => readLayout('{"elements":[]}')).toThrow()
  const doc = emptyLayout()
  doc.panels[0].printElements.push({printElementType:{type:'text'},options:{field:'actor.name'}})
  expect(() => saveLayout(doc,{maxElements:0})).toThrow()
  expect(() => saveLayout(doc,{maxWidth:200})).toThrow()
  for (const key of ['formatter','styler','rowsColumnsMerge','onclick','tid','url']) {
    doc.panels[0].printElements[0].options = { [key]:'bad' }
    expect(() => saveLayout(doc)).toThrow()
  }
})

it('indexes panels for hiprint even when a valid document only supplied dimensions', () => {
  const doc = readLayout(JSON.stringify({ panels:[
    { width:210, height:297, printElements:[] }, { width:297, height:210, printElements:[] },
  ] }))
  expect(doc.panels.map(panel => panel.index)).toEqual([0,1])
  const options = {left:0,top:0,width:100,height:0}
  doc.panels[0].printElements.push({printElementType:{type:'hline'},options})
  expect(() => saveLayout(doc)).not.toThrow()
  options.left = -1
  expect(() => saveLayout(doc)).toThrow()
})
