import * as dialogs from '../src/components/confirmAction'
/** 测试 --> 表单弹窗保留未保存的编辑，直至用户明确同意丢弃。 */
import { flushPromises, mount } from '@vue/test-utils'
import { reactive } from 'vue'
import { expect, it, vi } from 'vitest'
import DynamicFormDialog from '../src/components/DynamicFormDialog.vue'
import { ApiError } from '../src/utils/apiClient'

it.each(['cancel', 'confirm'])('公共确认框的 %s 按钮保留图标、文字与操作结果', async action => {
  const decision = dialogs.confirmAction('草稿尚未保存', '确认关闭', '丢弃', '继续编辑')
  const result = decision.then(() => 'confirm', reason => reason)
  await flushPromises()
  const button = document.querySelector<HTMLButtonElement>('.t-dialog__' + action)!
  expect(button.textContent).toContain(action === 'confirm' ? '丢弃' : '继续编辑')
  expect(button.querySelector('svg')).toBeTruthy()
  button.click()
  await expect(result).resolves.toBe(action)
  await vi.waitFor(() => expect(button.isConnected).toBe(false))
})

it('关闭图标、遮罩、Esc 和重载均保护草稿，复原或保存关闭时不再打扰', async () => {
  const confirm = vi.spyOn(dialogs, 'confirmAction').mockRejectedValue('cancel')
  const view = mount(DynamicFormDialog, {
    attachTo:document.body,
    props:{ open:true, title:'编辑', fields:[{ key:'name', label:'名称' }], modelValue:reactive({name:'原值'}) },
    global:{ stubs:{ teleport:true } },
  })
  const blocked = () => !window.dispatchEvent(new Event('beforeunload',{cancelable:true}))
  try {
    await flushPromises()
    const input = view.get<HTMLInputElement>('input[aria-label="名称"]')
    const close = () => view.get('.page-dialog-close').trigger('click')
    expect(blocked()).toBe(false)
    await input.setValue('草稿')
    expect(blocked()).toBe(true)
    await close()
    await flushPromises()
    expect(confirm).toHaveBeenCalledTimes(1)
    const backdrop = view.get('.t-dialog__position')
    for (const event of ['mousedown','mouseup','click']) await backdrop.trigger(event)
    await flushPromises()
    expect(confirm).toHaveBeenCalledTimes(2)
    await input.trigger('keydown', { key:'Escape', code:'Escape' })
    await flushPromises()
    expect(confirm).toHaveBeenCalledTimes(3)
    expect(input.element.value).toBe('草稿')
    expect(view.emitted('close')).toBeUndefined()
    await view.setProps({pending:true})
    await close()
    expect(view.emitted('close')).toBeUndefined()
    await view.setProps({pending:false})
    await view.get('input[aria-label="名称"]').setValue('原值')
    await flushPromises()
    expect(view.props('modelValue')).toEqual({name:'原值'})
    expect(blocked()).toBe(false)
    await close()
    await flushPromises()
    expect(view.emitted('close')).toHaveLength(1)
    await view.setProps({extraDirty:true})
    expect(blocked()).toBe(true)
    await view.setProps({open:false})
    expect(blocked()).toBe(false)
    expect(confirm).toHaveBeenCalledTimes(3)
  } finally {
    view.unmount()
    confirm.mockRestore()
  }
})

it('开关仅由本体或键盘切换，字段标题、留白和帮助文字不代理点击', async () => {
  const modelValue = reactive({ name: 'Demo', enabled: false })
  const view = mount(DynamicFormDialog, {
    attachTo: document.body,
    props: { open: true, title: '配置', columns: 2, modelValue, fields: [
      { key: 'name', label: '名称' },
      { key: 'enabled', kind: 'switch', label: '启用', help: '启用说明' },
    ] },
    global: { stubs: { teleport: true, 'transition-group': false } },
  })
  try {
    await flushPromises()
    expect(view.get('label[for]').attributes('for')).toBe(view.get('input[aria-label="名称"]').attributes('id'))
    const input = view.get<HTMLElement>('[role="switch"]')
    expect(input.attributes('aria-label')).toBe('启用')
    expect(input.element.closest('label')).toBeNull()
    const field = input.element.closest<HTMLElement>('.form-grid > div')!
    for (const target of [field, field.querySelector('span')!, field.querySelector('small')!]) {
      target.click()
      await flushPromises()
      expect(modelValue.enabled).toBe(false)
    }
    await input.trigger('click')
    expect(modelValue.enabled).toBe(true)
    const enter = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true })
    input.element.dispatchEvent(enter)
    await flushPromises()
    expect(enter.defaultPrevented).toBe(true)
    expect(modelValue.enabled).toBe(false)
    expect(view.emitted('submit')).toBeUndefined()
    await view.setProps({ pending: true })
    await input.trigger('click')
    expect(modelValue.enabled).toBe(false)
  } finally { view.unmount() }
})

/** 取消丢弃可继续填写，再次关闭并确认后才通知页面释放表单。 */
it('关闭有改动的表单前等待确认', async () => {
  const confirm = vi.spyOn(dialogs, 'confirmAction').mockRejectedValueOnce('cancel')
    .mockResolvedValueOnce(undefined)
  const view = mount(DynamicFormDialog, {
    props: { open: true, title: '租户配置', fields: [{ key: 'name', label: '名称' }], modelValue: { name: '原值' } },
    global: { stubs: { teleport: true } },
  })
  await flushPromises()
  await view.get('input[aria-label="名称"]').setValue('尚未保存')
  const cancel = view.findAll('button').find((button) => button.text() === '取消')!
  await cancel.trigger('click')
  await flushPromises()
  expect(confirm).toHaveBeenCalledOnce()
  expect(view.emitted('close')).toBeUndefined()

  await cancel.trigger('click')
  await flushPromises()
  expect(view.emitted('close')).toHaveLength(1)
  view.unmount()
})

/** 表单在选择和输入旁显示错误，并保留其它已经填写的内容。 */
it('拒绝缺少必填值的提交并定位服务端错误', async () => {
  const view = mount(DynamicFormDialog, {
    props: { open: true, title: '编辑员工', fields: [{ key: 'name', label: '姓名', required: true }],
      modelValue: { name: '' } },
    global: { stubs: { teleport: true } },
  })
  await flushPromises()
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(view.emitted('submit')).toBeUndefined()
  expect(view.get('.t-input__extra').text()).toBe('请填写或选择姓名')
  await view.get('input[aria-label="姓名"]').setValue('测试姓名')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(view.emitted('submit')).toHaveLength(1)
  await view.setProps({ error: new ApiError(400, { message: '该字段不符合规则', details: { fieldPath: 'name' } }) })
  await flushPromises()
  expect(view.get('.field-label small[role="alert"]').text()).toBe('该字段不符合规则')
  view.unmount()
})
