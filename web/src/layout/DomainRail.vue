<script setup lang="ts">
import { ref, watchPostEffect } from 'vue'
import { Button as TButton } from 'tdesign-vue-next'
import { MenuUnfoldIcon } from 'tdesign-icons-vue-next'
import BrandLogo from '../components/BrandLogo.vue'
import { useListFocus } from '../hooks/useListFocus'
import { isChineseLocale, isEnglish, localeState, t } from '../modules/configuration/composables/messageStore'
import MenuBadge from './MenuBadge.vue'
import type { MenuNode } from './navigation'

const props = defineProps<{
  brand?: { title: string; logoUrl: string }
  nodes: MenuNode[]
  active?: string
  collapsed: boolean
}>()
const emit = defineEmits<{ choose: [node: MenuNode]; home: []; expand: [] }>()
const list = ref<HTMLElement>()
const focusRow = useListFocus()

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
      <t-button v-for="node in nodes" :key="node.key" class="domain-link button-stack" variant="text" theme="default"
        :aria-pressed="active === node.key" :aria-label="node.label" :title="node.label" @click="emit('choose', node)">
        <template #icon><component :is="node.icon" class="domain-symbol" aria-hidden="true" /></template>
        <span dir="auto">{{ caption(node) }}</span><MenuBadge :node="node" />
      </t-button>
    </nav>
    <t-button v-if="collapsed" variant="text" class="icon-button sidebar-toggle" :title="t('workspace.expand')"
      :aria-label="t('workspace.expand')" @click="emit('expand')"><template #icon><MenuUnfoldIcon /></template></t-button>
  </div>
</template>
