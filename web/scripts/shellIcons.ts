import type { Plugin } from 'vite'
import { h } from 'vue'
import { renderToString } from 'vue/server-renderer'
import { Icon, type IconifyJSON } from '@iconify/vue/offline'
import { icons as remix } from '@iconify-json/ri'
import { icons as tdesign } from '@iconify-json/tdesign'
import { icons as iconPark } from '@iconify-json/icon-park-outline'
import { icons as simple } from '@iconify-json/simple-icons'

// Build-time only. A login or toolbar icon must not fetch its entire collection.
function pick(set: IconifyJSON, name: string) {
  const icon = set.icons[name]
  if (!icon) throw new Error('Missing offline icon ' + set.prefix + ':' + name)
  return { width: set.width, height: set.height, ...icon }
}

const icons = {
  // 工作台只提取首屏用到的图标，避免加载整个 Remix 图标包。
  ...Object.fromEntries([
    'building-2-line', 'team-line', 'user-follow-line', 'shield-user-line', 'briefcase-4-line', 'computer-line',
    'survey-line', 'send-plane-line', 'checkbox-circle-line', 'time-line', 'alarm-warning-line',
    'task-line', 'arrow-go-back-line',
    'mail-unread-line', 'file-chart-line', 'arrow-right-up-line', 'vip-diamond-line',
  ].map(name => ['ri:' + name, pick(remix, name)])),
  'ri:global-line': pick(remix, 'global-line'),
  'ri:line-height': pick(remix, 'line-height'),
  'ri:collapse-vertical-line': pick(remix, 'collapse-vertical-line'),
  'ri:expand-vertical-line': pick(remix, 'expand-vertical-line'),
  'ri:palette-line': pick(remix, 'palette-line'),
  'ri:dingding-fill': pick(remix, 'dingding-fill'),
  'ri:organization-chart': pick(remix, 'organization-chart'),
  'tdesign:logo-wecom': pick(tdesign, 'logo-wecom'),
  'icon-park-outline:new-lark': pick(iconPark, 'new-lark'),
  'simple-icons:openid': pick(simple, 'openid'),
}

const masks = ['check-line','close-line','edit-line','delete-bin-line','shut-down-line','send-plane-fill']
const stylesheet = 'virtual:message-box-icons.css'

export function shellIcons(): Plugin {
  return {
    name: 'luxiu-shell-icons',
    config: () => ({ define: { __SHELL_ICONS__: JSON.stringify(icons) } }),
    resolveId(id) {
      if (id === stylesheet) return '\0' + id
    },
    async load(id) {
      if (id !== '\0' + stylesheet) return
      const declarations = await Promise.all(masks.map(async name => {
        const svg = await renderToString(h(Icon, { icon: pick(remix, name) }))
        return '--ri-' + name + ':url("data:image/svg+xml,' + encodeURIComponent(svg) + '");'
      }))
      return '.el-message-box__btns {' + declarations.join('') + '}'
    },
  }
}
