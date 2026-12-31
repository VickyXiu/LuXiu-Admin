import { computed, onScopeDispose, reactive, readonly, watch } from 'vue'
import { accentProperties, palette } from './palette'
import { stopThemeTransition, transitionTheme } from './motion'
import logo from '../assets/icons/custom/luxiu-logo.svg?raw'
import {
  LOGIN_APPEARANCE_STORAGE_KEY, readLoginAppearance, saveLoginAppearance,
  type LoginAppearance, type LoginTheme,
} from './preferences'

const state = reactive(readLoginAppearance())
export const appearance = readonly(state)

function badgeColors({ theme, mode }: LoginAppearance) {
  const [normal, hover, pressed] = palette[theme][mode]
  return mode === 'light' ? [pressed, normal, hover] : [normal, hover, pressed]
}

export const crestColors = computed(() => badgeColors(state))
// Favicon shares the exact paths used by custom:luxiu-logo.
const crest = new DOMParser().parseFromString(logo, 'image/svg+xml').documentElement
export const crestPaths = Array.from(crest.querySelectorAll('path'), path => path.getAttribute('d')!)
const icons = new Map<string, string>()

/** 按设备像素密度提供清晰的透明 PNG。无 Canvas 时浏览器仍可使用同路径的 SVG。 */
function renderIcon(colors: string[]) {
  const key = colors.join()
  const cached = icons.get(key)
  if (cached) return cached
  const svg = logo.replace(/var\(--lx-crest-(\d+),[^)]+\)/g, (_, i) => colors[Number(i)])
  let url = 'data:image/svg+xml,' + encodeURIComponent(svg)
  if (typeof Path2D !== 'undefined') {
    try {
      const canvas = document.createElement('canvas')
      canvas.width = canvas.height = 64
      const ctx = canvas.getContext('2d')
      if (ctx) {
        ctx.scale(64 / 40, 64 / 40)
        crestPaths.forEach((d, i) => {
          ctx.fillStyle = colors[i]
          ctx.fill(new Path2D(d))
        })
        url = canvas.toDataURL('image/png')
      }
    } catch {
      // 内嵌浏览器可能限制读取画布。
    }
  }
  icons.set(key, url)
  return url
}

function apply(next: LoginAppearance) {
  Object.assign(state, next)
  if (typeof document === 'undefined') return
  const root = document.documentElement
  const { theme, mode } = next
  root.dataset.theme = theme
  root.dataset.mode = mode
  root.setAttribute('theme-mode',mode)
  const colors = palette[theme][mode]
  for (const [index, name] of accentProperties.entries()) {
    root.style.setProperty('--lx-' + name, colors[index] ?? colors[3])
  }
  crestColors.value.forEach((color, i) => root.style.setProperty('--lx-crest-' + i, color))
  updateFavicon()
}

let brandIcon = ''
function updateFavicon() {
  const url = brandIcon || renderIcon(crestColors.value)
  const current = document.head.querySelector<HTMLLinkElement>('link[rel~="icon"]')
  if (current?.href === url) return
  const link = document.createElement('link')
  link.rel = 'icon'
  link.href = url
  if (!brandIcon) {
    link.type = url.startsWith('data:image/png') ? 'image/png' : 'image/svg+xml'
    link.sizes = link.type === 'image/png' ? '64x64' : 'any'
  }
  if (current) current.replaceWith(link)
  else document.head.append(link)
}

/** 手机侧栏未打开时也需更新标签图标。仅在图片加载成功后替换主题图标。 */
export function useBrandFavicon(source: () => string) {
  watch(source, (url, _, cleanup) => {
    if (!url) return
    const image = new Image()
    image.referrerPolicy = 'no-referrer'
    image.onload = () => {
      brandIcon = image.src
      updateFavicon()
    }
    cleanup(() => {
      image.onload = null
      brandIcon = ''
      updateFavicon()
    })
    image.src = url
  }, { immediate: true })
}

let pendingMode: LoginAppearance['mode'] | undefined
function replaceAppearance(next: LoginAppearance) {
  stopThemeTransition()
  pendingMode = undefined
  apply(next)
}

export function changeAppearance(next: LoginAppearance) {
  replaceAppearance(next)
  saveLoginAppearance(next)
}

function setMode(mode: LoginAppearance['mode'], event?: MouseEvent) {
  if (mode === (pendingMode ?? state.mode)) return
  pendingMode = mode
  saveLoginAppearance({ theme: state.theme, mode })
  transitionTheme(event, () => {
    pendingMode = undefined
    apply({ theme: state.theme, mode })
  })
}

let subscribers = 0
function receive(event: StorageEvent) {
  if (event.key === LOGIN_APPEARANCE_STORAGE_KEY || event.key === null) replaceAppearance(readLoginAppearance())
}
function restore(event: PageTransitionEvent) {
  if (event.persisted) replaceAppearance(readLoginAppearance())
}

/** 在加载服务配置前同步首帧。根组件持有订阅，避免换页时重读不可用的存储。 */
export function initializeAppearance() {
  replaceAppearance(readLoginAppearance())
}

export function useAppearance() {
  if (typeof window !== 'undefined') {
    if (subscribers++ === 0) {
      initializeAppearance()
      window.addEventListener('storage', receive)
      window.addEventListener('pageshow', restore)
    }
    onScopeDispose(() => {
      if (--subscribers === 0) {
        window.removeEventListener('storage', receive)
        window.removeEventListener('pageshow', restore)
      }
    })
  }
  return {
    appearance,
    choose: (theme: LoginTheme) => changeAppearance({ theme, mode: pendingMode ?? state.mode }),
    setMode,
    toggle: (event?: MouseEvent) => setMode((pendingMode ?? state.mode) === 'dark' ? 'light' : 'dark', event),
  }
}
