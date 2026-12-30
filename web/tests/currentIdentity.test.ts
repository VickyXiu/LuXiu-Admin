import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { useSessionStore, type Identity } from '../src/modules/identity/stores/sessionStore'
import { request, setAccessToken } from '../src/utils/apiClient'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(),
}))
beforeEach(() => { setActivePinia(createPinia()); vi.mocked(request).mockReset() })
afterEach(() => { setAccessToken('') })

it('uses one current identity for tenant boundaries, permissions and sign-out', () => {
  const store = useSessionStore()
  const permissions = ['user.view', 'platform.tenants.view']
  const current = { userId:'7', tenant:{id:'42',isPlatform:false}, originTenantId:'1', permissions } as Identity
  expect(store.allowed('user.view')).toBe(false)
  store.current = current
  expect(store.tenant).toBe(current.tenant)
  expect(store.inOriginTenant).toBe(false)
  expect(store.allowed('user.view')).toBe(true)
  expect(store.allowed('platform.tenants.view')).toBe(false)
  store.current = {...current, tenant:{...current.tenant,id:'1',isPlatform:true}}
  expect(store.inOriginTenant).toBe(true)
  expect(store.allowed('platform.tenants.view')).toBe(true)
  store.current = {...store.current,mustChangePassword:true}
  expect(store.allowed('user.view')).toBe(false)
  store.clear()
  expect(store.current).toBeNull()
  expect(store.tenant).toBeUndefined()
  expect(store.allowed()).toBe(false)
})

it('rejects an incomplete identity before requesting menus or granting permissions',async()=>{
  const store=useSessionStore()
  setAccessToken('test')
  vi.mocked(request).mockResolvedValueOnce({tenant:{id:'42'},permissions:['user.view']})
  await expect(store.refresh()).rejects.toThrow()
  expect(request).toHaveBeenCalledExactlyOnceWith('/auth/me')
  expect(store.current).toBeNull()
  expect(store.allowed('user.view')).toBe(false)
})
