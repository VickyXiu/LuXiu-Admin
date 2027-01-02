import * as dialogs from '../src/components/confirmAction'
import { selectOptions } from './controlQueries'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import { actionName, clickAction } from './rowActions'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { defineComponent, h, KeepAlive, ref } from 'vue'
import motionCss from '../src/assets/styles/motion.css?raw'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'
import { useWorkspaceTabs } from '../src/layout/useWorkspaceTabs'
import WorkspacePage from '../src/layout/WorkspacePage.vue'
import DirectoryPage from '../src/modules/organization/pages/DirectoryPage.vue'
import { createPinia, setActivePinia } from 'pinia'
import { ConfigProvider, DatePicker } from 'tdesign-vue-next'
import { adminRoutes } from '../src/router/adminRouteRegistry'
import { useSessionStore, type Identity, type Menu } from '../src/modules/tenancy/composables/sessionStore'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import { ApiError, request } from '../src/utils/apiClient'
import { buckets, command, safeTarget, receiptRate, type Notice } from '../src/modules/collaboration/model/collaboration'
import { dateTime } from '../src/utils/displayFormatters'
import { provideActivity, useActivity } from '../src/modules/collaboration/composables/useActivity'
import PendingBar from '../src/modules/collaboration/components/PendingBar.vue'
import InboxLink from '../src/modules/collaboration/components/InboxLink.vue'
import homeSource from '../src/modules/collaboration/pages/HomePage.vue?raw'
import chartSource from '../src/modules/collaboration/components/WorkbenchCharts.vue?raw'
import shortcutSource from '../src/modules/collaboration/components/ShortcutCard.vue?raw'
import ExpiryCard from '../src/modules/collaboration/components/ExpiryCard.vue'
import HomePage from '../src/modules/collaboration/pages/HomePage.vue'
import OfflineIcon from '../src/components/icons/OfflineIcon.vue'
import NoticeTranslations from '../src/modules/collaboration/components/NoticeTranslations.vue'
import HistoryDialog from '../src/modules/collaboration/components/HistoryDialog.vue'
import NoticesPage from '../src/modules/collaboration/pages/NoticesPage.vue'
import NoticeDetail from '../src/modules/collaboration/components/NoticeDetail.vue'
import NoticeFiles from '../src/modules/collaboration/components/NoticeFiles.vue'
import NoticeDraft from '../src/modules/collaboration/components/NoticeDraft.vue'
import MessagesPage from '../src/modules/collaboration/pages/MessagesPage.vue'
import ReceiptSummary from '../src/modules/collaboration/components/ReceiptSummary.vue'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(),
  readPaginationConfiguration: () => ({ defaultSize: 20, maxSize: 100, sizes: [20,50,100] }),
}))
const api = vi.mocked(request as (path: string, options?: object) => Promise<unknown>)
const id = '9007199254740993'
const path = '/notices/' + id
const record: Notice = {
  id, title: 'Holiday', content: 'Time off', contentFormat: 'PLAIN', noticeType: 'HOLIDAY', priority: 'NORMAL',
  audienceType: 'ALL', audienceIds: [], status: 'DRAFT', receiptMode: 'MANUAL', publishMode: 'APPROVAL',
  contentVersion: 3, version: 8, confirmed: false, confirmedCount: 0, remark: '', updatedAt: '', availableActions: ['approve'],
}
const groups = [{ businessType: 'NOTICE_APPROVAL', count: 19, targetPath: '/notices' }]
it('places workflow first below identity and KPIs, then shortcuts, task health, reports and the tenant plan', async () => {
  const session = useSessionStore()
  session.current = { ...session.current!, permissions:['settings.view','notice.view'] }
  api.mockResolvedValue({
    ...summary, statistics:{ users:20, enabledUsers:17 }, recentNotices:[record],
    activityTrend:[{date:'2026-12-27', logins:12, operations:36}],
    taskHealth:{ total:8, succeeded:7, failed:1, successRate:87.5 },
    quickReports:[{ id, name:'Usage' }], tenantPackage:{ packageName:'Business', enabledUsers:17, totalUsers:20 },
  })
  const view = mount(HomePage, { global:{ stubs:{ ...global.stubs, EChart:true, HistoryDialog:true, NoticeDetail:true } } })
  await flushPromises()
  const rows = ['identity-card','metrics','overview-grid']
  expect(Array.from(view.get('.workbench').element.children)
    .flatMap(el => rows.filter(name => el.classList.contains(name)))).toEqual(rows)
  const identity = view.get('.identity-card')
  expect(identity.getComponent(RouterLinkStub).props('to')).toBe('/account')
  expect(identity.findAll('button').map(button => button.text())).toEqual([t('wave.deliveries'),t('common.refresh')])
  expect(view.findAll('.metrics > .metric').map(card => card.attributes('data-metric')))
    .toEqual(['pending','unread','enabledUsers','notices'])
  expect(view.findAll('.workbench > .metrics > .metric.panel strong').map(n => n.text())).toEqual(['19','0','17 / 20','1'])
  expect(view.findAllComponents(RouterLinkStub).filter(link => link.element.closest('.metrics')).map(link => link.props('to')))
    .toEqual(['/messages?unreadOnly=true','/users'])
  expect(view.get('[data-metric=enabledUsers] .share').text()).toContain('85%')
  expect(view.find('.overview-grid > .activity-card:first-child + .secondary-column').exists()).toBe(true)
  expect(view.get('.secondary-column > .shortcuts + .health-card .center strong').text()).toBe('87.5%')
  expect(view.get('.secondary-column > .health-card + .quick-reports').text()).toContain('Usage')
  expect(view.findAll('e-chart-stub')).toHaveLength(1)
  expect(view.text()).not.toContain(t('workbench.activityTrend'))
  expect(view.get('.quick-reports + .package-card').text()).toContain('Business')
  const tabs = view.findAll('.activity-card [role=tab]')
  expect(tabs).toHaveLength(3)
  expect(tabs[0].attributes('aria-selected')).toBe('true')
  await tabs[0].trigger('keydown', { key: 'End' })
  expect(tabs[2].attributes('aria-selected')).toBe('true')
  expect(view.get('.alerts .quiet-state').text()).toContain(t('workbench.noAlerts'))
  await identity.get('button').trigger('click')
  view.getComponent(HistoryDialog).vm.$emit('close')
  await view.get('button[data-metric=notices]').trigger('click')
  expect(tabs[1].attributes('aria-selected')).toBe('true')
  expect(view.findComponent(HistoryDialog).exists()).toBe(false)
  await view.get('.notice-list button').trigger('click')
  expect(view.getComponent(NoticeDetail).props('id')).toBe(id)
  view.unmount()
})
it('keeps the 2:1 workflow layout independent of chart access and stacks both columns in narrow containers', () => {
  expect(homeSource).toMatch(/\.metrics\s*\{[^}]*repeat\(4,minmax\(0,1fr\)\)/)
  expect(homeSource).toMatch(/@container workbench \(max-width: [\d.]+rem\)\s*\{\s*\.metrics \{ grid-template-columns:repeat\(2,minmax\(0,1fr\)\)/)
  expect(homeSource).toMatch(/\.overview-grid, \.secondary-column\s*\{[^}]*grid-template-columns:minmax\(0,1fr\)/)
  expect(homeSource).toMatch(/@container workbench \(min-width: [\d.]+rem\)\s*\{\s*\.overview-grid \{ grid-template-columns:minmax\(0,2fr\) minmax\(0,1fr\)/)
  expect(homeSource).not.toContain('activityTrend')
  expect(chartSource).toContain('container:health / inline-size')
  expect(chartSource).toMatch(/\.health-ring\s*\{[^}]*aspect-ratio:1/)
  expect(chartSource).toMatch(/@container health \(max-width: [\d.]+rem\)\s*\{\s*\.health-body \{ grid-template-columns:minmax\(0,1fr\)/)
  expect(chartSource).not.toMatch(/(?:height|block-size):\s*\d+px/)
  expect(shortcutSource).toContain('grid-template-columns:repeat(3,minmax(0,1fr))')
  expect(shortcutSource).not.toContain('text-overflow:ellipsis')
})
const summary = { identity: { realName: 'Demo' }, shortcuts: [], todos: { total: 19, groups, items: [] },
  recentNotices: [], alerts: [], tenantExpiry: { expiring7DaysCount: 4, expiredCount: 2, asOfTime: '', timeZone: 'Asia/Shanghai' } }
const deliveries = ['PENDING','SENT','READ','CLOSED','ATTENTION']
const global = { stubs: { RouterLink: RouterLinkStub, ListPagination: true } }
beforeEach(() => {
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  setActivePinia(createPinia())
  useSessionStore().current = { userId: id, tenantId:id, tenant:{id}, isSuperAdmin:false, permissions: ['notice.view','notice.edit','notice.create'] } as Identity
  localeState.code = 'en-US'
  useSessionStore().dicts = { notify_category:[{ value:'NOTICE', label:t('messages.category.NOTICE') }] }
  api.mockReset()
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => { vi.unstubAllGlobals(); vi.restoreAllMocks(); vi.useRealTimers() })

it('restricts targets to the same literal set as the business API including Int64 identifiers', () => {
  for (const target of ['/home','/messages','/messages?category=NOTICE&detail=12','/messages?category=SECURITY','/notices','/notices/mine',path,'/notices/mine?detail=123','/notices?detail=123','/users','/tenants?detail=7','/users?detail=9223372036854775807','/tenants',...buckets.map(k => '/tenants?expiryBucket=' + k)]) {
    expect(safeTarget(target)).toBe(target)
  }
  for (const target of [null,'/notices/mine/123','/notices/manage/123','/messages?category=NOTICE&detail=0','/messages?category=TEST','/messages?category=NOTICE&extra=1','https://example.org','//example.org','/login','/notices/0','/notices/mine?detail=0','/notices?detail=123&extra=1','/notices/manage/9223372036854775808','/notices/9223372036854775808',
    '/users?detail=0','/tenants?detail=9223372036854775808','/users?detail=1&next=2','/users?detail=%31','/notices/%31','/notices/1#x','/tenants?expiryBucket=EXPIRED&x=1','/tenants?expiryBucket=other','/messages\n']) {
    expect(safeTarget(target)).toBeUndefined()
  }
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', children: adminRoutes }] })
  expect(router.resolve('/notices').meta.permission).toBe('notice.view')
  expect(router.resolve('/messages').meta.intentQuery).toBe('category')
  expect(router.resolve(path).params.id).toBe(id)
  expect(router.resolve('/messages').meta.permission).toBeUndefined()
})
it('uses editorial and content revisions on approval, publication and scheduling only', () => {
  for (const action of ['approve','publish','schedule'] as const) {
    expect(command(action, record, '2030-01-01')).toEqual({ path: path + '/' + action, method: 'POST',
      body: { version: 8, contentVersion: 3, ...(action === 'schedule' && { scheduledAt: '2030-01-01' }) } })
  }
  expect(command('cancelSchedule',record)).toEqual({ path: path + '/cancel-schedule', method: 'POST', body: { version: 8 } })
  expect(command('withdraw',record).body).toEqual({ version: 8 })
  expect(command('confirmReceipt',record).body).toBeUndefined()
  expect(command('delete',record)).toEqual({ path, method: 'DELETE' })
})
it('never infers unread users from an unknown or zero audience', async () => {
  const view = mount(ReceiptSummary, { props: { counts: { confirmedCount: 2, expectedReceiptCount: null } } })
  expect(view.text()).not.toContain('%')
  expect(receiptRate({ confirmedCount: 0, expectedReceiptCount: 0 })).toBeUndefined()
  await view.setProps({ counts: { confirmedCount: 2, expectedReceiptCount: 3 } })
  expect(view.text()).toContain('66.7%')
  view.unmount()
})
it('snoozes the current groups, refreshes counts on completion and clears timers', async () => {
  vi.useFakeTimers()
  const timers = vi.getTimerCount()
  let pending = 19
  api.mockImplementation(async () => ({ total: pending, groups }))
  let activity!: ReturnType<typeof useActivity>
  const Child = defineComponent({ setup() { activity = useActivity(); return () => h(PendingBar) } })
  const view = mount(defineComponent({
    setup() { provideActivity(); return () => h(Child) },
  }), { global })
  await flushPromises()
  expect(view.text()).toContain('19')
  await view.get('button').trigger('click')
  expect(view.find('.notice-dialog').exists()).toBe(false)
  pending = 12
  activity.changed()
  await flushPromises()
  expect(view.text()).toContain('12')
  pending = 0
  activity.changed()
  await flushPromises()
  expect(view.find('.notice-dialog').exists()).toBe(false)
  view.unmount()
  await vi.advanceTimersByTimeAsync(0) // TanStack releases inactive snapshots on the next tick.
  expect(vi.getTimerCount()).toBe(timers)
})
it('uses server totals and retries summary failures without exposing platform data in a tenant', async () => {
  api.mockRejectedValueOnce(new Error('Offline')).mockResolvedValue(summary)
  const view = mount(HomePage, { global })
  await flushPromises()
  expect(view.text()).toContain('Offline')
  await view.findAll('button').find(b => b.text() === t('common.retry'))!.trigger('click')
  await flushPromises()
  expect(view.text()).toContain('19')
  expect(view.find('[data-metric=tenantExpiry]').exists()).toBe(false)
  useSessionStore().current = { ...useSessionStore().current!, tenantId:'0',isSuperAdmin:true,tenant:{id:'0',name:'System',code:''}, permissions:['system.tenants.view'] }
  await flushPromises()
  expect(view.find('[data-metric=tenants]').exists()).toBe(false)
  expect(view.get('[data-metric=tenantExpiry] strong').text()).toBe('6')
  view.unmount()
})
it('combines the feeds into tabs and shows expiry only for authorized platform users', async () => {
  const session = useSessionStore()
  session.current = { ...session.current!, tenantId:'0',isSuperAdmin:true,tenant:{id:'0',name:'System',code:''}, permissions: [] }
  api.mockResolvedValue({ ...summary, identity:{...summary.identity,tenantName:'DemoCorp',orgName:'DemoCorp'}, todos: { total: 0, groups: [], items: [] }, statistics: { tenants: 0 } })
  const view = mount(HomePage, { global, attachTo:document.body })
  await flushPromises()
  expect(view.get('.identity-card .avatar').text()).toBe('D')
  expect(view.get('.identity-card h1').text()).toContain('Demo')
  expect(view.get('.identity-card').text().split('DemoCorp')).toHaveLength(2)
  expect(view.get('.identity-card .heading-actions').text()).toContain(t('common.refresh'))
  expect(view.findAll('.workbench > .overview-grid > .activity-card:first-child')).toHaveLength(1)
  expect(view.find('.secondary-column > .shortcuts:first-child').exists()).toBe(true)
  expect(view.get('.activity-card').text()).toContain(t('workbench.pendingHint'))
  expect(view.find('.expiry-card, [data-metric=tenantExpiry], .notices, .package-card').exists()).toBe(false)
  session.current = { ...session.current!, permissions: ['system.tenants.view'] }
  await flushPromises()
  expect(view.findAll('.metrics > .metric').map(card => card.attributes('data-metric')))
    .toEqual(['tenants','tenantExpiry','pending','alerts'])
  expect(view.findAll('.metrics strong').map(el => el.text())).toEqual(['0','6','0','0'])
  expect(view.findAllComponents(RouterLinkStub).filter(link => link.element.closest('.metrics')).map(link => link.props('to'))).toEqual(['/tenants','/tenants'])
  expect(view.get('[data-metric=alerts]').attributes('data-status')).toBe('good')
  expect(view.find('.expiry-card, .notices, .package-card').exists()).toBe(false)
  await view.get('[data-metric=alerts]').trigger('click')
  expect(view.get('[role=tab][aria-selected=true]').text()).toContain(t('workbench.alerts'))
  expect(view.get('.alerts').isVisible()).toBe(true)
  await view.get('[data-metric=pending]').trigger('click')
  expect(view.get('[role=tab][aria-selected=true]').text()).toContain(t('dashboard.pending'))
  expect(view.get('.alerts').isVisible()).toBe(false)
  view.unmount()
})

it('sums expired and next-seven-day renewals only and updates urgency without duplicating the right column', async () => {
  const session = useSessionStore()
  session.current = { ...session.current!, tenantId:'0',isSuperAdmin:true,tenant:{id:'0',name:'System',code:''}, permissions: ['system.tenants.view','ops.view'] }
  const payload = {
    ...summary, statistics:{ tenants:48, onlineSessions:23, users:4 }, quickReports:[{id,name:'Revenue'}],
    taskHealth:{total:3,succeeded:3,failed:0,successRate:100}, tenantPackage:{packageName:'Business'},
  }
  const tenantExpiry = { ...summary.tenantExpiry, expiring30DaysCount: 12, updatedTodayCount: 9 }
  api.mockResolvedValueOnce({ ...payload, tenantExpiry })
    .mockResolvedValueOnce({ ...payload, tenantExpiry: { ...tenantExpiry, expiredCount: 0 } })
    .mockResolvedValueOnce({ ...payload, tenantExpiry: { ...tenantExpiry, expiredCount: 0, expiring7DaysCount: 0 } })
    .mockResolvedValueOnce({ ...payload, tenantExpiry: null })
  const view = mount(HomePage, { global:{stubs:{ ...global.stubs, EChart:true }} })
  await flushPromises()
  expect(view.find('.secondary-column > .shortcuts + .health-card + .quick-reports:last-child').exists()).toBe(true)
  expect(view.find('.expiry-card, .package-card, [data-metric=onlineSessions]').exists()).toBe(false)
  const renewal = () => view.get('[data-metric=tenantExpiry]')
  const refresh = async () => {
    await view.get('.heading-actions button:last-child').trigger('click')
    await flushPromises()
  }
  expect(renewal().get('strong').text()).toBe('6')
  expect(renewal().attributes('data-status')).toBe('bad')
  expect(renewal().findAll('.expiry-summary > span').map(el=>el.text()))
    .toEqual([t('expiry.EXPIRED') + ' 2', t('expiry.EXPIRING_7D') + ' 4'])
  await refresh()
  expect(renewal().get('strong').text()).toBe('4')
  expect(renewal().attributes('data-status')).toBe('warning')
  await refresh()
  expect(renewal().get('strong').text()).toBe('0')
  expect(renewal().attributes('data-status')).toBe('good')
  expect(renewal().text()).toContain(t('monitor.healthy'))
  await refresh()
  expect(view.find('[data-metric=tenantExpiry]').exists()).toBe(false)
  view.unmount()
})

it('preserves individual expiry filter links on the standalone expiry card', async () => {
  const expiry = { ...summary.tenantExpiry, enabledCount:5, disabledCount:0, expiring30DaysCount:5, updatedTodayCount:1 }
  const view = mount(ExpiryCard, { props:{expiry}, global })
  expect(view.findAllComponents(RouterLinkStub).filter(link=>link.element.closest('.expiry-grid')).map(link=>link.props('to')))
    .toEqual(['EXPIRED','EXPIRING_7D','EXPIRING_30D','UPDATED_TODAY'].map(key=>'/tenants?expiryBucket='+key))
  const weights = () => view.findAll('.expiry-track span').map(el => (el.element as HTMLElement).style.flexGrow)
  expect(weights()).toEqual(['2','4','5','1'])
  await view.setProps({expiry:{ ...expiry, expiredCount:0, expiring7DaysCount:0, expiring30DaysCount:0, updatedTodayCount:0 }})
  expect(weights()).toEqual(['0','0','0','0'])
  view.unmount()
})

it('shows all workbench content immediately on first and cached entry with page motion off, but animates local feed changes', async () => {
  api.mockResolvedValue({ ...summary, alerts: [], recentNotices: [record] })
  const style = document.createElement('style')
  style.textContent = motionCss
  document.head.append(style)
  const current = ref(true)
  const view = mount({
    render: () => h('main', { class:'content' }, [
      h(KeepAlive, {}, { default: () => current.value ? h(HomePage) : null }),
    ]),
  }, { attachTo:document.body, global:{ stubs:{ ...global.stubs, transition:false, EChart:true } } })
  try {
    await flushPromises()
    const initial = () => {
      const parts = view.findAll('.overview-grid, .metrics, [role=tabpanel]').filter(el => el.isVisible())
      expect(parts).toHaveLength(3)
      for (const part of parts) expect(getComputedStyle(part.element).animationName).not.toContain('content-in')
    }
    initial()
    const pending = view.get('.overview-grid').element
    await view.get('[data-metric=alerts]').trigger('click')
    expect(getComputedStyle(view.get('.alerts').element).animationName).toBe('content-in')
    expect(view.findAll('[role=tabpanel]').filter(el=>el.isVisible())).toHaveLength(1)
    current.value = false
    await flushPromises()
    current.value = true
    await flushPromises()
    expect(view.get('.overview-grid').element).toBe(pending)
    expect(view.get('.alerts').isVisible()).toBe(true)
    initial()
  } finally { view.unmount(); style.remove() }
})

it('switches feeds by click and keyboard without fetching again and retains notice and alert state', async () => {
  api.mockResolvedValue({ ...summary, unread: { unreadCount: 6 },
    alerts: [{ id: '1', title: 'Warning', read: false, targetPath: '//outside' },
      { id: '2', title: 'Resolved', read: true, targetPath: '/messages' }],
    recentNotices: [record, { ...record, id: '1', confirmed: true }],
  })
  const view = mount(HomePage, { global, attachTo: document.body })
  await flushPromises()
  expect(view.get('[data-group="unread"]').attributes('aria-label')).toBe(t('messages.unreadCount', { count: 6 }))
  expect(view.get('[data-group="NOTICE_APPROVAL"] b').text()).toBe('19')
  expect(view.get('[data-group="unread"] b').text()).toBe('6')
  expect(view.find('.groups + .task-list').exists()).toBe(true)
  expect(view.findAll('.notices .notice-list .activity-line')).toHaveLength(2)
  expect(view.find('.notices h2').exists()).toBe(false)
  expect(view.findAll('.metric-title .metric-icon svg')).toHaveLength(view.findAll('.metric-title').length)
  expect(view.find('.notices .quiet-state').exists()).toBe(false)
  expect(view.findAllComponents(RouterLinkStub).map(link => link.props('to'))).toEqual(expect.arrayContaining(['/notices','/messages?unreadOnly=true']))
  expect(view.findAll('.metrics strong').map(el=>el.text())).toEqual(['19','6','1','2'])
  expect(view.get('[data-metric=alerts]').attributes('data-status')).toBe('bad')
  const [tasks, notices, alerts] = view.findAll('[role=tab]')
  expect(tasks.get('b').text()).toBe('19')
  expect(alerts.get('b').text()).toBe('2')
  expect(view.get('.alerts').isVisible()).toBe(false)
  await view.get('button[data-metric=alerts]').trigger('click')
  expect(document.activeElement).toBe(alerts.element)
  expect(alerts.attributes('aria-selected')).toBe('true')
  expect(view.get('.alerts').isVisible()).toBe(true)
  expect(view.get('.groups').isVisible()).toBe(false)
  expect(view.findAll('.alerts .unread')).toHaveLength(1)
  expect(view.find('.alerts .unread a').exists()).toBe(false)
  await alerts.trigger('keydown', { key: 'ArrowLeft' })
  expect(document.activeElement).toBe(notices.element)
  expect(view.get('.notices').isVisible()).toBe(true)
  await notices.trigger('keydown', { key:'ArrowLeft' })
  expect(document.activeElement).toBe(tasks.element)
  expect(tasks.attributes('aria-selected')).toBe('true')
  expect(view.get('.groups').isVisible()).toBe(true)
  expect(api).toHaveBeenCalledTimes(1)
  expect(view.get('.notices .waiting').text()).toContain(t('dashboard.confirm'))
  expect(view.get('.notices .confirmed').text()).toContain(t('notice.confirmed'))
  expect(view.get('.notices .sys-dict').text()).toBe('—')
  expect(view.text()).not.toContain(record.priority)
  expect(view.findAllComponents(RouterLinkStub).map(link => link.props('to'))).toContain('/messages?category=NOTICE')
  view.unmount()
})

it('round trips shortcuts by current visible menu code in the selected order', async () => {
  const menus = ['/notices','/messages'].map((routePath,i) => ({
    id: String(i), code:'code' + i, title:routePath, routePath, visible:true, superAdminOnly:false, menuType:'ROUTE', sortNo:i,
  })) as Menu[]
  useSessionStore().menus = menus
  api.mockResolvedValueOnce({ ...summary, shortcuts: menus }).mockResolvedValueOnce([...menus].reverse())
  const view = mount(HomePage, { global: { stubs: { RouterLink: RouterLinkStub, PageDialog: { template:'<div><slot/><slot name="footer"/></div>' } } } })
  await flushPromises()
  await view.findAll('button').find(b => b.text() === t('dashboard.configure'))!.trigger('click')
  const picker = view.getComponent(AdaptiveSelect)
  expect(picker.props()).toMatchObject({ multiple:true, filterable:true, modelValue:['code0','code1'] })
  expect(selectOptions(picker).map(option => option.label)).toEqual(['/notices','/messages'])
  picker.vm.$emit('update:modelValue', ['code0'])
  await flushPromises()
  expect(view.findAll('.order-row')).toHaveLength(1)
  picker.vm.$emit('update:modelValue', ['code0','code1'])
  await flushPromises()
  await view.findAll('.order-row')[1].get('button').trigger('click')
  await view.findAll('button').find(b => b.text() === t('common.save'))!.trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/workbench/shortcuts', { method: 'PUT', body: { menuCodes:['code1','code0'] } })
  expect(view.get('.shortcuts nav').findAll('a').map(link => link.text())).toEqual(['/messages','/notices'])
  expect(view.findAll('.shortcuts nav .shortcut-icon svg')).toHaveLength(2)
  expect(api).toHaveBeenCalledTimes(2)
  view.unmount()
})
it('uses the dedicated audience selector and clears old IDs when the audience changes', async () => {
  api.mockResolvedValueOnce({ users: [{ id, realName: 'Sam' }], roles: [{ id:'4', name:'Ops', code:'ops' }], orgs:[] })
    .mockResolvedValueOnce({publishMode:'DIRECT',contentFormat:'HTML',receiptMode:'AUTO'})
    .mockResolvedValueOnce(record)
  const view = mount(NoticeDraft, { props: { notice:{ ...record, audienceType:'USER', audienceIds:[id] } },
    global: { stubs: { PageDialog: { template:'<div><slot/><slot name="footer"/></div>' } } } })
  await flushPromises()
  expect(api.mock.calls[0][0]).toBe('/notices/audience-options')
  const selects = view.findAllComponents(AdaptiveSelect)
  selects.find(s => s.props('modelValue') === 'USER')!.vm.$emit('update:modelValue','ROLE')
  await flushPromises()
  await view.get('form').trigger('submit')
  expect(api).toHaveBeenCalledTimes(2)
  view.findAllComponents(AdaptiveSelect).find(s => s.props('multiple'))!.vm.$emit('update:modelValue',['4'])
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith(path, { method:'PUT', body:expect.objectContaining({
    audienceIds:['4'], audienceType:'ROLE', version:8, contentVersion:3,
  }) })
  expect(view.emitted('saved')).toBeTruthy()
  view.unmount()
})
it('handles only current available actions and reads the latest notice after approval', async () => {
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  api.mockResolvedValueOnce(record).mockResolvedValueOnce({}).mockResolvedValueOnce({ ...record, status:'APPROVED', availableActions:['publish'] })
  const view = mount(NoticeDetail, { props:{id,perspective:'manage'},global:dialog })
  await flushPromises()
  expect(view.findAll('footer button')).toHaveLength(1)
  await view.get('footer button').trigger('click')
  await flushPromises()
  expect(api.mock.calls.map(call => call[0])).toEqual([path+'/manage',path + '/approve',path+'/manage'])
  expect(view.get('footer').text()).toContain(t('notice.publishNow'))
  view.unmount()
})
it('renders all five states and keeps business pending when a notification is read', async () => {
  const router = createRouter({ history: createMemoryHistory(), routes:[{ path:'/messages', component:MessagesPage }] })
  await router.push('/messages')
  let read = false
  api.mockImplementation(async url => {
    if (url === '/workbench/pending-summary') return { total:19, groups }
    if (url === '/notifications/unread-count') return { unreadCount:read ? 0 : 1 }
    if (url === '/notifications/0/read') { read = true; return { updatedCount:1 } }
    return { total:5, items:deliveries.map((state,i) => ({ id:String(i), title:state, businessType:'NOTICE_APPROVAL',
      deliveryState:i || !read ? state : 'READ', businessClosed:false, targetPath:'//example.org' })) }
  })
  const view = mount(defineComponent({ setup() { provideActivity(); return () => [h(PendingBar), h(InboxLink), h(MessagesPage)] } }),
    { global: { plugins:[router], stubs:{ ListPagination:true } } })
  await flushPromises()
  for (const state of deliveries) expect(view.text()).toContain(t('delivery.' + state))
  const tags = view.findAll('.feed tbody tr').map(row=>row.findAll('.t-tag--light-outline')[1])
  expect(tags.map(tag=>tag.classes().find(c=>/^t-tag--(primary|warning|success|danger|default)$/.test(c))))
    .toEqual(['t-tag--warning','t-tag--primary','t-tag--default','t-tag--success','t-tag--danger'])
  expect(tags[1].attributes('data-tone')).toBe('info')
  expect(view.findAll('button').some(b => actionName(b) === t('messages.open'))).toBe(false)
  await view.findAll('.feed tbody tr button').find(button => actionName(button) === t('messages.markRead'))!.trigger('click')
  await flushPromises()
  expect(read).toBe(true)
  expect(view.get('.pending-bar').text()).toContain('19')
  expect(view.get('.feed tbody tr').text()).toContain(t('messages.openBusiness'))
  expect(view.find('.inbox-link .inbox-count').exists()).toBe(false)
  expect(api.mock.calls.filter(([url]) => url === '/workbench/pending-summary')).toHaveLength(1)
  view.unmount()
})

it('reapplies expiry links but preserves tab filters and reads back after a versioned renewal', async () => {
  vi.stubGlobal('ResizeObserver', class { observe() {} unobserve() {} disconnect() {} })
  vi.stubGlobal('scrollTo', vi.fn())
  const session = useSessionStore()
  session.current = { ...session.current!, tenantId:'0',isSuperAdmin:true,tenant:{id:'0',name:'System',code:''},
    permissions:['system.tenants.view','system.tenants.manage'] }
  session.dicts.tenant_expiry_bucket = [{value:'EXPIRED',label:'Expired contracts'}]
  let workspace!: ReturnType<typeof useWorkspaceTabs>
  const Host = defineComponent({
    setup() {
      provideActivity()
      workspace = useWorkspaceTabs()
      return () => h('section',workspace.tabs.map(tab => h(KeepAlive,{ key:tab.serial },{
        default: () => workspace.current.value === tab || tab.mounting ? h(WorkspacePage,{ tab }) : null,
      })))
    },
  })
  const tenant = adminRoutes.find(route => route.path === 'tenants')!
  const router = createRouter({ history:createMemoryHistory(), routes:[{ path:'/', component:Host, children:[
    { path:'home', component:HomePage }, { path:'tenants', component:DirectoryPage, props:{resource:'tenants'}, meta:tenant.meta },
  ] }] })
  let renewed = false
  api.mockImplementation(async url => {
    if (url === '/workbench/summary') return { ...summary, tenantExpiry:{ ...summary.tenantExpiry, expiredCount:renewed ? 0 : 1 } }
    if (url === '/tenants/' + id + '/expire-time') { renewed = true; return {} }
    return { total:renewed ? 0 : 1, items:renewed ? [] : [{ id, name:'Acme', version:6, status:1, expireTime:'2024-03-03T12:00:00Z' }] }
  })
  await router.push('/home')
  const view = mount(RouterView, { attachTo:document.body, global:{ plugins:[router], stubs:{
    ListPagination:true, TableRightToolbar:true, PageDialog:{template:'<div><slot/><slot name="footer"/></div>'},
  } } })
  await flushPromises()
  const destination = '/tenants?expiryBucket=EXPIRED'
  await router.push(destination)
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/tenants',{signal:expect.any(AbortSignal),query:expect.objectContaining({expiryBucket:'EXPIRED',page:1})})
  workspace.current.value!.state.searches['/tenants'].filters.keyword = 'Test'
  await router.push('/home')
  await workspace.navigate('/tenants')
  expect(workspace.current.value!.state.searches['/tenants'].filters.keyword).toBe('Test')
  await router.push('/home')
  await router.push(destination)
  await flushPromises()
  expect(workspace.current.value!.state.searches['/tenants'].filters.keyword).toBeUndefined()
  const expiry = view.findAllComponents(AdaptiveSelect).find(item => item.props('ariaLabel') === t('workbench.expiry'))!
  expect(expiry.props('modelValue')).toBe('EXPIRED')
  expect(selectOptions(expiry).map(item => item.label)).toEqual(['Expired contracts'])
  const acme = view.get('.t-table tbody tr')
  expect(acme.text()).toContain('Acme')
  await clickAction(view,t('space.renew'))
  const next = new Date('2030-03-03T12:00:00Z')
  const picker = view.getComponent(DatePicker)
  expect(picker.props('enableTimePicker')).toBe(true)
  expect(picker.props('modelValue')).toBe('2024-03-03T12:00:00Z')
  picker.vm.$emit('update:modelValue', next)
  await flushPromises()
  await view.findAll('button').find(button => button.text() === t('common.save'))!.trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/tenants/' + id + '/expire-time',{method:'PUT',body:{version:6,expireTime:next}})
  expect(api).toHaveBeenLastCalledWith('/tenants',{signal:expect.any(AbortSignal),query:expect.objectContaining({expiryBucket:'EXPIRED'})})
  await router.push('/home')
  await flushPromises()
  const renewedCard = view.get('a[data-metric=tenantExpiry][href="/tenants"]')
  expect(renewedCard.get('strong').text()).toBe('4')
  expect(renewedCard.get('.expiry-summary span').text()).toBe(t('expiry.EXPIRED') + ' 0')
  view.unmount()
})

it('reloads cached detail on return from an older message and confirms a manual receipt only on click', async () => {
  const router = createRouter({ history:createMemoryHistory(), routes:[
    {path:'/notices/mine',component:NoticeDetail,props:{id,perspective:'mine'}}, {path:'/messages',component:{template:'<p>Inbox</p>'}},
  ] })
  let revision = 3
  let confirmed = false
  api.mockImplementation(async url => {
    if (url.endsWith('/confirm-receipt')) confirmed = true
    return { ...record, title:'Revision ' + revision, status:'PUBLISHED', confirmed, availableActions:confirmed ? [] : ['confirmReceipt'] }
  })
  await router.push('/notices/mine?detail='+id)
  const view = mount(defineComponent({ template:'<router-view v-slot="{ Component }"><keep-alive><component :is="Component"/></keep-alive></router-view>' }),
    {global:{plugins:[router],...dialog}})
  await flushPromises()
  await router.push('/messages')
  revision++
  await router.push('/notices/mine?detail='+id)
  await flushPromises()
  expect(view.text()).toContain('Revision 4')
  expect(confirmed).toBe(false)
  await view.get('footer button').trigger('click')
  await flushPromises()
  expect(confirmed).toBe(true)
  expect(view.find('footer button').exists()).toBe(false)
  view.unmount()
})

it('filters account lock notices as SYSTEM_ALERT and loads delivery labels from the tenant dictionary',async()=>{
  const router = createRouter({history:createMemoryHistory(),routes:[{path:'/messages',component:MessagesPage}]})
  await router.push('/messages')
  useSessionStore().dicts = {notify_delivery_state:[{value:'SENT',label:'Delivered to inbox'}],
    notify_category:[{value:'SECURITY',label:'Workspace security'}],
    notify_business_type:[{value:'SYSTEM_ALERT',label:'Security alert'},{value:'OA_CC',label:'Copy for review'}]}
  api.mockResolvedValue({items:[{id:'18',title:'ACCOUNT_LOCKED',category:'SECURITY',businessType:'SYSTEM_ALERT',deliveryState:'SENT'}],total:1})
  const view = mount(MessagesPage,{global:{plugins:[router],stubs:global.stubs}})
  await flushPromises()
  const select = (key:string) => view.findAllComponents(AdaptiveSelect).find(s=>s.props('placeholder')===t(key))!
  const business = select('wave.business')
  expect(selectOptions(business).map(o => o.value))
    .toEqual(['SYSTEM_ALERT','OA_CC'])
  expect(selectOptions(select('messages.category.label')).map(o=>o.label)).toEqual(['Workspace security'])
  expect(selectOptions(select('messages.delivery')).map(o => o.label)).toEqual(['Delivered to inbox'])
  expect(view.get('.feed tbody tr').text()).toContain('Delivered to inbox')
  expect(view.get('.feed tbody tr').text()).toContain('Security alert')
  business.vm.$emit('update:modelValue','SYSTEM_ALERT')
  business.vm.$emit('change','SYSTEM_ALERT')
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[1]).toMatchObject({query:{businessType:'SYSTEM_ALERT'}})
  view.unmount()
})
it('filters a category and marks it read without offering deletion or selection',async()=>{
  const router = createRouter({ history:createMemoryHistory(),routes:[{path:'/messages',component:MessagesPage}] })
  await router.push('/messages')
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  const items = ['7','13'].map(id=>({id,title:id,category:'NOTICE',deliveryState:'SENT',businessClosed:false}))
  api.mockImplementation(async (url,options) => (options as RequestInit)?.method ? {updatedCount:1} : {items:[...items],total:2})
  const view = mount(MessagesPage,{global:{plugins:[router],stubs:global.stubs}})
  await flushPromises()
  const filter = view.findAllComponents(AdaptiveSelect).find(select=>select.props('placeholder') === t('messages.category.label'))!
  const categoryButton = () => view.findAll('.heading-actions button').find(b=>b.text()===t('messages.readCategory'))!
  expect(categoryButton().attributes('disabled')).toBeDefined()
  expect(view.findAll('.heading-actions button')).toHaveLength(3)
  filter.vm.$emit('update:modelValue','NOTICE')
  filter.vm.$emit('change','NOTICE')
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[1]).toMatchObject({query:{category:'NOTICE'}})
  expect(categoryButton().attributes('disabled')).toBeUndefined()
  await categoryButton().trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/notifications/read-all',{method:'POST',body:{category:'NOTICE'}})
  filter.vm.$emit('update:modelValue','')
  await flushPromises()
  expect(categoryButton().attributes('disabled')).toBeDefined()
  expect(view.find('.feed tbody tr input[type=checkbox], .t-checkbox').exists()).toBe(false)
  expect(view.findAll('.feed tbody tr button').map(actionName)).not.toContain(t('common.delete'))
  expect(view.findAll('.heading-actions button')).toHaveLength(3)
  expect(view.find('.t-switch').exists()).toBe(true)
  view.unmount()
})
const dialog = { stubs:{ListPagination:true,PageDialog:{
  props:['beforeClose'],template:'<div><button v-if="beforeClose" class="dialog-close" @click="beforeClose()"/><slot/><slot name="footer"/></div>',
}} }
it('saves only changed notice translations with both versions, including an explicit clear',async()=>{
  api.mockResolvedValueOnce({...record,translations:[{langCode:'zh-CN',title:'Older',content:'Old body'}]}).mockResolvedValueOnce({})
  const view = mount(NoticeTranslations,{global:dialog,props:{id}})
  await view.get('button').trigger('click')
  await flushPromises()
  await view.get('input').setValue('')
  await view.get('textarea').setValue('New body')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[1]).toEqual([path+'/translations',{method:'PUT',body:{version:8,contentVersion:3,
    translations:[{langCode:'zh-CN',title:'',content:'New body'}]}}])
  expect(view.emitted('saved')).toHaveLength(1)
  view.unmount()
})
it('edits the original text from the management endpoint without a separate translation request',async()=>{
  const view = await noticeView('manage',{...record,availableActions:['edit'],title:'Original title',content:'Original body'})
  api.mockResolvedValueOnce({publishMode:'DIRECT',contentFormat:'PLAIN',receiptMode:'AUTO'})
  await view.findAll('button').find(b=>actionName(b)===t('common.edit'))!.trigger('click')
  await flushPromises()
  expect(view.getComponent(NoticeDraft).props('notice')).toMatchObject({title:'Original title',content:'Original body'})
  view.unmount()
})
it('shows zero counts, hides absent counts, and only offers history for an authorized domain',async()=>{
  api.mockResolvedValue({...summary,statistics:{users:0,roles:2,orgs:null},unread:{unreadCount:3}})
  const view = mount(HomePage,{global})
  await flushPromises()
  expect(view.findAll('.metrics a')).toHaveLength(2)
  expect(view.get('[data-metric=enabledUsers] strong').text()).toBe('— / 0')
  expect(view.get('[data-metric=unread] strong').text()).toBe('3')
  expect(view.find('[data-metric=roles], .share').exists()).toBe(false)
  expect(view.text()).not.toContain(t('wave.deliveries'))
  view.unmount()
})
it('retains the four personal metrics and omits unavailable charts and admin cards for a member',async()=>{
  api.mockResolvedValue({...summary,statistics:{users:null,onlineSessions:null},activityTrend:[{date:'2026-12-30',logins:121,operations:456}],taskHealth:null,quickReports:[],tenantPackage:null})
  const view = mount(HomePage,{global})
  await flushPromises()
  expect(view.findAll('.metrics > .metric').map(card=>card.attributes('data-metric'))).toEqual(['pending','unread','notices','alerts'])
  expect(view.findAll('.metrics strong').map(el=>el.text())).toEqual(['19','0','0','0'])
  expect(view.find('.health-card,.trend-card,.quick-reports,.package-card,.expiry-card').exists()).toBe(false)
  expect(view.get('.activity-card [role="tablist"]').text()).toContain(t('dashboard.pending'))
  expect(view.find('.activity-card + .secondary-column > .shortcuts:only-of-type').exists()).toBe(true)
  expect(view.find('.activity-card .notices[role=tabpanel]').exists()).toBe(true)
  expect(view.get('.notices .quiet-state').text()).toContain(t('dashboard.noNotices'))
  expect(view.find('.notices .notice-list').exists()).toBe(false)
  view.unmount()
})
it('opens a pending approval from the workbench and only accepts scoped OA deep links',async()=>{
  const targetPath='/oa/tasks?taskId='+id
  api.mockResolvedValue({...summary,todos:{total:1,groups:[{businessType:'OA_APPROVAL',count:1,targetPath:'/oa/tasks'}],
    items:[{id:'oa1',businessType:'OA_APPROVAL',businessId:id,targetPath,title:'Expense review'}]}})
  const view=mount(HomePage,{global})
  await flushPromises()
  expect(view.findAllComponents(RouterLinkStub).map(link=>link.props('to'))).toEqual(expect.arrayContaining(['/oa/tasks',targetPath]))
  expect(view.get('[data-group=OA_APPROVAL]').text()).toContain(t('business.OA_APPROVAL'))
  for(const path of ['/oa/tasks?ccId=2','/oa/instances?detail=63'])expect(safeTarget(path)).toBe(path)
  for(const path of ['/oa/tasks?ccId=0','/oa/tasks?taskId=1&ccId=2','/oa/instances?taskId=2','/oa/tasks?taskId=9223372036854775808'])expect(safeTarget(path)).toBeUndefined()
  view.unmount()
})
it('keeps metric icons distinct and only links the online count with operations access',async()=>{
  const statistics = { tenants:4, orgs:2, users:20, enabledUsers:17, roles:5, positions:7, onlineSessions:3 }
  api.mockResolvedValue({...summary,statistics})
  const view = mount(HomePage,{global})
  await flushPromises()
  const icons=view.findAllComponents(OfflineIcon).filter(icon=>icon.element.closest('.metrics')).map(icon=>icon.props('name'))
  expect(view.findAll('.metrics > .metric').map(card=>card.attributes('data-metric'))).toEqual(['pending','unread','enabledUsers','onlineSessions'])
  expect(new Set(icons).size).toBe(4)
  expect(icons.every(icon => icon.startsWith('ri:'))).toBe(true)
  expect(view.get('.share').text()).toContain('85%')
  expect(view.get('div[data-metric="onlineSessions"] strong').text()).toBe('3')
  const session=useSessionStore()
  session.current={...session.current!,permissions:['ops.view']}
  await flushPromises()
  expect(view.findAllComponents(RouterLinkStub).map(item=>item.props('to'))).toContain('/online-users')
  view.unmount()
})
it('uses enterprise permissions while acting for a tenant and treats zero online sessions as available', async () => {
  const session = useSessionStore()
  session.current = { ...session.current!, isSuperAdmin:true, originTenantId:'0', permissions:['ops.view','system.tenants.view'] }
  api.mockResolvedValueOnce({ ...summary, statistics:{ tenants:9, users:3, enabledUsers:2, onlineSessions:0 } })
    .mockResolvedValueOnce({ ...summary, statistics:{ tenants:9, users:null, onlineSessions:7 } })
  const view = mount(HomePage,{global})
  await flushPromises()
  expect(view.get('[data-metric=onlineSessions] strong').text()).toBe('0')
  expect(view.get('[data-metric=enabledUsers] .share').text()).toContain('66.67%')
  expect(view.find('[data-metric=tenantExpiry], [data-metric=tenants]').exists()).toBe(false)
  await view.get('.heading-actions button:last-child').trigger('click')
  await flushPromises()
  expect(view.findAll('.metrics > .metric').map(card=>card.attributes('data-metric'))).toEqual(['pending','unread','notices','alerts'])
  view.unmount()
})
it('shows the tenant plan, server expiry days and scoped reports in the supplied order with exact string IDs',async()=>{
  const session=useSessionStore()
  const quickReports=[id,'14','12','10','7','5','2'].map(value=>({id:value,name:'Report '+value}))
  const plan={packageName:'Business',enabledUsers:6,totalUsers:8,daysRemaining:7,expiresAt:'2030-07-18T12:00:00Z'}
  api.mockResolvedValue({...summary,tenantPackage:plan,quickReports:[{id:'1&next=2'},...quickReports]})
  const view = mount(HomePage,{global})
  await flushPromises()
  const card = view.get('.package-card')
  expect(card.text()).toContain('Business')
  expect(card.text()).toContain('2030')
  expect(card.get('.waiting').text()).toBe('7')
  expect(card.get('.usage').text()).toContain('6 / 8 · 75%')
  expect(card.get('[role="progressbar"]').attributes('aria-valuenow')).toBe('75')
  expect(view.findAllComponents(RouterLinkStub).filter(link=>link.element.closest('.quick-reports')).map(link=>link.props('to')))
    .toEqual(quickReports.slice(0,6).map(r=>'/reports?reportId='+r.id))
  session.current={...session.current!,tenantId:'0',isSuperAdmin:true,tenant:{...session.tenant!,id:'0'}}
  await flushPromises()
  expect(view.find('.package-card').exists()).toBe(false)
  view.unmount()
})
it('never fabricates an expiry or account percentage for an indefinite plan with no accounts',async()=>{
  api.mockResolvedValue({...summary,statistics:{users:0,enabledUsers:0},
    tenantPackage:{packageName:'Basic',expiresAt:null,daysRemaining:null,enabledUsers:0,totalUsers:0}})
  const view=mount(HomePage,{global})
  await flushPromises()
  expect(view.get('.package-card').text()).toContain(t('platform.indefinite'))
  expect(view.get('[data-metric=enabledUsers] strong').text()).toBe('0 / 0')
  expect(view.text()).not.toContain(t('workbench.daysRemaining'))
  expect(view.text()).not.toMatch(/NaN|Infinity|0%/)
  expect(view.find('[role="progressbar"],.share').exists()).toBe(false)
  view.unmount()
})
it('opens the unread capsule with the matching query and clears that filter when navigating to all messages',async()=>{
  const router=createRouter({history:createMemoryHistory(),routes:[{path:'/',children:adminRoutes}]})
  await router.push('/messages?unreadOnly=true')
  api.mockResolvedValue({items:[],page:1,total:0,pageSize:20})
  const view=mount(MessagesPage,{global:{plugins:[router],stubs:dialog.stubs}})
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/notifications',expect.objectContaining({query:expect.objectContaining({unreadOnly:true})}))
  await router.push('/messages')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/notifications',expect.objectContaining({query:expect.objectContaining({unreadOnly:false})}))
  view.unmount()
})
it.each([true,false])('paginates the history for locks=%s and preserves the unlocked filter',async locks=>{
  const endpoint = locks ? '/users/lock-history' : '/expiry-reminders/deliveries'
  api.mockResolvedValue({total:1,items:[{id,account:'staff',userId:id,tenantId:id,tenantName:'Northwind',locked:false,channel:'EMAIL',days:5}]})
  const view = mount(HistoryDialog,{global:dialog,props:{locks}})
  await flushPromises()
  expect(api.mock.calls[0][0]).toBe(endpoint)
  expect(view.text()).not.toContain(id)
  expect(view.text()).toContain(locks ? 'staff' : 'Northwind')
  if (locks) {
    expect(view.text()).toContain(t('wave.released'))
    view.getComponent(AdaptiveSelect).vm.$emit('update:modelValue',false)
    await view.get('form').trigger('submit')
    await flushPromises()
    expect(api.mock.calls[1][1]).toMatchObject({query:{locked:false,page:1}})
  } else expect(view.text()).toContain(t('wave.queueHint'))
  view.unmount()
})

async function noticeView(perspective:'mine'|'manage', data:object) {
  const router = createRouter({ history:createMemoryHistory(),routes:[{path:'/',children:adminRoutes}] })
  const url = '/notices/'+perspective+'/'+id
  await router.push(url)
  expect(router.currentRoute.value.fullPath).toBe((perspective === 'mine' ? '/messages?category=NOTICE&detail=' : '/notices?detail=') + id)
  api.mockResolvedValueOnce(data)
  const view = mount(NoticeDetail,{props:{perspective,id},global:{plugins:[router],...dialog}})
  await flushPromises()
  return view
}
it.each(['en-US','zh-CN'])('separates manager reads from receipt confirmation and checks reach before a versioned publish (%s)',async code=>{
  localeState.code = code
  const row = {...record,availableActions:['publish','confirmReceipt'],readCount:7,unreadCount:12}
  const view = await noticeView('manage',row)
  expect(api.mock.calls[0][0]).toBe(path+'/manage')
  expect(view.text()).toContain(t('wave.readStats',{read:7,unread:12}))
  expect(view.findAll('footer button')).toHaveLength(1)
  api.mockResolvedValueOnce({notice:row,recipientCount:7,departments:[{id:'1',name:'Sales',count:5}],roles:[{id:'2',name:'Staff',count:7}],
    excludedCount:4,excluded:{DISABLED:1,OUTSIDE_AUDIENCE:3},recipients:[{id,realName:'Alice'}],truncated:true})
  await view.get('footer button').trigger('click')
  await flushPromises()
  expect(api.mock.calls.map(call=>call[0])).toEqual([path+'/manage',path+'/publish-preview'])
  expect(view.text()).toContain(code === 'zh-CN' ? '预计送达 7 人' : 'Estimated recipients: 7')
  expect(view.text()).not.toMatch(/\{(?:roles|users|count)\}/)
  for(const value of ['Sales','Staff','Alice',t('wave.sample'),t('wave.excluded',{count:4,disabled:1,outside:3})]) expect(view.text()).toContain(value)
  api.mockResolvedValueOnce({}).mockResolvedValueOnce({...record,status:'PUBLISHED',availableActions:[]})
  await view.findAll('button').filter(button=>button.text()===t('notice.publishNow')).at(-1)!.trigger('click')
  await flushPromises()
  expect(api.mock.calls[2]).toEqual([path+'/publish',{method:'POST',body:{version:8,contentVersion:3}}])
  expect(api.mock.calls[3][0]).toBe(path+'/manage')
  view.unmount()
})
it('reloads on a changed revision without resubmitting publication',async()=>{
  const row = {...record,availableActions:['publish']}
  const view = await noticeView('manage',row)
  const latest = {...row,version:9,title:'Revised'}
  api.mockResolvedValueOnce({notice:latest}).mockResolvedValueOnce(latest)
  await view.get('footer button').trigger('click')
  await flushPromises()
  expect(api.mock.calls.map(call=>call[0])).toEqual([path+'/manage',path+'/publish-preview',path+'/manage'])
  expect(view.text()).toContain(latest.title)
  view.unmount()
})
it('uses scoped attachment delivery without file permissions on the recipient route',async()=>{
  const view = await noticeView('mine',{...record,read:true,availableActions:['edit','confirmReceipt'],
    attachments:[{id:'7',originalName:'staff.txt',sizeBytes:2,canPreview:true}]})
  expect(api.mock.calls[0][0]).toBe('/notices/mine/'+id)
  expect(view.get('footer').text()).toBe(t('notice.confirmReceipt'))
  api.mockResolvedValueOnce(new Blob(['data'],{type:'text/plain'}))
  await view.findAll('button').find(b=>b.text()===t('common.preview'))!.trigger('click')
  await flushPromises()
  expect(api.mock.calls[1]).toEqual([path+'/attachments/7/preview',{blob:true}])
  expect(api).toHaveBeenCalledTimes(2)
  view.unmount()
})
it('opens the notice editor directly at full form size after loading its defaults', async () => {
  let finish!: (value: unknown) => void
  api.mockImplementationOnce(() => new Promise(resolve => { finish = resolve }))
  const view = mount(NoticeDraft,{attachTo:document.body, global:{stubs:{NoticeFiles:true, RichTextEditor:true}}})
  try {
    await flushPromises()
    expect(document.querySelector('.page-dialog')).toBeNull()
    finish({publishMode:'DIRECT',receiptMode:'AUTO',contentFormat:'PLAIN',attachmentSource:'LIBRARY'})
    await flushPromises()
    expect(document.querySelectorAll('.page-dialog')).toHaveLength(1)
    expect(document.querySelector('.page-dialog form.notice-form')).toBeTruthy()
  } finally { view.unmount() }
})

it('空草稿按屏幕顺序逐项校验，聚焦首个错误并为正文标明必填', async () => {
  Object.assign(useSessionStore().dicts, {
    notice_type:[{value:'TEAM',label:'团队'}], notice_priority:[{value:'HIGH',label:'高'}],
    notice_audience:[{value:'ALL',label:'所有人'}],
  })
  api.mockResolvedValueOnce({publishMode:'DIRECT',receiptMode:'AUTO',contentFormat:'PLAIN',attachmentSource:'LIBRARY'})
  const view = mount(NoticeDraft, {attachTo:document.body, global:dialog})
  try {
    await flushPromises()
    expect(view.get('.notice-body-head h2 .required').text()).toBe('*')
      const body = view.get('form').element.parentElement!
      body.classList.add('t-dialog__body')
      body.getBoundingClientRect = () => new DOMRect(16,126,358,552.47)
    for (const [field,value] of [['title','任意标题'],['noticeType','TEAM'],['priority','HIGH'],['audienceType','ALL'],['content','内容']]) {
        if (field === 'content') {
          // 手机端富文本控件超过一屏，首个报错下缘原先被页脚遮住 10.05px。
          body.scrollTop = 354
          const area = view.get<HTMLElement>('[data-field="content"]').element
          area.getBoundingClientRect = () => new DOMRect(32,119 + 354 - body.scrollTop,310,569.52)
          const hint = area.querySelector<HTMLElement>('.field-error')!
          hint.getBoundingClientRect = () => new DOMRect(32,666.52 + 354 - body.scrollTop,310,22)
        }
      await view.get('form').trigger('submit')
      await flushPromises()
      const row = view.get('[data-field="' + field + '"]')
      expect(row.get('.field-error[role="alert"]').text()).not.toBe('')
      expect(row.element.contains(document.activeElement)).toBe(true)
      if (field === 'title') await row.get('input').setValue(value)
        else if (field === 'content') {
          const hint = row.get('.field-error').element.getBoundingClientRect()
          expect(hint.top).toBeGreaterThanOrEqual(body.getBoundingClientRect().top + 16)
          expect(hint.bottom).toBeLessThanOrEqual(body.getBoundingClientRect().bottom - 16)
          await row.get('textarea').setValue(value)
        }
      else row.getComponent(AdaptiveSelect).vm.$emit('update:modelValue',value)
      await flushPromises()
    }
    expect(view.find('.field-error').exists()).toBe(false)
    expect(api).toHaveBeenCalledTimes(1)
  } finally { view.unmount() }
})

it('applies enabled dictionary and enterprise defaults, previews without saving, then saves the same draft',async()=>{
  Object.assign(useSessionStore().dicts,{notice_type:[{value:'X',isDefault:true,status:2},{value:'TEAM',status:1,isDefault:true}],notice_priority:[{value:'LOW'},{value:'HIGH',isDefault:true}]})
  api.mockResolvedValueOnce({publishMode:'DIRECT',receiptMode:'AUTO',contentFormat:'PLAIN',attachmentSource:'LIBRARY'})
    .mockResolvedValueOnce({...record,title:'Checked title'}).mockResolvedValueOnce(record)
  const view = mount(NoticeDraft,{global:dialog})
  await flushPromises()
  const blocked = () => !window.dispatchEvent(new Event('beforeunload',{cancelable:true}))
  expect(blocked()).toBe(false)
  await view.get('form').trigger('submit')
  expect(api).toHaveBeenCalledTimes(1)
  expect(view.text()).toContain(t('notice.audience'))
  view.get('[data-field="audienceType"]').getComponent(AdaptiveSelect).vm.$emit('update:modelValue','ALL')
  await flushPromises()
  expect(view.text()).not.toContain(t('form.required',{label:t('notice.audience')}))
  expect(view.text()).toContain(t('notice.titleRequired'))
  await view.get('form input').setValue('A draft')
  expect(view.text()).not.toContain(t('notice.titleRequired'))
  await view.get('form textarea').setValue('Contents')
  expect(view.text()).not.toContain(t('notice.bodyRequired'))
  await view.findAll('button').find(b=>b.text()===t('notice.previewDraft'))!.trigger('click')
  await flushPromises()
  expect(api.mock.calls[0][0]).toBe('/notices/draft-defaults')
  expect(api.mock.calls[1]).toEqual(['/notices/preview',{method:'POST',body:expect.objectContaining({
    title:'A draft',content:'Contents',audienceType:'ALL',noticeType:'TEAM',priority:'HIGH',
  })}])
  expect(view.emitted('saved')).toBeUndefined()
  expect(view.text()).toContain('Checked title')
  expect(blocked()).toBe(true)
  await view.findAll('button').find(b=>b.text()===t('common.close'))!.trigger('click')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[2]).toEqual(['/notices',api.mock.calls[1][1]])
  expect(view.emitted('saved')).toHaveLength(1)
  expect(blocked()).toBe(false)
  view.unmount()
})
it.each([
  ['PLAIN','HTML','Keep <b>literal</b>\nA & B','Keep <b>literal</b>\nA & B'],
  ['HTML','PLAIN','<p>Keep <b>bold</b></p><script>unsafe()</script>','<p>Keep <b>bold</b></p>'],
])('edits, previews and saves existing %s notices independently of %s defaults', async (format,defaultFormat,content,expected) => {
  const notice = {...record,content,contentFormat:format}
  api.mockResolvedValueOnce({publishMode:'DIRECT',receiptMode:'AUTO',contentFormat:defaultFormat,attachmentSource:'LIBRARY'})
    .mockResolvedValue({...notice,content:expected})
  const view = mount(NoticeDraft,{global:{stubs:{...dialog.stubs, RichTextEditor:true}},props:{notice}})
  await flushPromises()
  expect(view.getComponent({name:'RichTextEditor'}).props('format')).toBe(format)
  await view.findAll('button').find(b=>b.text()===t('notice.previewDraft'))!.trigger('click')
  await flushPromises()
  expect(api.mock.calls[1]).toEqual([path+'/preview',{method:'POST',body:expect.objectContaining({content:expected})}])
  await view.findAll('button').find(b=>b.text()===t('common.close'))!.trigger('click')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[2]).toEqual([path,{method:'PUT',body:expect.objectContaining({content:expected})}])
  // The API preserves the stored format when the optional override is omitted.
  for (const [, options] of api.mock.calls.slice(1,3)) expect(options).not.toHaveProperty('body.contentFormat')
  view.unmount()
})
it('preserves attachment order on save and respects the library-only policy',async()=>{
  useSessionStore().current!.directPermissions=['file.manage']
  api.mockResolvedValueOnce({attachmentSource:'LIBRARY',publishMode:'APPROVAL',receiptMode:'MANUAL',contentFormat:'PLAIN'}).mockResolvedValueOnce(record)
  const attachments = ['33','44'].map((id,index)=>({id,originalName:id,sizeBytes:10,sortNo:index+1}))
  const view = mount(NoticeDraft,{global:dialog,props:{notice:{...record,attachments}}})
  await flushPromises()
  const files = view.getComponent(NoticeFiles)
  expect(files.find('input[type=file]').exists()).toBe(false)
  await files.findAll('button').find(b=>b.text()===t('common.moveDown'))!.trigger('click')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[1]).toEqual([path,{method:'PUT',body:expect.objectContaining({attachmentFileIds:['44','33']})}])
  view.unmount()
})

it.each([
  ['file.transfer','BOTH',false,false],
  ['file.upload','BOTH',false,true],
  ['file.manage','LIBRARY',true,false],
  ['file.view','LIBRARY',true,false],
  ['file.view','DIRECT',false,false],
  ['file.manage','DIRECT',false,true],
  ['file.manage','BOTH',true,true],
  ['file.manage',undefined,false,false],
] as const)('uses direct grants and source policy for %s and %s',async(permission,source,library,upload)=>{
  useSessionStore().current!.permissions=['file.view',permission]
  useSessionStore().current!.directPermissions=[permission]
  api.mockResolvedValue({maxFileBytes:123})
  const view=mount(NoticeFiles,{global:dialog,props:{items:[],source}})
  await flushPromises()
  expect(view.findAll('button').some(b=>b.text()===t('notice.chooseFile'))).toBe(library)
  expect(view.find('input[type=file]').exists()).toBe(upload)
  expect(api).toHaveBeenCalledTimes(upload?1:0)
  view.unmount()
})

async function noticeList(url: string, mine: boolean) {
  vi.stubGlobal('ResizeObserver', class { observe() {} unobserve() {} disconnect() {} })
  const router = createRouter({ history:createMemoryHistory(), routes:[{ path:'/', children:adminRoutes }] })
  await router.push(url)
  let row = { ...record, availableActions: mine ? ['confirmReceipt'] : ['edit','delete'] }
  let deleted = false
  api.mockImplementation(async (endpoint, options) => {
    const { method, body } = options as {method?:string;body?:{title:string}} ?? {}
    if (endpoint === '/notifications') return {items:[],total:0}
    if (endpoint === '/notices/draft-defaults') return {publishMode:'DIRECT',contentFormat:'PLAIN',receiptMode:'MANUAL'}
    if (endpoint === '/notices') return {items:deleted ? [] : [row], total:+!deleted}
    if (method === 'PUT') row = {...row,title:body!.title}
    if (method === 'DELETE') deleted = true
    if (endpoint.endsWith('/confirm-receipt')) row = {...row,confirmed:true,availableActions:[]}
    return row
  })
  const view = mount(mine ? MessagesPage : NoticesPage,{global:{plugins:[router],...dialog}})
  await flushPromises()
  return { router,view }
}

it('opens both subject and action inside notice management without navigation',async()=>{
  const {view, router} = await noticeList('/notices', false)
  const push = vi.spyOn(router,'push')
  const replace = vi.spyOn(router,'replace')
  await view.get('button.subject').trigger('click')
  await flushPromises()
  expect(view.get('.notice-dialog h2').text()).toBe(record.title)
  expect(api.mock.calls.map(([url])=>url)).toContain(path+'/manage')
  await view.get('.dialog-close').trigger('click')
  await flushPromises()
  expect(view.find('.notice-dialog').exists()).toBe(false)
  await clickAction(view,t('notice.handle'))
  expect(view.get('.notice-dialog h2').text()).toBe(record.title)
  await clickAction(view,t('common.edit'))
  await view.get('.notice-form input').setValue('New heading')
  await view.get('.notice-form').trigger('submit')
  await flushPromises()
  expect(view.get('.notice-dialog h2').text()).toBe('New heading')
  expect(view.get('button.subject').text()).toBe('New heading')
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  await clickAction(view,t('notice.deleteDraft'))
  expect(api).toHaveBeenCalledWith(path,{method:'DELETE',body:undefined})
  expect(view.find('.notice-dialog').exists()).toBe(false)
  expect(view.find('button.subject').exists()).toBe(false)
  expect(push).not.toHaveBeenCalled()
  expect(replace).not.toHaveBeenCalled()
  view.unmount()
})

it.each(['/notices/mine/123','/notices/manage/123','/notices/123'])('opens legacy %s inside the list and removes just the intent when closed',async url=>{
  const mine = url.includes('mine')
  const list = mine ? '/messages?category=NOTICE&' : '/notices?'
  const {view,router} = await noticeList(url,mine)
  expect(router.currentRoute.value.fullPath).toBe(list+'detail=123')
  if (mine) expect(api).toHaveBeenCalledWith('/notifications',{signal:expect.any(AbortSignal),query:expect.objectContaining({category:'NOTICE'})})
  expect(view.getComponent(NoticeDetail).props()).toMatchObject({id:'123',perspective:mine?'mine':'manage'})
  await router.push(list+'from=mail&detail='+id+'#section')
  await flushPromises()
  expect(view.getComponent(NoticeDetail).props('id')).toBe(id)
  await view.get('.dialog-close').trigger('click')
  await flushPromises()
  expect(router.currentRoute.value.fullPath).toBe(list+'from=mail#section')
  expect(view.findComponent(NoticeDetail).exists()).toBe(false)
  view.unmount()
})

it('keeps a conflicted dialog open and reloads the managed revision without repeating the write',async()=>{
  const view = await noticeView('manage',record)
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  api.mockRejectedValueOnce(new ApiError(409,{code:'NOTICE_CONTENT_CONFLICT'}))
    .mockResolvedValueOnce({...record,title:'New revision',version:9})
  await clickAction(view,t('notice.approve'))
  expect(view.get('.notice-dialog h2').text()).toBe('New revision')
  expect(api.mock.calls.map(([url])=>url)).toEqual([path+'/manage',path+'/approve',path+'/manage'])
  expect(view.emitted('changed')).toHaveLength(1)
  expect(view.emitted('close')).toBeUndefined()
  view.unmount()
})

async function inboxPreview(target='/notices/mine?detail=7', businessType='NOTICE_RECEIPT', center=false, category='NOTICE') {
  const router = createRouter({history:createMemoryHistory(),routes:[{path:'/',children:adminRoutes}]})
  await router.push(center ? '/messages' : '/home')
  let activity!: ReturnType<typeof provideActivity>
  let confirmed = false
  const rows = [target,'/messages'].map((targetPath,i)=>({
    id:String(i+1),title:'Message '+i,summary:'Summary',businessType,targetPath,deliveryState:'SENT',category,readAt:'',
  }))
  api.mockImplementation(async (url,options)=>{
    if (url === '/notices/7/confirm-receipt') confirmed = true
    if (url === '/notices/mine/7') return {...record,id:'7',confirmed,availableActions:confirmed?[]:['confirmReceipt']}
    if (url.endsWith('/unread-count')) return {unreadCount:rows.filter(row=>!row.readAt).length}
    if (url.endsWith('/read-all')) rows.forEach(row=>row.readAt='now')
    if (url.endsWith('/read')) rows[0].readAt='now'
    return {items:(options as {query?:{unreadOnly:boolean}})?.query?.unreadOnly ? rows.filter(row=>!row.readAt) : rows}
  })
  // 使用真实 Teleport，并将目标挂在当前用例的根节点内。
  const view = mount(defineComponent({ setup() {
    activity=provideActivity()
    return () => center ? h(MessagesPage) : h('div', { class:'inbox-host' }, [
      h(ConfigProvider, { globalConfig:{ attach:{ popup:'.inbox-host' } } }, () => h(InboxLink)),
    ])
  } }), {attachTo:document.body,global:{plugins:[router],stubs:dialog.stubs}})
  // TDesign 会自动收起脱离文档或无可见面积的触发器。
  if (!center) vi.spyOn(view.get('.inbox-link').element, 'getBoundingClientRect').mockReturnValue(new DOMRect(300,8,32,32))
  const bell = async () => {
    await flushPromises()
    await view.get('.inbox-link.t-button').trigger('click')
    await new Promise(resolve => setTimeout(resolve, 0))
    await flushPromises()
  }
  if (center) await flushPromises()
  else await bell()
  return {view,router,bell,activity}
}
it('消息中心常显全部已读按钮，使用铃铛的全局未读数控制可用性', async () => {
  const {view,activity} = await inboxPreview('/messages','NOTICE_RECEIPT',true)
  const button = () => view.findAll('.heading-actions button').find(b=>b.text()===t('messages.readAll'))!
  for (const count of [0,2,0]) {
    activity.inboxBadge.value = count
    await flushPromises()
    expect(button().attributes('disabled') !== undefined).toBe(count === 0)
  }
  view.unmount()
})

it('previews without navigating, shows only unread messages and syncs single, bulk and pushed reads',async()=>{
  const {view,router,activity,bell} = await inboxPreview()
  expect(view.find('.inbox-preview [aria-pressed]').exists()).toBe(false)
  expect(api).toHaveBeenCalledWith('/notifications',{signal:expect.any(AbortSignal),query:{page:1,pageSize:8,unreadOnly:true}})
  expect(view.findAll('article')).toHaveLength(2)
  const go = view.findAll<HTMLButtonElement>('article button').filter(btn=>btn.text()===t('messages.go'))
  expect(go.map(btn=>btn.element.disabled)).toEqual([false,true])
  await go[1].trigger('click')
  expect(api.mock.calls.some(([path])=>path==='/notifications/2/read')).toBe(false)
  await view.get('article h3').trigger('click')
  expect(router.currentRoute.value.path).toBe('/home')
  expect(view.get('.inbox-link .inbox-count').text()).toBe('2')
  await clickAction(view,t('messages.markRead'))
  expect(view.findAll('article')).toHaveLength(1)
  expect(view.get('.inbox-link .inbox-count').text()).toBe('1')
  await clickAction(view,t('messages.readAll'))
  expect(api).toHaveBeenCalledWith('/notifications/read-all',{method:'POST'})
  expect(view.find('.table-empty').exists()).toBe(true)
  expect(view.find('.inbox-link .inbox-count').exists()).toBe(false)
  await clickAction(view,t('common.refresh'))
  expect(view.find('article').exists()).toBe(false)
  api.mockClear()
  activity.read(110)
  await flushPromises()
  expect(api).toHaveBeenCalledExactlyOnceWith('/notifications',{signal:expect.any(AbortSignal),query:{page:1,pageSize:8,unreadOnly:true}})
  expect(view.get('.inbox-link .inbox-count').text()).toBe('99+')
  await bell()
  await bell()
  expect(api).toHaveBeenLastCalledWith('/notifications',{signal:expect.any(AbortSignal),query:{page:1,pageSize:8,unreadOnly:true}})
  expect(view.find('.table-empty').exists()).toBe(true)
  expect(router.currentRoute.value.path).toBe('/home')
  view.unmount()
})
it('only navigates on explicit inbox actions and dismisses the preview on outside click, Escape and route changes',async()=>{
  const {view,router,bell} = await inboxPreview()
  document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))
  await flushPromises()
  expect(view.find('.inbox-preview').exists()).toBe(false)
  await bell()
  document.body.dispatchEvent(new MouseEvent('mousedown',{bubbles:true}))
  await new Promise(resolve => setTimeout(resolve, 0))
  await flushPromises()
  expect(view.find('.inbox-preview').exists()).toBe(false)
  await bell()
  await router.push('/account')
  await flushPromises()
  expect(view.find('.inbox-preview').exists()).toBe(false)
  await bell()
  await clickAction(view,t('messages.go'))
  expect(api).toHaveBeenCalledWith('/notifications/1/read',{method:'POST'})
  expect(router.currentRoute.value.fullPath).toBe('/account')
  await flushPromises()
  await view.get('.dialog-close').trigger('click')
  expect(view.find('.inbox-preview').exists()).toBe(false)
  await bell()
  await clickAction(view,t('messages.viewAll'))
  expect(router.currentRoute.value.path).toBe('/messages')
  expect(view.find('.inbox-preview').exists()).toBe(false)
  view.unmount()
})

it('retries a failed inbox preview and closes it on tenant change',async()=>{
  const {view,router} = await inboxPreview()
  api.mockResolvedValueOnce({unreadCount:2}).mockRejectedValueOnce(new ApiError(503, {}))
  await clickAction(view,t('common.refresh'))
  expect(view.find('.t-alert').exists()).toBe(true)
  await clickAction(view,t('common.retry'))
  expect(view.findAll('article')).toHaveLength(2)
  const session = useSessionStore()
  session.current = {...session.current!,tenant:{...session.current!.tenant,id:'another'}}
  await flushPromises()
  expect(view.find('.inbox-preview').exists()).toBe(false)
  expect(router.currentRoute.value.path).toBe('/home')
  view.unmount()
})

for (const center of [false,true]) {
  it.each(['/messages?category=NOTICE&detail=7','/notices/mine?detail=7','/notices/7'])('reads %s in place and confirms receipt (center='+center+')',async target=>{
    const {view,router,activity} = await inboxPreview(target,'NOTICE_RECEIPT',center)
    const push = vi.spyOn(router,'push')
    const label = t(center?'messages.latest':'messages.go')
    const secondary = view.findAll(center ? '.feed tbody tr' : 'article')[1].findAll('button')
    if (center) expect(secondary.map(actionName)).not.toContain(t('messages.open'))
    else expect(secondary.find(btn=>actionName(btn)===t('messages.go'))?.element.disabled).toBe(true)
    await clickAction(view,label)
    await flushPromises()
    expect(api).toHaveBeenCalledWith('/notifications/1/read',{method:'POST'})
    expect(view.getComponent(NoticeDetail).props()).toMatchObject({id:'7',perspective:'mine'})
    expect(view.find('.inbox-preview').exists()).toBe(false)
    expect(activity.inbox.value).toBe(1)
    await clickAction(view,t('notice.confirmReceipt'))
    expect(api).toHaveBeenCalledWith('/notices/7/confirm-receipt',{method:'POST',body:undefined})
    expect(activity.inbox.value).toBe(2)
    expect(activity.pending.value).toBe(1)
    await view.get('.dialog-close').trigger('click')
    expect(view.findComponent(NoticeDetail).exists()).toBe(false)
    expect(push).not.toHaveBeenCalled()
    view.unmount()
  })
  it.each([
    ['NOTICE_APPROVAL','/notices/12','/notices?detail=12'],
    ['NOTICE_PUBLISH','/notices?detail=12','/notices?detail=12'],
    ['ACCOUNT_LOCKED','/users?detail=9','/users?detail=9'],
    ['TENANT_EXPIRY','/tenants?detail=7','/tenants?detail=7'],
  ])('routes %s to its business list (center='+center+')',async (business,target,expected)=>{
    const {view,router} = await inboxPreview(target,business,center)
    const push = vi.spyOn(router,'push').mockResolvedValue(undefined)
    await clickAction(view,t(!center?'messages.go':target.startsWith('/notices')?'messages.latest':'messages.open'))
    expect(push).toHaveBeenCalledWith(expected)
    expect(api).toHaveBeenCalledWith('/notifications/1/read',{method:'POST'})
    view.unmount()
  })
}

it('opens recent notices and receipt tasks on the workbench and refreshes after confirmation',async()=>{
  let confirmed=false
  api.mockImplementation(async url=>{
    if (url==='/workbench/summary') return {...summary,recentNotices:[{...record,confirmed}],todos:{total:2,groups:[],items:[
      {id:'1',businessType:'NOTICE_RECEIPT',targetPath:'/messages?category=NOTICE&detail='+id},
      {id:'2',businessType:'NOTICE_APPROVAL',targetPath:path},
    ]}}
    if (url.endsWith('/confirm-receipt')) confirmed=true
    return {...record,confirmed,availableActions:confirmed?[]:['confirmReceipt']}
  })
  const view=mount(defineComponent({setup(){provideActivity();return ()=>h(HomePage)}}),{global:{stubs:{...global.stubs,...dialog.stubs}}})
  await flushPromises()
  expect(view.findAllComponents(RouterLinkStub).map(link=>link.props('to'))).toContain('/notices?detail='+id)
  for(const selector of ['.notices .activity-line button','[role=tabpanel] .activity-line button']){
    await view.get(selector).trigger('click')
    await flushPromises()
    expect(view.getComponent(NoticeDetail).props()).toMatchObject({id,perspective:'mine'})
    if (!confirmed) await clickAction(view,t('notice.confirmReceipt'))
    await view.get('.dialog-close').trigger('click')
  }
  expect(view.find('.notices .confirmed').exists()).toBe(true)
  expect(view.get('[data-metric=notices] strong').text()).toBe('0')
  expect(api.mock.calls.filter(([url])=>url==='/workbench/summary')).toHaveLength(2)
  view.unmount()
})

it.each([null,'  ','885239092219973','Removed (885239092219973)'])('masks unavailable expiry recipients in the delivery table (%s)',async tenantName=>{
  const tenantId='885239092219973'
  api.mockResolvedValue({total:1,items:[{id,tenantId,tenantName,channel:'EMAIL',days:5}]})
  const view=mount(HistoryDialog,{global:dialog,props:{locks:false}})
  await flushPromises()
  expect(view.get('tbody td').text()).toBe('—')
  expect(view.text()).not.toContain(tenantId)
  expect(view.find('article').exists()).toBe(false)
  view.unmount()
})

it.each(['zh-CN','en-US'])('keeps approval and distribution metadata out of the recipient view (%s)', async code => {
  localeState.code = code
  const view = await noticeView('mine', {...record, read:true, approvedAt:'2026-12-01T00:00:00Z',
    approvedByName:'Approval team', publishedAt:'2026-12-01T01:00:00Z', readCount:123, unreadCount:456,
    audienceType:'UNKNOWN_AUDIENCE', remark:'Internal note', availableActions:['viewReceipts','confirmReceipt']})
  try {
    const text = view.get('.notice-body').text()
    expect(text).toContain(record.title)
    expect(text).toContain(t('notice.publishedAt',{ time:dateTime('2026-12-01T01:00:00Z') }))
    expect(text).not.toContain(t('notice.revision',{number:record.contentVersion}))
    expect(text).not.toContain(t('wave.readStats',{read:123,unread:456}))
    expect(text).not.toMatch(/Approval team|Internal note|UNKNOWN_AUDIENCE|audience\./)
    expect(view.find('.notice-body .t-tag[data-state]').exists()).toBe(false)
    expect(view.findAll('.actions .t-button')).toHaveLength(1)
  } finally { view.unmount() }
})

it('uses dictionaries in the inbox preview and masks unknown categories and delivery states', async () => {
  const session = useSessionStore()
  session.dicts = {
    notify_category:[{ value:'NOTICE', label:'Department announcements' }],
    notify_delivery_state:[{ value:'SENT', label:'Delivered to inbox' }],
  }
  for (const [category, label] of [['NOTICE','Department announcements'],['UNKNOWN','—'],['','Delivered to inbox'],['','—']]) {
    if (!category && label === '—') session.dicts = {}
    const { view } = await inboxPreview('/messages', 'NOTICE_RECEIPT', false, category)
    try {
      expect(view.get('article .meta span').text()).toBe(label)
    } finally { view.unmount() }
  }
})

it('waits for the notice and keeps its body mounted and actions disabled during a background refresh', async () => {
  let finish!: (item:typeof record) => void
  api.mockImplementation(() => new Promise(resolve => { finish=resolve }))
  const view = mount(NoticeDetail,{props:{id,perspective:'manage'},global:{stubs:{teleport:true}}})
  try {
    await flushPromises()
    expect(view.find('.page-dialog').exists()).toBe(false)
    finish(record)
    await flushPromises()
    const panel = view.get('.notice-dialog').element
    const article = view.get('.notice-body').element
    expect(view.get('.notice-body .t-tag--light-outline[data-state]').text()).toBe(t('status.'+record.status))
    await view.get('.notice-dialog .t-dialog__header-content button').trigger('click')
    await flushPromises()
    expect(api).toHaveBeenCalledTimes(2)
    expect(view.get('.notice-body').element).toBe(article)
    expect(view.get('.notice-body footer button').attributes('disabled')).toBeDefined()
    finish(record)
    await flushPromises()
    expect(view.get('.notice-dialog').element).toBe(panel)
    expect(view.get('.notice-body footer button').attributes('disabled')).toBeUndefined()
  } finally { view.unmount() }
})
