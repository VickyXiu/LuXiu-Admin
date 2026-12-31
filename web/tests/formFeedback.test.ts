import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, it } from 'vitest'
import { compileStyle } from 'vue/compiler-sfc'
import { Form as TForm, FormItem as TFormItem, Input as TInput } from 'tdesign-vue-next'
import { h, nextTick, ref } from 'vue'
import formCss from 'tdesign-vue-next/es/form/style/index.css?raw'
import controlsCss from '../src/assets/styles/controls.css?raw'
import pagesCss from '../src/assets/styles/pages.css?raw'
import motionCss from '../src/assets/styles/motion.css?raw'
import DynamicFormDialog from '../src/components/DynamicFormDialog.vue'
import { ApiError } from '../src/utils/apiClient'

let style: HTMLStyleElement
beforeEach(() => {
  style = document.createElement('style')
  document.head.append(style)
})
afterEach(() => style.remove())

function applyStyles(width: number) {
  const rules = compileStyle({ id:'form-layout', filename:'pages.css', source:pagesCss }).rawResult!.root
  rules.walkAtRules('media', rule => {
    const max = rule.params.match(/max-width:\s*(\d+)px/)
    if (rule.nodes && max && width <= Number(max[1])) rule.replaceWith(...rule.nodes)
    else rule.remove()
  })
  style.textContent = [formCss, controlsCss, rules.toString(), motionCss].join('\n')
}

// jsdom 不排版。用实际生效的 CSS 盒模型核算槽位，不伪造 getBoundingClientRect。
function checkHint(el: Element, reserved: number) {
  const css = getComputedStyle(el)
  expect(css.position).toBe('static')
  expect(css.overflowWrap).toBe('anywhere')
  expect(css.whiteSpace).toBe('normal')
  expect(css.overflow).toBe('visible')
  expect(css.maxHeight).toBe('none')
  expect(css.height).toBe('auto')
  expect(css.minHeight).toBe(reserved + 'px')
  expect(parseFloat(css.paddingBlockStart) + parseFloat(css.lineHeight)).toBe(reserved)
  expect(parseFloat(getComputedStyle(el.parentElement!).paddingBlockEnd) || 0).toBe(0)
}

it.each([390, 1920])('SchemaForm 必填错误和服务端长提示使用同一行留白，允许窄屏换行（%ipx）', async width => {
  applyStyles(width)
  const view = mount(DynamicFormDialog, {
    attachTo:document.body,
    props: { open:true, title:'编辑', fields:[
      { key:'name', label:'姓名', required:true, help:'填写员工姓名', span:12 },
      { key:'phone', label:'联系方式', span:12 },
    ], modelValue:{ name:'' } },
    global: { stubs: { teleport:true } },
  })
  try {
    await flushPromises()
    const grid = view.get('.form-grid').element
    expect(getComputedStyle(grid).gridTemplateColumns).toContain(width === 390 ? 'minmax(0px, 1fr)' : 'repeat(24')
    const field = view.get('.t-form__item')
    const controls = field.get('.t-form__controls').element
    const reserve = parseFloat(getComputedStyle(controls).paddingBlockEnd)
    expect(reserve).toBe(24)
    expect(field.text()).toContain('填写员工姓名')
    await view.get('form').trigger('submit')
    await flushPromises()
    checkHint(field.get('.t-input__extra').element, reserve)
    expect(field.text()).toContain('填写员工姓名')
    await view.get('input[aria-label="姓名"]').setValue('李明')
    await view.get('form').trigger('submit')
    await flushPromises()
    expect(field.find('.t-input__extra').exists()).toBe(false)
    expect(getComputedStyle(controls).paddingBlockEnd).toBe('24px')
    const message = '请再次核对姓名与所属组织。'.repeat(12)
    await view.setProps({ error: new ApiError(400, {message,details:{fieldPath:'name'}}) })
    await flushPromises()
    const hint = view.get('.t-form-item-tips')
    expect(hint.text()).toBe(message)
    checkHint(hint.element, reserve)
    expect(getComputedStyle(view.findAll('.t-form__item')[1].get('.t-form__controls').element).paddingBlockEnd).toBe('24px')
  } finally { view.unmount() }
})

it('TDesign 表单提示从空到一行再到多行均保持正常文档流', async () => {
  applyStyles(390)
  const tips = ref('')
  const view = mount(TForm, {attachTo:document.body, props:{labelAlign:'top'}, slots:{default:() => [
    h(TFormItem, { label:'名称', tips:tips.value || undefined, status:tips.value ? 'error' : undefined }, () => h(TInput)),
    h(TFormItem, { label:'编码' }, () => h(TInput)),
  ]}})
  try {
    const field = view.get('.t-form__item')
    const controls = field.get('.t-form__controls').element
    expect(getComputedStyle(controls).paddingBlockEnd).toBe('24px')
    for (const text of ['请输入名称', 'Please check ' + 'abcdefgh'.repeat(30)]) {
      tips.value = text
      await nextTick()
      const hint = field.get('.t-form-item-tips')
      expect(hint.text()).toBe(text)
      checkHint(hint.element, 24)
    }
    tips.value = ''
    await nextTick()
    expect(getComputedStyle(controls).paddingBlockEnd).toBe('24px')
  } finally { view.unmount() }
})

it.each(['span','small'])('弹窗字段的 %s 提示进出场不压缩预留行，长文本无截断和绝对定位', tag => {
  applyStyles(390)
  const form = document.createElement('form')
  form.className = 'form-grid'
  form.innerHTML = '<label data-field="name"><span>名称</span><input></label><label data-field="code">编码<input></label>'
  document.body.append(form)
  try {
    const item = form.firstElementChild!
    const reserve = parseFloat(getComputedStyle(item).paddingBlockEnd)
    expect(reserve).toBe(24)
    const hint = document.createElement(tag)
    hint.setAttribute('role', 'alert')
    hint.textContent = '请输入名称'
    item.append(hint)
    for (const state of ['form-feedback-enter-active form-feedback-enter-from', '', 'form-feedback-leave-active form-feedback-leave-to']) {
      hint.className = (tag === 'span' ? 'field-error ' : '') + state
      const css = getComputedStyle(hint)
      expect(parseFloat(getComputedStyle(item).paddingBlockEnd) || 0).toBe(0)
      expect(parseFloat(getComputedStyle(item).rowGap) + parseFloat(css.marginBlockStart) + parseFloat(css.lineHeight)).toBe(reserve)
      expect(css.height).toBe('auto')
      expect(css.maxHeight).toBe('none')
      expect(css.position).toBe('static')
      expect(css.whiteSpace).toBe('normal')
      expect(css.overflowWrap).toBe('anywhere')
    }
    hint.remove()
    expect(getComputedStyle(item).paddingBlockEnd).toBe('24px')
  } finally { form.remove() }
})
