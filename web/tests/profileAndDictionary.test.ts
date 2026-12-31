import AdaptiveSelect from '../src/components/AdaptiveSelect'
import { actionName } from './rowActions'
import { flushPromises, mount } from '@vue/test-utils'
import { MessagePlugin } from 'tdesign-vue-next'
import { createPinia, getActivePinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import AccountAvatar from '../src/components/AccountAvatar.vue'
import TenantDictionaryPage from '../src/modules/configuration/pages/TenantDictionaryPage.vue'
import { useSessionStore } from '../src/modules/tenancy/composables/sessionStore'
import { t } from '../src/modules/configuration/composables/localeStore'
import { request } from '../src/utils/apiClient'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(),
  readApiConfiguration: () => ({ endpoint: '/local/api' }),
  readPaginationConfiguration: () => ({ defaultSize: 20, maxSize: 100, sizes: [20, 50, 100] }),
  request: vi.fn(),
}))

const api = vi.mocked(request)
const owner = { id: '11', displayName: 'Lin' }
const image = '/api/tenant/users/11/avatar?v=42'
beforeEach(() => {
  setActivePinia(createPinia())
  vi.spyOn(MessagePlugin, 'success').mockImplementation(async () => ({ close: vi.fn() }))
  vi.spyOn(MessagePlugin, 'error').mockImplementation(async () => ({ close: vi.fn() }))
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
  api.mockReset()
})
afterEach(() => { vi.restoreAllMocks(); vi.unstubAllGlobals() })

async function setup(path: string) {
  const router = createRouter({ history: createMemoryHistory(), routes: [
    { path: '/dicts/:id/items', component: TenantDictionaryPage },
  ] })
  await router.push(path)
  return { plugins: [router, getActivePinia()!], stubs: {
    PageDialog: { props: ['modelValue'], template: '<section v-if="modelValue"><slot/><slot name="footer"/></section>' },
  } }
}

it('头像按当前 API 地址加载，加载失败显示首字，更新版本后重新加载', async () => {
  const view = mount(AccountAvatar, { props: { name: owner.displayName, url: image } })
  expect(view.get('img').attributes('src')).toBe('/local' + image)
  await view.get('img').trigger('error')
  expect(view.text()).toBe('L')
  await view.setProps({ url: image + 'x' })
  expect(view.get('img').attributes('src')).toBe('/local' + image + 'x')
  await view.setProps({ realm: 'p' })
  expect(view.find('img').exists()).toBe(false)
  await view.setProps({ url: image.replace('/tenant/', '/platform/') })
  expect(view.get('img').attributes('src')).toBe('/local/api/platform/users/11/avatar?v=42')
  await view.setProps({ url: null })
  expect(view.text()).toBe('L')
  view.unmount()
})

it('字典项样式、默认标记来自数据，保存成功后重读同一目录与字典缓存', async () => {
  useSessionStore().current = { tenant: { id: '1' }, permissions: ['dict.view','dict.manage'] } as any
  useSessionStore().dicts.yes_no = [{value:'1',label:'是'},{value:'2',label:'否'}]
  const item = { id: '8', label: 'Open', value: 'O', orderNo: 1, status: 1, tagType: 'success', isDefault: true, ownerScope: 'TENANT', version: 3 }
  const type = { id: '7', code: 'test_type', name: 'Type', isTenant: 'Y', status: 1 }
  api.mockImplementation((async (url: string, options: any) => {
    if (url === '/dict-items/8') return options?.method === 'PUT' ? Object.assign(item, options.body) : item
    const items = url === '/dict-types' ? [type] : [{ ...item }]
    return { items, page: 1, pageSize: 20, total: 1 }
  }) as any)
  const view = mount(TenantDictionaryPage, { global: await setup('/dicts/7/items') })
  await flushPromises()
  expect(view.get('.items').text()).toContain(t('dictionary.default'))
  await view.findAll('button').find(b => actionName(b) === t('common.edit'))!.trigger('click')
  await flushPromises()
  const form = view.get('form.form-grid')
  const select = form.findAllComponents(AdaptiveSelect).find((s: { props(name: string): unknown }) => s.props('modelValue') === 'success')!
  select.vm.$emit('update:modelValue', 'info')
  expect(form.get('[data-field=isDefault] .t-is-checked').text()).toBe('是')
  await form.findAll('[data-field=isDefault] label.t-radio')[1].trigger('click')
  await form.trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/dict-items/8', { method: 'PUT', body: expect.objectContaining({
    dictTypeId: '7', version: 3, tagType: 'info', isDefault: false, ownerScope: 'TENANT',
  }) })
  expect(api.mock.calls.filter(([url]) => String(url) === '/dict-items')).toHaveLength(2)
  expect(api).toHaveBeenCalledWith('/dicts/all', {signal:expect.any(AbortSignal)})
  expect(view.get('.items .dict-tag').attributes('data-kind')).toBe('info')
  view.unmount()
})
