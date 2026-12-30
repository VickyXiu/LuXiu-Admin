import { useSessionStore } from '../src/modules/identity/stores/sessionStore'
import { createPinia } from 'pinia'
import { MessagePlugin, InputNumber as TInputNumber, Slider as TSlider } from 'tdesign-vue-next'
import * as dialogs from '../src/components/confirmAction'
import { compileScript, parse } from 'vue/compiler-sfc'
import { enableAutoUnmount, flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { VueDraggable } from 'vue-draggable-plus'
import { afterEach, expect, it, vi } from 'vitest'
import { t } from '../src/modules/localization/locale'
import FormBuilderPage from '../src/modules/devtools/pages/FormBuilderPage.vue'
import CodePreviewDialog from '../src/modules/devtools/components/CodePreviewDialog.vue'
import { changeKind, initialValues, newField, parseFields, schemaError, vueSnippet } from '../src/modules/devtools/formSchema'
import { fieldKinds, type FieldKind } from '../src/modules/devtools/fieldKinds'

enableAutoUnmount(afterEach)
afterEach(() => {
  MessagePlugin.closeAll()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

function open(attachTo?:HTMLElement) {
  const pinia = createPinia()
  useSessionStore(pinia).dicts = { form_field_kind:Object.entries(fieldKinds).map(([value,key]) => ({value,label:t(key)})) }
  return mount(FormBuilderPage, { attachTo, global: { plugins:[pinia], stubs: {
    SchemaToolbar: true,
    PageDialog: { props: ['modelValue'], template: '<div class="dialog" v-if="modelValue"><slot /><slot name="footer" /></div>' },
  } } })
}
async function click(view: VueWrapper, key: string, section = '') {
  const buttons = view.findAll(section + ' button')
  const target = buttons.find(b => b.text() === t(key) || b.attributes('aria-label') === t(key))
  expect(target, key).toBeDefined()
  await target!.trigger('click')
  await flushPromises()
}

it('表单构建器仅在画布、导入草稿有改动或等待保存时拦截浏览器离开', async () => {
  const view = open()
  await flushPromises()
  const toolbar = view.getComponent({name:'SchemaToolbar'})
  const blocked = () => !window.dispatchEvent(new Event('beforeunload',{cancelable:true}))
  expect(blocked()).toBe(false)
  await view.get('.tool').trigger('click')
  expect(blocked()).toBe(true)
  toolbar.vm.$emit('saved', JSON.stringify(toolbar.props('fields')))
  expect(blocked()).toBe(false)
  toolbar.vm.$emit('busy', true)
  expect(blocked()).toBe(true)
  toolbar.vm.$emit('busy', false)
  await flushPromises()
  await click(view,'devtools.formBuilder.import')
  expect(blocked()).toBe(false)
  await view.get('.dialog textarea').setValue('[{"label":"A"}]')
  expect(blocked()).toBe(true)
  vi.spyOn(dialogs,'confirmAction').mockResolvedValueOnce(undefined)
  await click(view,'common.cancel','.dialog')
  expect(blocked()).toBe(false)
})

it('六种可视控件均支持往返导入，类型变更时清除无关参数', () => {
  const fields = (Object.keys(fieldKinds) as FieldKind[]).map(kind => newField([], kind))
  const select = fields[3]
  select.multiple = true
  select.options = [{ value: false, label: 'No' }, { value: 1, label: 'First' }]
  expect(parseFields(JSON.stringify(fields))).toEqual(fields)
  expect(initialValues(fields)).toEqual({ select1: [] })
  changeKind(select, 'integer')
  expect(select.options).toBeUndefined()
  expect(select.multiple).toBeUndefined()
  select.min = 4
  select.max = 3
  expect(schemaError(fields)).toBe(t('devtools.formBuilder.invalidRange', { n: 4 }))
  changeKind(select, 'text')
  expect(select.min).toBeUndefined()
  expect(schemaError(fields)).toBe('')
})

it('列宽仅允许 1 至 24 的安全整数，JSON 和 Vue 导出保留显式列宽，缺省不写入', () => {
  const field = { key:'memo', label:'Memo', kind:'text' as const }
  const restored = parseFields(JSON.stringify([field]))
  expect(restored[0]).not.toHaveProperty('span')
  expect(vueSnippet(restored)).not.toContain('"span"')
  for (let span = 1; span <= 24; span++) {
    const fields = [{ ...field, span }]
    expect(schemaError(fields)).toBe('')
    expect(parseFields(JSON.stringify(fields))).toEqual(fields)
    expect(vueSnippet(fields)).toContain('"span": ' + span)
  }
  for (const span of [undefined, null, false, 0, -1, 25, 2.5, '12', NaN, Infinity, Number.MAX_SAFE_INTEGER + 1, [], {}]) {
    const fields = [field, { key:'area', label:'Area', span }]
    const message = t('devtools.formBuilder.invalidField', { n:2 })
    expect(schemaError(fields)).toBe(message)
    if (span !== undefined) expect(() => parseFields(JSON.stringify(fields))).toThrow(message)
  }
})

it('常用比例、标尺与精调控件实时同步，画布和预览共用列宽及缺省整行', async () => {
  const page = open()
  const toolbar = page.getComponent({ name:'SchemaToolbar' })
  toolbar.vm.$emit('load', [
    { key:'a', kind:'text', label:'A' }, { key:'b', kind:'date', label:'B', span:13 },
    { key:'c', kind:'textarea', label:'C' },
  ])
  await flushPromises()
  const cols = (selector: string) => page.findAll<HTMLElement>(selector).map(el => el.element.style.gridColumn)
  expect(cols('.field-list.schema-grid .schema-cell')).toEqual(['span 24','span 13','span 24'])
  expect(toolbar.props('fields')[0]).not.toHaveProperty('span')
  const slider = page.getComponent(TSlider)
  const number = page.getComponent(TInputNumber)
  for (const control of [slider, number]) expect(control.props()).toMatchObject({ min:1, max:24, step:1, modelValue:24 })
  const headings = page.findAll('.span-heading')
  expect(headings.map(item => item.classes())).toEqual([['span-heading'], ['span-heading']])
  expect(headings[1].findAll('span').map(item => item.text())).toEqual([t('devtools.formBuilder.spanPresets'), '24 / 24'])
  const buttons = page.findAll('.span-presets button')
  expect(buttons.map(item => item.get('small').text())).toEqual(['1/6','1/4','1/3','1/2','2/3','3/4',t('devtools.formBuilder.fullRow')])
  expect(page.findAll('.span-ruler span')).toHaveLength(24)
  for (const [i, count] of [4,6,8,12,16,18,24].entries()) {
    await buttons[i].trigger('click')
    expect(buttons[i].attributes('aria-pressed')).toBe('true')
    expect(headings[1].get('span:last-child').text()).toBe(count + ' / 24')
    expect(page.findAll('.span-presets .t-button--variant-base[aria-pressed=true]')).toHaveLength(1)
    expect(page.findAll('.span-presets .t-button--variant-outline[aria-pressed=false]')).toHaveLength(6)
    expect(page.findAll('.span-ruler .filled')).toHaveLength(count)
    expect(page.get('.span-heading output').text()).toBe(Math.round(count / 24 * 1000) / 10 + '%')
    expect(page.get('.field.active .span-badge').text()).toBe(count + '/24')
  }
  slider.vm.$emit('update:modelValue', 1)
  await flushPromises()
  expect(number.props('modelValue')).toBe(1)
  number.vm.$emit('update:modelValue', 11)
  await flushPromises()
  expect(slider.props('modelValue')).toBe(11)
  await click(page, 'devtools.formBuilder.preview')
  expect(cols('.field-list .schema-cell')).toEqual(['span 11','span 13','span 24'])
  expect(cols('.dialog .schema-grid .schema-cell')).toEqual(cols('.field-list .schema-cell'))
  expect(toolbar.props('fields')[2]).not.toHaveProperty('span')
})

it('拒绝无效结构、保留键、重复字段、不受支持的属性与非法选项', () => {
  const base = { key: 'sku', label: 'SKU' }
  expect(() => parseFields('[')).toThrow()
  expect(parseFields(JSON.stringify([base]))[0].kind).toBe('text')
  for (const input of [null, {}, [null], [base, base], [{ ...base, label: ' ' }], [{ ...base, required: 1 }],
    ...['__proto__', 'prototype', 'constructor', '__v_isRef', 'a.b', '9bad'].map(key => [{ ...base, key }]),
    [{ ...base, validate: 'callback' }], [{ ...base, kind: 'other' }],
    [{ ...base, kind: 'select', options: [] }],
    [{ ...base, kind: 'select', options: [{ label: 'One', value: 1 }, { label: 'Two', value: '1' }] }],
    [{ ...base, kind: 'integer', max: 2.5 }]]) {
    expect(() => parseFields(JSON.stringify(input))).toThrow()
  }
})

// Drive the library's registered Sortable callbacks after the DOM move that jsdom cannot perform.
function sortable(page: VueWrapper, index: number) {
  const view = page.findAllComponents(VueDraggable)[index]
  const api = view.vm.$.exposed as { option: (key: string) => (event: object) => void }
  return { view, fire: (name: string, event: object) => api.option(name)(event) }
}

async function dragControl(page: VueWrapper, kind: FieldKind, index = page.findAll('.field').length) {
  const palette = sortable(page, 0)
  const canvas = sortable(page, 1)
  const from = palette.view.element, to = canvas.view.element
  const oldIndex = Object.keys(fieldKinds).indexOf(kind)
  const item = from.children[oldIndex]
  const event = { from, to, item, oldIndex, oldDraggableIndex: oldIndex, newIndex: index, newDraggableIndex: index,
    clone: item.cloneNode(true), pullMode: 'clone' }
  palette.fire('onStart',event)
  to.insertBefore(item,to.children[index] ?? null)
  canvas.fire('onAdd',event)
  palette.fire('onRemove',event)
  palette.fire('onEnd',event)
  await flushPromises()
}

it('拖到空画布只新增一个字段并选中，保留工具、点击追加与预览', async () => {
  const page = open()
  await dragControl(page, 'date')
  expect(page.findAll('.tools button')).toHaveLength(Object.keys(fieldKinds).length)
  expect(page.get('.field.active code').text()).toBe('date1')
  expect(page.get('.field.active .pick').attributes('aria-pressed')).toBe('true')
  await click(page, 'devtools.formBuilder.date')
  expect(page.findAll('.field code').map(node => node.text())).toEqual(['date1', 'date2'])
  await click(page, 'devtools.formBuilder.preview')
  expect(page.findAll('.dialog .t-date-picker')).toHaveLength(2)
})

it('拖入已有画布插入与追加，克隆出独立的字段并同步属性面板', async () => {
  const page = open()
  await click(page, 'devtools.formBuilder.text')
  await click(page, 'devtools.formBuilder.date')
  await dragControl(page, 'select', 1)
  expect(page.get('.field.active code').text()).toBe('select1')
  expect(page.findAll('.option-row')).toHaveLength(0)
  await click(page, 'common.append')
  expect(page.findAll('.option-row')).toHaveLength(1)
  expect(page.findAll<HTMLInputElement>('.option-row input').every(input => !input.element.value)).toBe(true)
  await dragControl(page,'text')
  expect(page.findAll('.field code').map(node => node.text())).toEqual(['text1', 'select1', 'date1', 'text2'])
  expect(page.get('.field.active code').text()).toBe('text2')
})

it('拖动已有控件重排并跟随选中，工具区仅能克隆且触屏支持长按', async () => {
  const page = open()
  const palette = sortable(page,0).view
  expect(palette.props('group')).toMatchObject({pull:'clone',put:false})
  expect(palette.props('delayOnTouchOnly')).toBe(true)
  await click(page, 'devtools.formBuilder.text')
  await click(page, 'devtools.formBuilder.date')
  const canvas = sortable(page,1)
  const from = canvas.view.element
  const item = from.children[0]
  const event = { from, to:from, item, oldIndex:0, oldDraggableIndex:0, newIndex:1, newDraggableIndex:1 }
  canvas.fire('onStart',event)
  from.append(item)
  canvas.fire('onUpdate',event)
  canvas.fire('onEnd',event)
  await flushPromises()
  expect(page.findAll('.field code').map(node => node.text())).toEqual(['date1','text1'])
  expect(page.get('.field.active code').text()).toBe('text1')
})

it('字段增删、复制、排序与属性编辑相互独立，能清空或载入示例', async () => {
  const page = open()
  await click(page, 'devtools.formBuilder.text')
  await page.get('.inspector input').setValue('Order')
  await click(page, 'devtools.formBuilder.select')
  await click(page, 'common.append')
  await click(page, 'devtools.formBuilder.duplicate', '.field-actions')
  await page.get('.option-row input').setValue('Copy')
  expect(page.findAll('.field')).toHaveLength(3)
  await click(page, 'common.moveUp', '.field-actions')
  expect(page.findAll('.field code').map(item => item.text())).toEqual(['text1', 'select2', 'select1'])
  await click(page, 'common.moveDown', '.field-actions')
  await click(page, 'common.delete', '.field-actions')
  expect((page.get('.option-row input').element as HTMLInputElement).value).not.toBe('Copy')
  expect(page.get('.field strong').text()).toBe('Order')
  const confirm = vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  confirm.mockRejectedValueOnce('cancel')
  await click(page, 'appearance.clear')
  expect(page.findAll('.field')).toHaveLength(2)
  await click(page, 'appearance.clear')
  expect(page.findAll('.field')).toHaveLength(0)
  await click(page, 'devtools.formBuilder.example')
  expect(page.findAll('.field').length).toBeGreaterThan(1)
})

it('真实动态弹窗校验必填、日期与数字控件，预览仅在本地提交', async () => {
  const page = open()
  await click(page, 'devtools.formBuilder.text')
  await page.get('.inspector input[type="checkbox"]').setValue(true)
  await click(page, 'devtools.formBuilder.date')
  await click(page, 'devtools.formBuilder.integer')
  await click(page, 'devtools.formBuilder.preview')
  expect(page.find('.dialog .t-date-picker').exists()).toBe(true)
  expect(page.find('.dialog .t-input-number').exists()).toBe(true)
  await page.get('.dialog form').trigger('submit')
  expect(page.get('.field-error').text()).toContain(t('devtools.formBuilder.text'))
  await page.get('.dialog input').setValue('Sample')
  await page.get('.dialog form').trigger('submit')
  await flushPromises()
  expect(page.find('.dialog').exists()).toBe(false)
  expect(page.findAll('.field')).toHaveLength(3)
})

it('fits the three-column builder below the real header and releases the fixed height on narrow screens',async()=>{
  vi.stubGlobal('innerWidth',1920)
  vi.stubGlobal('innerHeight',911)
  vi.stubGlobal('visualViewport',Object.assign(new EventTarget(),{height:911}))
  const host=document.createElement('main')
  host.dataset.workspaceScroll=''
  document.body.append(host)
  try {
    const page=open(host)
    const builder=page.get<HTMLElement>('.builder').element
    const bounds=new DOMRect(0,224,1600,1172)
    vi.spyOn(builder,'getClientRects').mockReturnValue([bounds] as unknown as DOMRectList)
    vi.spyOn(builder,'getBoundingClientRect').mockReturnValue(bounds)
    window.dispatchEvent(new Event('resize'))
    await vi.waitFor(()=>expect(builder.style.height).toBe('669px'))
    vi.stubGlobal('innerWidth',390)
    window.dispatchEvent(new Event('resize'))
    await vi.waitFor(()=>expect(builder.style.height).toBe(''))
  } finally { host.remove() }
})

it('reveals the current code file when a desktop preview narrows to 390px',async()=>{
  let resize:()=>void
  vi.stubGlobal('ResizeObserver',class {
    constructor(private notify:()=>void) {}
    observe(el:Element) { if(el.classList.contains('t-tabs__nav-scroll')) resize=this.notify }
    disconnect() {}
    unobserve() {}
  })
  const files=Array.from({length:5},(_,i)=>({path:'service-'+i+'.cs',language:'csharp',content:'class S'+i+' {}'}))
  const page=mount(CodePreviewDialog,{props:{title:'Code',files},global:{stubs:{PageDialog:{template:'<div><slot/></div>'}}}})
  await vi.dynamicImportSettled()
  await page.findAll('.t-tabs__nav-item')[4].trigger('click')
  const bar=page.get('.t-tabs__nav-scroll').element
  const active=page.get('.t-tabs__nav-item.t-is-active').element
  vi.spyOn(bar,'getBoundingClientRect').mockReturnValue(new DOMRect(28,100,314,40))
  vi.spyOn(active,'getBoundingClientRect').mockReturnValue(new DOMRect(547,100,178,40))
  active.scrollIntoView=vi.fn()
  resize!()
  expect(active.scrollIntoView).toHaveBeenCalledWith({inline:'nearest',block:'nearest'})
  expect(page.get('.file-path').text()).toBe('service-4.cs')
})

it('highlights the selected grammar locally and keeps embedded HTML literal', async () => {
  const files = [
    { path:'Test.cs',language:'csharp',content:'public class Demo {}' },
    { path:'page.vue',language:'vue',content:'<template><img src="x"></template>' },
  ]
  const page = mount(CodePreviewDialog,{ props:{title:'Code',files},global:{stubs:{PageDialog:{template:'<div><slot/></div>'}}}})
  await vi.dynamicImportSettled()
  expect(page.get('.code-header .file-path').text()).toBe('Test.cs')
  expect(page.get('.code-header .t-tag').text()).toBe('C#')
  expect(page.get('.code-header button').text()).toBe(t('common.copy'))
  expect(page.get('code .hljs-keyword').text()).toBe('public')
  await page.findAll('.t-tabs__nav-item')[1].trigger('click')
  expect(page.get('.code-header .t-tag').text()).toBe('Vue')
  expect(page.get('.code-header .file-path').text()).toBe('page.vue')
  expect(page.get('code').text()).toBe(files[1].content)
  expect(page.find('.hljs-tag').exists()).toBe(true)
  expect(page.find('img').exists()).toBe(false)
})

it('非法 JSON 保留原画布，修正后导入，按选定格式复制，生成的 Vue 单文件组件可编译', async () => {
  const page = open()
  const writeText = vi.fn()
  vi.stubGlobal('navigator', { ...navigator, clipboard: { writeText } })
  const fields = [{ key: 'name', label: 'Sample </script> <b> & text', kind: 'text' as const }]
  await click(page, 'devtools.formBuilder.text')
  await click(page, 'devtools.formBuilder.import')
  await page.get('.dialog textarea').setValue('[{}]')
  await click(page, 'devtools.formBuilder.import', '.dialog')
  expect(page.find('.dialog .t-alert').exists()).toBe(true)
  expect(page.get('.field code').text()).toBe('text1')
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  await page.get('.dialog textarea').setValue(JSON.stringify(fields))
  await click(page, 'devtools.formBuilder.import', '.dialog')
  expect(page.get('.field code').text()).toBe('name')
  await click(page, 'devtools.formBuilder.schema')
  await click(page, 'common.copy')
  expect(JSON.parse(writeText.mock.calls[0][0])).toEqual(fields)
  await click(page, 'common.close')
  await click(page, 'devtools.formBuilder.vue')
  await click(page, 'common.copy')
  const snippet = vueSnippet(fields)
  expect(writeText.mock.calls[1][0]).toBe(snippet)
  expect(snippet.match(/<\/script>/g)).toHaveLength(1)
  const { descriptor, errors } = parse(snippet, { filename: 'Preview.vue' })
  expect(errors).toEqual([])
  expect(compileScript(descriptor, { id: 'preview', inlineTemplate: true }).content).toContain('DynamicFormDialog')
})

it('删除前一选项时不重建后一选项输入框，也不串用输入值', async () => {
  const page = open()
  await click(page, 'devtools.formBuilder.select')
  await click(page, 'common.append')
  await click(page, 'common.append')
  const [first, second] = page.findAll('.option-row')
  const input = second.get<HTMLInputElement>('input')
  await input.setValue('Remaining')
  await first.get('button').trigger('click')
  expect(page.findAll('.option-row')).toHaveLength(1)
  expect(page.get('.option-row input').element).toBe(input.element)
  expect(input.element.value).toBe('Remaining')
})
