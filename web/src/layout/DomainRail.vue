<script setup lang="ts">
import { ref, watchPostEffect } from 'vue'
import { createReusableTemplate } from '@vueuse/core'
import { Button as TButton, Menu as TMenu } from 'tdesign-vue-next'
import { MenuUnfoldIcon } from 'tdesign-icons-vue-next'
import BrandLogo from '../components/BrandLogo.vue'
import { useListFocus } from '../hooks/useListFocus'
import { isChineseLocale, isEnglish, localeState, t } from '../modules/configuration/composables/messageStore'
import MenuBadge from './MenuBadge.vue'
import MenuTree from './MenuTree.vue'
import { activeTrail, type MenuNode } from './navigation'

const props = defineProps<{
  brand?: { title: string; logoUrl: string }
  nodes: MenuNode[]
  active?: string
  path: string
  collapsed: boolean
}>()
const emit = defineEmits<{ choose: [node: MenuNode]; navigate: [node: MenuNode]; home: []; expand: [] }>()
const list = ref<HTMLElement>()
const focusRow = useListFocus()
const expanded = ref<string[]>([])
const [DefineLink, DomainLink] = createReusableTemplate<{
  node: MenuNode
  keyboard?: (event: KeyboardEvent, node: MenuNode) => void
}>()

// 只缩写内置域标题。菜单顺序、可见范围、用户自定义标题和图标统一来自当前会话。
const captions: Record<string, [string, string]> = {
  home: ['工作台', 'Home'], system: ['运营', 'Admin'], organization: ['组织', 'Org'],
  'tenant-settings': ['配置', 'Setup'], 'file-storage': ['文件', 'Files'], operations: ['运维', 'Ops'],
  'open-api': ['接口', 'API'], devtools: ['开发', 'Tools'], 't.collaboration': ['协作', 'Work'],
  reporting: ['报表', 'Reports'], oa: ['审批', 'OA'],
}
function caption(node: MenuNode) {
  const labels = node.code && Object.hasOwn(captions, node.code) && captions[node.code]
  if (!labels) return node.label
  if (isChineseLocale()) return labels[0]
  return isEnglish(localeState.code) ? labels[1] : node.label
}
watchPostEffect(() => {
  if (props.active) list.value?.querySelector('.domain-link[aria-pressed=true]')?.scrollIntoView?.({ block: 'nearest' })
})
</script>

<template>
  <div class="domain-rail">
    <t-button variant="text" class="domain-home" :aria-label="brand?.title || t('workbench.home.title')" @click="emit('home')">
      <template #icon><BrandLogo compact v-bind="brand" /></template>
    </t-button>
    <nav ref="list" class="domain-list" :aria-label="t('workspace.navigation')" @keydown="focusRow($event, list, '.domain-link')">
      <DefineLink v-slot="{ node, keyboard }">
        <t-button class="domain-link button-stack" variant="text" theme="default" :data-key="node.key"
          :aria-pressed="active === node.key" :aria-label="node.label" :title="collapsed && node.children ? undefined : node.label"
          :aria-haspopup="collapsed && node.children ? 'true' : undefined"
          :aria-expanded="collapsed && node.children ? expanded.includes(node.key) : undefined"
          @keydown="keyboard?.($event, node)" @click.stop="emit('choose', node)">
          <template #icon><component :is="node.icon" class="domain-symbol" aria-hidden="true" /></template>
          <span dir="auto">{{ caption(node) }}</span><MenuBadge :node="node" />
        </t-button>
      </DefineLink>
      <!-- 同级浮层由 TMenu 互斥切换。只同步展开路径供键盘与 aria 使用，不把上一帧的路径写回。 -->
      <t-menu v-if="collapsed" class="workspace-menu domain-menu" :width="['100%', '100%']"
        collapsed expand-mutex :value="activeTrail(nodes, path).at(-1)?.key ?? ''"
        @expand="keys => expanded = keys.map(String)" @vue:unmounted="expanded = []">
        <MenuTree :nodes="nodes" :path="path" rail :expanded="expanded" @choose="emit('navigate', $event)">
          <template #trigger="{ node, keyboard }"><DomainLink :node="node" :keyboard="keyboard" /></template>
        </MenuTree>
      </t-menu>
      <template v-else>
        <DomainLink v-for="node in nodes" :key="node.key" :node="node" />
      </template>
    </nav>
    <t-button v-if="collapsed" variant="text" class="icon-button sidebar-toggle" :title="t('workspace.expand')"
      :aria-label="t('workspace.expand')" @click="emit('expand')"><template #icon><MenuUnfoldIcon /></template></t-button>
  </div>
</template>
