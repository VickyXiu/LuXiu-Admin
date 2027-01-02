import { mount } from '@vue/test-utils'
import { AppIcon } from 'tdesign-icons-vue-next'
import { expect, it, vi } from 'vitest'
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
  const view = mount(WorkspaceSidebar, { attachTo:document.body, props:{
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
  } finally { view.unmount() }
})
