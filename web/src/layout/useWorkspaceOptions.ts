import { useEventListener } from '@vueuse/core'
import { defineStore } from 'pinia'
import { computed, reactive, watch } from 'vue'
import { DEFAULT_LOGIN_APPEARANCE } from '../appearance/preferences'
import { changeAppearance } from '../appearance/useAppearance'
import { useSessionStore } from '../modules/identity/stores/sessionStore'

export const options = {
  layoutMode: ['SIDE','TOP','MIX'],
  tabStyle: ['CARD','CHROME','PLAIN'],
  contentWidth: ['FLUID','FIXED'],
  tableDensity: ['COMPACT','DEFAULT','RELAXED'],
} as const
export const motionOptions = {
  pageTransition: ['fade-slide', 'fade', 'fade-up', 'fade-scale', 'slide-left', 'none'],
  dialogTransition: ['native', 'scale', 'spring', 'none'],
  themeTransition: ['circle', 'fade'],
} as const
const choices = { ...options, ...motionOptions }
export type WorkspaceOptions = { [K in keyof typeof choices]: typeof choices[K][number] } & {
  darkSidebar: boolean
  sidebarCollapsed: boolean
  tableStripe: boolean
  motionEnabled: boolean
}
const defaults: WorkspaceOptions = {
  layoutMode:'SIDE', tabStyle:'CARD', contentWidth:'FLUID', tableDensity:'DEFAULT',
  darkSidebar:false, sidebarCollapsed:false, tableStripe:false,
  motionEnabled:true, pageTransition:'fade-slide', dialogTransition:'native', themeTransition:'circle',
}
const componentSizes = { COMPACT:'small', DEFAULT:'default', RELAXED:'large' } as const

// 主题和明暗由登录页与工作台共享，布局仅在本浏览器的同一账号、租户下恢复。
export const useWorkspaceOptions = defineStore('workspace-options', () => {
  const session = useSessionStore()
  const key = computed(() => {
    const user = session.current
    return user?.userId && user.tenant?.id ? 'luxiu:workspace:' + JSON.stringify([user.userId, user.tenant.id]) : ''
  })
  const preferences = reactive({ ...defaults })
  const componentSize = computed(() => componentSizes[preferences.tableDensity])

  function restore() {
    const next = { ...defaults }
    try {
      const saved = key.value && JSON.parse(localStorage.getItem(key.value) ?? 'null')
      if (saved) {
        for (const [field, values] of Object.entries(choices)) {
          if (values.some(value => value === saved[field])) Object.assign(next, { [field]:saved[field] })
        }
        next.darkSidebar = saved.darkSidebar === true
        next.sidebarCollapsed = saved.sidebarCollapsed === true
        next.tableStripe = saved.tableStripe === true
        next.motionEnabled = saved.motionEnabled !== false
      }
    } catch { /* 存储不可读时使用当前设备的默认布局。 */ }
    Object.assign(preferences, next)
  }
  watch(key, restore, { immediate:true, flush:'sync' })
  useEventListener('storage', event => {
    if (event.key === key.value || event.key === null) restore()
  })

  function update(patch: Partial<WorkspaceOptions>) {
    Object.assign(preferences, patch)
    if (!key.value) return
    try { localStorage.setItem(key.value, JSON.stringify(preferences)) }
    catch { /* 浏览器禁用本地存储时，当前页面仍可使用偏好设置。 */ }
  }
  function reset() {
    changeAppearance(DEFAULT_LOGIN_APPEARANCE)
    update(defaults)
  }
  return { preferences, componentSize, update, reset }
})
