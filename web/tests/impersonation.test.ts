import { beforeEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { startImpersonation, exitImpersonation, personalPath } from '../src/modules/identity/impersonation'
import { useSessionStore } from '../src/modules/identity/stores/sessionStore'
import { request } from '../src/utils/apiClient'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(),
}))
beforeEach(() => { setActivePinia(createPinia()); vi.mocked(request).mockReset() })

it('keeps preview and return on their respective APIs and relies on the refreshed tenant identity', async () => {
  const store = useSessionStore()
  const identity = { active: true, readOnly: true, actorUsername: 'operator', tenantId: '42', tenantName: 'Sample' }
  const api = vi.mocked(request)
  api.mockResolvedValueOnce(identity).mockResolvedValueOnce({ user: { id: '0' }, impersonation: identity })
  await startImpersonation('42')
  expect(store.simulation).toBeUndefined()
  store.t = await request('/auth/me')
  expect(store.simulation).toEqual(identity)
  await exitImpersonation()
  store.clear('t')
  expect(store.simulation).toBeUndefined()
  expect(api.mock.calls).toEqual([
    ['/tenants/42/impersonate', { method: 'POST' }], ['/auth/me'],
    ['/auth/exit-impersonation', { method: 'POST' }],
  ])
})

it('excludes personal data and personal inbox destinations only in the tenant realm', () => {
  for (const path of ['/t/account', '/t/account/', '/t/messages?category=SYSTEM', '/t/inbox/notices/1']) {
    expect(personalPath(path)).toBe(true)
  }
  for (const path of ['/t/home', '/p/account', '/t/notices', '/t/users']) expect(personalPath(path)).toBe(false)
})
