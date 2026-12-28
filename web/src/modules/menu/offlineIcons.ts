import { h, shallowRef } from 'vue'
import { Icon, addCollection, type IconifyIcon, type IconifyJSON } from '@iconify/vue/offline'

declare const __SHELL_ICONS__: Record<string, IconifyIcon>
const shellIcons = __SHELL_ICONS__
export function shellIcon(name: string) {
  return Object.hasOwn(shellIcons, name) ? shellIcons[name] : undefined
}
const shellComponent = (name: string) => () => h(Icon, { icon: shellIcons[name] })
export const Globe = shellComponent('ri:global-line')
export const Palette = shellComponent('ri:palette-line')
export const LineHeight = shellComponent('ri:line-height')
export const CollapseVertical = shellComponent('ri:collapse-vertical-line')
export const ExpandVertical = shellComponent('ri:expand-vertical-line')

function collection(load: () => Promise<IconifyJSON>) {
  const names = shallowRef<string[]>()
  const failed = shallowRef(false)
  let pending: Promise<void> | undefined
  function ensure() {
    return pending ??= load().then(data => {
      addCollection(data)
      names.value = Object.entries(data.icons)
        .filter(([, icon]) => !icon.hidden)
        .map(([key]) => data.prefix + ':' + key)
    }).catch(() => { failed.value = true })
  }
  return { names, failed, ensure }
}

// Each set has its own dynamic import. No network-capable Iconify runtime is used.
export const packs = {
  ri: collection(async () => (await import('@iconify-json/ri/icons.json')).default),
  'simple-icons': collection(async () => (await import('@iconify-json/simple-icons/icons.json')).default),
  tdesign: collection(async () => (await import('@iconify-json/tdesign/icons.json')).default),
  'icon-park-outline': collection(async () => (await import('@iconify-json/icon-park-outline/icons.json')).default),
  'ant-design': collection(async () => (await import('@iconify-json/ant-design/icons.json')).default),
}
export function packFor(name: string) {
  const prefix = /^([a-z0-9-]+):[a-z0-9-]*$/.exec(name)?.[1]
  return prefix && Object.hasOwn(packs, prefix) ? packs[prefix as keyof typeof packs] : undefined
}

/** Put exact names first, then interleave sources so one collection cannot fill the first page. */
export function searchIconNames(query: string, groups: string[][], perGroup = Infinity) {
  const result = new Set<string>()
  const matches = groups.map(names => {
    const partial: string[] = []
    for (const name of names) {
      const lower = name.toLowerCase()
      if (lower === query) result.add(name)
      else if (partial.length < perGroup && lower.includes(query)) partial.push(name)
    }
    return partial
  })
  const longest = Math.max(...matches.map(group => group.length))
  for (let i = 0; i < longest; i++) {
    for (const group of matches) if (i < group.length) result.add(group[i])
  }
  return [...result]
}
