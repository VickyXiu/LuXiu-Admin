import { flushPromises, mount } from '@vue/test-utils'
import { Form as TForm, FormItem as TFormItem } from 'tdesign-vue-next'
import { defineComponent, ref } from 'vue'
import { afterEach, expect, it, vi } from 'vitest'
import ClearableInput from '../src/components/ClearableInput.vue'
import { localeState } from '../src/modules/configuration/composables/localeStore'

afterEach(() => {
  localeState.code = 'zh-CN'
  localeState.texts = {}
  document.body.innerHTML = ''
})

it('保留事件顺序、原始键盘查询与焦点，清空按钮不是表单提交按钮', async () => {
  const events: string[] = []
  const search = vi.fn()
  const formSubmit = vi.fn()
  const owner = defineComponent({
    components: { ClearableInput },
    setup() { return { value: ref('保存的过滤条件'), search, formSubmit, changed: (s: string) => events.push(s) } },
    template: '<form @submit.prevent="formSubmit"><ClearableInput v-model="value" aria-label="检索" @update:model-value="changed(\'model\')" @change="changed(\'change\')" @clear="changed(\'clear\')" @input="changed(\'input\')" @keyup.enter="search"/></form>',
  })
  const w = mount(owner, { attachTo: document.body })
  const button = w.get('button')
  expect(button.attributes('type')).toBe('button')
  expect(button.attributes('aria-label')).toBe('清空 检索')
  await button.trigger('keydown', { key: 'Enter' })
  await button.trigger('keyup', { key: 'Enter' })
  await flushPromises()
  expect(events).toEqual(['model','change','clear','input'])
  expect(search).not.toHaveBeenCalled()
  expect(formSubmit).not.toHaveBeenCalled()
  expect(w.vm.value).toBe('')
  expect(document.activeElement).toBe(w.get('input').element)
  expect(w.find('button').exists()).toBe(false)
  await w.get('input').setValue('another')
  await w.get('input').trigger('keyup', { key: 'Enter' })
  expect(search).toHaveBeenCalledTimes(1)
  await w.get('button').trigger('click')
  expect(search).toHaveBeenCalledTimes(1)
  expect(formSubmit).not.toHaveBeenCalled()
  w.unmount()
})

it('跟随表单禁用、只读、零值、标签和语言，禁用时不可触发清空', async () => {
  const clear = vi.fn()
  const w = mount(defineComponent({
    components: { ClearableInput, TForm, TFormItem },
    setup() { return { locked: ref(true), readonly: ref(false), value: ref<number|string>(0), clear } },
    template: '<t-form :disabled="locked"><t-form-item label="业务编号"><ClearableInput v-model="value" :readonly="readonly" @clear="clear" /></t-form-item></t-form>',
  }), { attachTo:document.body })
  const input = w.getComponent(ClearableInput)
  expect(w.get('input').element.disabled).toBe(true)
  expect(w.find('.input-clear-button').exists()).toBe(false)
  input.vm.clear()
  expect(clear).not.toHaveBeenCalled()
  w.vm.locked = false
  w.vm.readonly = true
  await flushPromises()
  expect(w.get('input').element.readOnly).toBe(true)
  expect(w.find('.input-clear-button').exists()).toBe(false)
  input.vm.clear()
  expect(clear).not.toHaveBeenCalled()
  localeState.code = 'en-US'
  w.vm.readonly = false
  await flushPromises()
  expect(w.get('.input-clear-button').attributes('aria-label')).toBe('Clear 业务编号')
  await w.get('.input-clear-button').trigger('click')
  expect(clear).toHaveBeenCalledTimes(1)
  expect(w.vm.value).toBe('')
  w.unmount()
})
