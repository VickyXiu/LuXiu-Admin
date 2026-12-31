import { MessagePlugin } from 'tdesign-vue-next'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { enableAutoUnmount, mount, flushPromises } from '@vue/test-utils'
import { createMemoryHistory } from 'vue-router'
import { createPinia, setActivePinia } from 'pinia'
import { createRoutes } from '../src/router'
import { getAccessToken, getRefreshToken, request, setAccessToken, type Row } from '../src/utils/apiClient'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { provideActivity } from '../src/modules/collaboration/composables/useActivity'
import { buildConnection, useRealtimeHub } from '../src/modules/collaboration/composables/useRealtimeHub'
import { t } from '../src/modules/configuration/composables/messageStore'
import InboxLink from '../src/modules/collaboration/components/InboxLink.vue'
import PendingBar from '../src/modules/collaboration/components/PendingBar.vue'
import MessagesPage from '../src/modules/collaboration/pages/MessagesPage.vue'
import HomePage from '../src/modules/collaboration/pages/HomePage.vue'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(),
  readApiConfiguration: () => ({ endpoint:'https://service.example/prefix/api' }),
  readPaginationConfiguration: () => ({ defaultSize:20, maxSize:100, sizes:[20,50,100] }),
}))
const api = vi.mocked(request as (path:string) => Promise<unknown>)
const start = vi.fn(async () => {})
const connections: TestHub[] = []
class TestHub {
  callbacks: Record<string,(payload:Row)=>void> = {}
  close: (error?: Error) => void = () => {}
  stop = vi.fn(async () => this.close())
  on(name:string, callback:(payload:Row)=>void) { this.callbacks[name] = callback }
  onclose(callback:(error?: Error)=>void) { this.close = callback }
  start = start
}
const url = vi.fn()
vi.mock('@microsoft/signalr', () => ({
  LogLevel:{None:6},
  HubConnectionBuilder: class {
    withUrl(...args:unknown[]) { url(...args); return this }
    configureLogging() { return this }
    build() { const hub = new TestHub(); connections.push(hub); return hub }
  },
}))

const identity = (id:string) => ({ userId:'1', tenant:{ id },permissions:[] } as unknown as Identity)
const App = defineComponent({
  props:{ show:Boolean },
  setup(props) {
    useRealtimeHub(provideActivity(),buildConnection)
    return () => props.show ? [h(PendingBar),h(InboxLink),h(MessagesPage),h(HomePage)] : null
  },
})
const pinia = createPinia()
const router = createRoutes(pinia,createMemoryHistory())
enableAutoUnmount(afterEach)
beforeEach(() => {
  setActivePinia(pinia)
  useSessionStore().current = identity('10')
  setAccessToken('first','refresh')
  start.mockReset()
  url.mockClear()
  connections.length = 0
  api.mockReset()
})
afterEach(() => { useSessionStore().clear(); vi.useRealTimers(); MessagePlugin.closeAll() })

it('updates both inbox views and pending views independently and rejects a previous tenant', async () => {
  let count = 1
  api.mockImplementation(async path => {
    const todos = { total:count, groups:[], items:[] }
    if (path === '/notifications/unread-count') return { unreadCount:count }
    if (path === '/workbench/pending-summary') return todos
    if (path === '/workbench/summary') return { todos,identity:{},shortcuts:[],alerts:[],recentNotices:[] }
    return { total:1,items:[{ id:'1', deliveryState:'SENT',businessType:'SYSTEM_ALERT',title:'Alert '+count }] }
  })
  const view = mount(App,{ props:{show:true},global:{plugins:[router],stubs:{ListPagination:true,ShortcutCard:true}} })
  await flushPromises()
  const hub = connections[0]
  expect(url.mock.calls[0][0]).toBe('https://service.example/prefix/hubs/realtime')
  expect(url.mock.calls[0][1].accessTokenFactory()).toBe('first')
  count = 7
  hub.callbacks.notificationChanged({unreadCount:count})
  hub.callbacks.pendingChanged({tenantId:'other'})
  await flushPromises()
  expect(view.get('.inbox-link .inbox-count').text()).toBe('7')
  expect(view.get('.feed').text()).toContain('Alert 7')
  expect(view.get('.pending-bar').text()).toContain('1')
  expect(view.get('[data-metric=unread] strong').text()).toBe('7')
  expect(view.get('[data-metric=pending] strong').text()).toBe('1')
  hub.callbacks.pendingChanged({tenantId:'10'})
  await flushPromises()
  expect(view.get('.pending-bar').text()).toContain('7')
  expect(view.get('.activity-card [role=tab][aria-selected=true] b').text()).toBe('7')
  expect(view.get('[data-metric=pending] strong').text()).toBe('7')
  hub.callbacks.notificationChanged({unreadCount:0})
  await flushPromises()
  expect(view.find('.inbox-link .inbox-count').exists()).toBe(false)
  expect(view.get('[data-metric=unread] strong').text()).toBe('0')
  view.unmount()
  expect(hub.stop).toHaveBeenCalledOnce()
})

it.each(['negotiate','close'] as const)('stops on %s 401 until the identity is renewed', async stage => {
  vi.useFakeTimers({toFake:['setTimeout','clearTimeout']})
  if (stage === 'negotiate') start.mockRejectedValueOnce(new Error("Failed to complete negotiation with the server: Error: Unauthorized: Status code '401'"))
  mount(App)
  await flushPromises()
  if (stage === 'close') connections[0].close(Object.assign(new Error('Unauthorized'), {statusCode:401}))
  await vi.advanceTimersByTimeAsync(7_200_000)
  expect(start).toHaveBeenCalledTimes(1)
  setAccessToken('', '')
  await vi.advanceTimersByTimeAsync(60_000)
  expect(start).toHaveBeenCalledTimes(1)
  setAccessToken('renewed','new-refresh')
  await flushPromises()
  expect(start).toHaveBeenCalledTimes(2)
  expect(url.mock.calls[1][1].accessTokenFactory()).toBe('renewed')
})

it('backs off on start and disconnect, cancels scheduled retries when signed out', async () => {
  vi.useFakeTimers({toFake:['setTimeout','clearTimeout']})
  start.mockRejectedValueOnce(new Error('offline')).mockRejectedValueOnce(new Error('offline'))
  mount(App)
  await flushPromises()
  for (const interval of [1000,2000]) {
    const before = start.mock.calls.length
    await vi.advanceTimersByTimeAsync(interval - 1)
    expect(start).toHaveBeenCalledTimes(before)
    await vi.advanceTimersByTimeAsync(1)
    expect(start).toHaveBeenCalledTimes(before+1)
  }
  connections[2].close()
  await vi.advanceTimersByTimeAsync(1000)
  expect(start).toHaveBeenCalledTimes(4)
  connections[3].close()
  useSessionStore().clear()
  await vi.advanceTimersByTimeAsync(60000)
  expect(start).toHaveBeenCalledTimes(4)
})

it('replaces connections on token and tenant changes, clears both tokens and redirects only for the live connection', async () => {
  await router.replace('/home')
  const warn = vi.spyOn(MessagePlugin,'warning')
  mount(App)
  await flushPromises()
  setAccessToken('second','new-refresh')
  await flushPromises()
  expect(connections[0].stop).toHaveBeenCalledOnce()
  expect(url.mock.calls[1][1].accessTokenFactory()).toBe('second')
  useSessionStore().current = identity('20')
  await flushPromises()
  expect(connections[1].stop).toHaveBeenCalledOnce()
  connections[1].callbacks.forceLogout({ reason:'stale' })
  expect(getAccessToken()).toBe('second')
  connections[2].callbacks.forceLogout({ reason:'Ended by operator' })
  await flushPromises()
  expect(warn).toHaveBeenCalledWith(t('realtime.logout'))
  expect(getAccessToken()).toBe('')
  expect(getRefreshToken()).toBe('')
  expect(useSessionStore().current).toBeNull()
  expect(connections[2].stop).toHaveBeenCalledOnce()
  await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/login'))
  expect(router.currentRoute.value.query.next).toBe('/home')
})

it('avoids restricted sessions and disconnects before explicit logout', async () => {
  const store = useSessionStore()
  store.current = { ...identity('10'), mustChangePassword:true }
  mount(App)
  await flushPromises()
  expect(start).not.toHaveBeenCalled()
  store.current = identity('10')
  await flushPromises()
  const warn = vi.spyOn(MessagePlugin,'warning')
  api.mockImplementation(async () => {
    expect(connections[0].stop).toHaveBeenCalledOnce()
    connections[0].callbacks.forceLogout({ reason:'REVOKED' })
    return {}
  })
  await store.logout()
  expect(warn).not.toHaveBeenCalled()
  expect(store.current).toBeNull()
})

it('reconciles the initial snapshot after negotiation, ignoring a late start from the old tenant', async () => {
  let complete!: () => void
  start.mockImplementationOnce(() => new Promise<void>(resolve => { complete = resolve }))
  let state!: ReturnType<typeof provideActivity>
  mount(defineComponent({
    setup() {
      state = provideActivity()
      useRealtimeHub(state,buildConnection)
      return () => null
    },
  }))
  await flushPromises()
  expect(state.inbox.value).toBe(0)
  useSessionStore().current = identity('20')
  await flushPromises()
  expect(state.inbox.value).toBe(1)
  expect(state.pending.value).toBe(1)
  complete()
  connections[0].callbacks.notificationChanged({ unreadCount:100 })
  await flushPromises()
  expect(state.inbox.value).toBe(1)
  expect(state.unreadCount.value).toBeUndefined()
})
