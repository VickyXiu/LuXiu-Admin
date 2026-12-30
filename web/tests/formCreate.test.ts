import { flushPromises, mount } from '@vue/test-utils'
import { reactive } from 'vue'
import type { Rule } from '@form-create/tdesign'
import SchemaForm from '../src/components/SchemaForm.vue'
import { fieldRule } from '../src/components/formRules'
import { expect, it } from 'vitest'
import DynamicFormDialog, { type FormField } from '../src/components/DynamicFormDialog.vue'

const global = { stubs: { PageDialog: { template: '<section><slot/><slot name="footer"/></section>' } } }

it('FormCreate 按规则收集变更，空值不回填，保留已有业务数据与显式零值', async () => {
  const values = reactive<Record<string, unknown>>({ version: 8, enabled: false, count: 0 })
  const fields: FormField[] = [
    { key:'name', label:'名称', span:10, required:true },
    { key:'count', label:'数量', kind:'integer', span:14, required:true, min:0, max:5 },
    { key:'enabled', label:'启用', kind:'switch', required:true },
    { key:'target', label:'目标', kind:'select', options:[{ label:'财务部', value:'885239092219973' }] },
  ]
  const view = mount(DynamicFormDialog, { global, props:{ open:true, title:'编辑', fields, modelValue:values } })
  try {
    await flushPromises()
    expect(view.findComponent({name:'FormCreate'}).exists()).toBe(true)
    expect(view.findAll('form')).toHaveLength(1)
    expect(view.findAll<HTMLElement>('.schema-cell').map(cell => cell.element.style.gridColumn))
      .toEqual(['span 10','span 14','span 24','span 24'])
    expect(values).toEqual({ version:8, enabled:false, count:0 })
    const submit = async () => { await view.get('form').trigger('submit'); await flushPromises() }
    await view.get('input[aria-label="名称"]').setValue('  ')
    await submit()
    expect(view.emitted('submit')).toBeUndefined()
    expect(view.text()).toContain('请填写或选择名称')
    await view.get('input[aria-label="名称"]').setValue('归档审批')
    await submit()
    expect(view.emitted('submit')).toHaveLength(1)
    expect(values).toEqual({ version:8, enabled:false, count:0, name:'归档审批' })
    expect(view.text()).not.toContain('885239092219973')
  } finally { view.unmount() }
})

it('由 FormCreate 按开关联动增删必填字段，收起后不再校验已移除项', async () => {
  const values = reactive<Record<string, unknown>>({})
  const rules:Rule[] = [{
    ...fieldRule({ key:'show', label:'申请用车', kind:'switch' }, 'show'),
    control:[{ value:true, rule:[fieldRule({ key:'note', label:'行程', required:true }, 'trip-note')] }],
  }]
  const view = mount(SchemaForm, { props:{ rules, values, onChange:(key:string, value:unknown) => { values[key] = value } } })
  try {
    await flushPromises()
    expect(values).toEqual({})
    expect(view.find('input[aria-label="行程"]').exists()).toBe(false)
    const toggle = async () => { await view.get('[role=switch]').trigger('click'); await flushPromises() }
    await toggle()
    expect(values).toEqual({show:true})
    expect(view.find('input[aria-label="行程"]').exists()).toBe(true)
    expect(await view.vm.validate()).toBe(false)
    expect(view.text()).toContain('请填写或选择行程')
    await toggle()
    expect(view.find('input[aria-label="行程"]').exists()).toBe(false)
    expect(await view.vm.validate()).toBe(true)
  } finally { view.unmount() }
})

it('FormCreate 分组子表按行校验且更新独立，保留未编辑行', async () => {
  const rules:Rule[] = [{
    type:'group', field:'lines', title:'明细',
    props:{ button:false, rule:[fieldRule({ key:'content', label:'内容', required:true })] },
  }]
  const values = reactive<Record<string, unknown>>({ lines:[{content:'讲义'},{}] })
  const view = mount(SchemaForm, { props:{ rules, values, onChange:(key:string, value:unknown) => { values[key] = value } } })
  try {
    await flushPromises()
    const inputs = view.findAll<HTMLInputElement>('input[aria-label="内容"]')
    expect(inputs).toHaveLength(2)
    expect(inputs[0].element.value).toBe('讲义')
    expect(inputs[1].element.value).toBe('')
    expect(await view.vm.validate()).toBe(false)
    await inputs[1].setValue('签到表')
    await flushPromises()
    expect(await view.vm.validate()).toBe(true)
    expect(values.lines).toEqual([{content:'讲义'},{content:'签到表'}])
  } finally { view.unmount() }
})

it('底部保存关联真实表单并拦截重复提交，回填、只读切换时不篡改数据', async () => {
  const values = reactive({ amount:4, note:'参会人数' })
  const fields:FormField[] = [
    {key:'amount', label:'人数', kind:'integer', min:1, max:3, required:true},
    {key:'note', label:'说明', kind:'textarea'},
  ]
  const view = mount(DynamicFormDialog, { attachTo:document.body, global,
    props:{open:true,title:'会务',modelValue:values,fields} })
  try {
    await flushPromises()
    const button = view.get<HTMLButtonElement>('button[type=submit]').element
    expect(button.form).toBe(view.get('form').element)
    button.click()
    await flushPromises()
    expect(view.emitted('submit')).toBeUndefined()
    expect(view.get('.t-input__extra').text()).toContain('人数')
    values.amount = 3
    await flushPromises()
    button.click()
    button.click()
    await flushPromises()
    expect(view.emitted('submit')).toHaveLength(1)
    await view.setProps({readonly:true})
    await flushPromises()
    expect(view.find('button[type=submit]').exists()).toBe(false)
    expect(view.get<HTMLTextAreaElement>('textarea').element.disabled).toBe(true)
    await view.get('form').trigger('submit')
    await flushPromises()
    expect(view.emitted('submit')).toHaveLength(1)
    expect(values).toEqual({amount:3,note:'参会人数'})
  } finally { view.unmount() }
})
