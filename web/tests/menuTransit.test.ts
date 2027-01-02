import { mount } from '@vue/test-utils'
import { AppIcon } from 'tdesign-icons-vue-next'
import { expect, it, vi } from 'vitest'
import popupCss from 'tdesign-vue-next/es/popup/style/index.css?raw'
import menuCss from 'tdesign-vue-next/es/menu/style/index.css?raw'
import motionCss from '../src/assets/styles/motion.css?raw'
import WorkspaceSidebar from '../src/layout/WorkspaceSidebar.vue'

it.each([false, true])('折叠栏从触发项移入浮层后仍可选择与导航 (split=%s)', async split => {
  const view = mount(WorkspaceSidebar, { attachTo: document.body, props: {
    split, rail: true, mobile: false, path: '/home',
    nodes: [{ key: 'work', icon: AppIcon, label: '工作区', children: [
      { key: 'tasks', icon: AppIcon, label: '任务', path: '/tasks' },
    ] }],
  } })
  try {
    expect(view.get('.t-default-menu.t-is-collapsed [data-key=work]').attributes('aria-label')).toBe('工作区')
    const group = view.get('.t-submenu')
    await group.trigger('mouseenter')
    const panel = () => document.querySelector<HTMLElement>('.group-fly.t-is-opened .t-menu__spacer')
    await vi.waitFor(() => expect(panel()).toBeTruthy())
    await group.trigger('mouseleave', { relatedTarget: panel() })
    panel()!.dispatchEvent(new MouseEvent('mouseenter'))
    expect(panel()!.querySelector('.fly-heading')!.textContent).toBe('工作区')
    panel()!.querySelector<HTMLButtonElement>('[data-key=tasks]')!.click()
    expect(view.emitted('navigate')).toEqual([['/tasks']])
    await view.setProps({ rail: false })
    expect(view.find('.t-default-menu.t-is-collapsed').exists()).toBe(false)
  } finally { view.unmount() }
})

it.each([false, true])('折叠栏通过方向键进入浮层并在 Escape 后将焦点交还父菜单 (split=%s)', async split => {
  const view = mount(WorkspaceSidebar, { attachTo:document.body, global:{ stubs:{transition:false} }, props:{
    split, rail:true, mobile:false, path:'/home',
    nodes:[{ key:'group', icon:AppIcon, label:'分组', children:[
      { key:'child', icon:AppIcon, label:'子项', path:'/child' },
    ] }],
  } })
  try {
    const parent = view.get<HTMLButtonElement>('button[data-key=group]')
    parent.element.focus()
    await parent.trigger('keydown', { key:'ArrowRight' })
    await vi.waitFor(() => expect((document.activeElement as HTMLElement).dataset.key).toBe('child'))
    expect(parent.attributes('aria-expanded')).toBe('true')
    document.activeElement!.dispatchEvent(new KeyboardEvent('keydown', { key:'Escape', bubbles:true }))
    expect(document.activeElement).toBe(parent.element)
    await vi.waitFor(() => expect(document.querySelector('.group-fly.t-is-opened')).toBeNull())
    expect(parent.attributes('aria-expanded')).toBe('false')
    await parent.trigger('keydown', { key:'ArrowRight' })
    await vi.waitFor(() => expect((document.activeElement as HTMLElement).dataset.key).toBe('child'))
    expect(document.activeElement?.closest('.group-fly.t-is-opened')).toBeTruthy()
  } finally { view.unmount() }
})

it.each([
  { split: true, dark: false, off: false },
  { split: true, dark: true, off: false },
  { split: true, dark: false, off: true },
  { split: false, dark: false, off: false },
])('折叠栏切换相邻域只显示新浮层 (split=$split, dark=$dark, off=$off)', async ({ split, dark, off }) => {
  const root = document.documentElement
  const wasOff = root.classList.contains('motion-off')
  root.classList.toggle('motion-off', off)
  const style = document.createElement('style')
  expect(popupCss).toContain('.t-popup--animation-leave-active')
  expect(menuCss).toContain('.t-menu__popup')
  style.textContent = popupCss + menuCss + motionCss
  document.head.append(style)
  const view = mount(WorkspaceSidebar, { attachTo: document.body, global: { stubs: { transition: false } }, props: {
    split, dark, rail: true, mobile: false, path: '/home',
    nodes: [
      { key: 'operations', icon: AppIcon, label: '运维', children: Array.from({ length: 7 }, (_, i) =>
        ({ key: 'audit' + i, icon: AppIcon, label: '运维菜单' + i, path: '/audit/' + i })) },
      { key: 'api', icon: AppIcon, label: '接口', children: [
        { key: 'apps', icon: AppIcon, label: '开放应用', path: '/apps' },
      ] },
    ],
  } })
  const [ops, api] = view.findAll('.t-submenu')
  const layer = (key: string) => document.querySelector<HTMLElement>(
    `.t-popup:not(.t-popup--animation-leave-active) > .group-fly.t-is-opened [data-key="${key}"]`,
  )?.closest<HTMLElement>('.t-popup')
  async function switchGroup(from: typeof ops, to: typeof api, previous: string, next: string) {
    const old = layer(previous)!
    // 新层首次挂载的微任务就检查旧层，不能等退场走完才断言。
    const samples: { visible: boolean; hit: boolean }[] = []
    const observer = new MutationObserver(() => {
      if (!layer(next)) return
      const css = getComputedStyle(old)
      samples.push({
        visible: old.isConnected && css.display !== 'none' && css.visibility !== 'hidden',
        hit: old.isConnected && css.pointerEvents !== 'none',
      })
    })
    observer.observe(document.body, { subtree: true, childList: true, attributeFilter: ['class'] })
    try {
      await from.trigger('mouseleave', { relatedTarget: to.element })
      await to.trigger('mouseenter', { relatedTarget: from.element })
      await vi.waitFor(() => expect(samples.length).toBeGreaterThan(0), { interval: 5 })
    } finally { observer.disconnect() }
    expect(samples.filter(sample => sample.visible || sample.hit)).toEqual([])
    expect(from.get('button').attributes('aria-expanded')).toBe('false')
    expect(to.get('button').attributes('aria-expanded')).toBe('true')
    expect(getComputedStyle(layer(next)!).pointerEvents).not.toBe('none')
  }
  try {
    await ops.trigger('mouseenter')
    await vi.waitFor(() => expect(layer('audit6')?.querySelectorAll('.nav-row')).toHaveLength(7))
    await switchGroup(ops, api, 'audit6', 'apps')
    await switchGroup(api, ops, 'apps', 'audit6')
    await switchGroup(ops, api, 'audit6', 'apps')
    const item = layer('apps')!.querySelector<HTMLButtonElement>('[data-key=apps]')!
    item.click()
    expect(view.emitted('navigate')).toEqual([['/apps']])
    expect(view.emitted('toggle')).toBeUndefined()
    if (split) {
      await api.get('button').trigger('click')
      expect(view.emitted('toggle')).toHaveLength(1)
      await view.setProps({ rail: false })
      expect(view.get('.sidebar-scroll').text()).toContain('开放应用')
      expect(document.querySelector('.group-fly')).toBeNull()
    }
  } finally {
    view.unmount()
    style.remove()
    root.classList.toggle('motion-off', wasOff)
  }
})
