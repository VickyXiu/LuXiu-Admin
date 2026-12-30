import { afterEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { defineComponent, h, KeepAlive, nextTick, provide, ref } from 'vue'
import DynamicFormDialog from '../src/components/DynamicFormDialog.vue'
import { pageStateKey } from '../src/hooks/workspaceState'

afterEach(() => {
  document.body.replaceChildren()
})

it('缓存页离开时释放实际弹层，切回保留业务值、校验和草稿保护', async () => {
  const visible = ref(true)
  const busy = ref(false)
  const value = ref<Record<string, unknown>>({ name: '', enabled: false })
  const guards = new Set<{ dirty: () => boolean; pending: () => boolean }>()
  const save = vi.fn()
  const Host = defineComponent({
    setup() {
      provide(pageStateKey, { guards, searches: {}, finish: vi.fn(), invalidate: vi.fn() })
      return () => h(KeepAlive, () => visible.value ? h(DynamicFormDialog, {
        open: true, title: '编辑', modelValue: value.value, pending: busy.value, onSubmit: save,
        fields: [{ key: 'name', label: '名称', required: true }, {
          key: 'enabled', label: '状态', required: true, kind: 'select',
          options: [{ label: '否', value: false }, { label: '是', value: true }],
        }],
      }) : null)
    },
  })
  const app = mount(Host, { attachTo: document.body })
  await nextTick()
  await nextTick()
  const input = () => document.querySelector<HTMLInputElement>('.t-dialog input[aria-label="名称"]')!
  expect(document.querySelectorAll('.workspace-overlay-open')).toHaveLength(1)
  input().value = '新名称'
  input().dispatchEvent(new Event('input', { bubbles: true }))
  await nextTick()
  expect([...guards].some(entry => entry.dirty())).toBe(true)
  visible.value = false
  await nextTick()
  expect(document.querySelector('.workspace-overlay-open')).toBeNull()
  expect([...guards].some(entry => entry.dirty())).toBe(true)
  visible.value = true
  await nextTick()
  await nextTick()
  expect(input().value).toBe('新名称')
  document.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }))
  await flushPromises()
  expect(save).toHaveBeenCalledOnce()
  busy.value = true
  await nextTick()
  expect(input().disabled).toBe(true)
  document.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }))
  await flushPromises()
  expect(save).toHaveBeenCalledOnce()
  app.unmount()
  expect(guards.size).toBe(0)
})
