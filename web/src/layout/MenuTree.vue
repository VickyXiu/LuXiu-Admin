<script setup lang="ts">
import CollapseTransition from '../components/CollapseTransition.vue'
import MenuBadge from './MenuBadge.vue'
import { t } from '../modules/localization/locale'
import { ChevronDownIcon as ArrowDown } from 'tdesign-icons-vue-next'
import { currentItem, type MenuNode } from './navigation'

defineProps<{ nodes: MenuNode[]; path: string; expanded: Set<string>; depth: number }>()
const emit = defineEmits<{ choose: [node: MenuNode] }>()
</script>

<template>
  <ul class="menu-level" :style="{ '--depth': depth }">
    <li v-for="node in nodes" :key="node.key">
      <button type="button" class="nav-row" :data-key="node.key"
        :class="{ active: currentItem(node, path) }"
        :aria-current="node.path && currentItem(node, path) ? 'page' : undefined"
        :aria-expanded="node.children ? expanded.has(node.key) : undefined" @click="emit('choose', node)">
        <component :is="node.icon" class="nav-symbol" aria-hidden="true" />
        <span :title="node.label">{{ node.label }}</span><MenuBadge :node="node" />
        <span v-if="node.newTabUrl" class="visually-hidden">{{ t('menus.newTab') }}</span>
        <ArrowDown v-if="node.children" class="nav-chevron" aria-hidden="true" />
        <i v-else-if="currentItem(node, path)" class="nav-marker" aria-hidden="true" />
      </button>
      <CollapseTransition v-if="node.children">
        <MenuTree v-if="expanded.has(node.key)" :nodes="node.children" :expanded="expanded"
          :depth="depth + 1" :path="path" @choose="emit('choose', $event)" />
      </CollapseTransition>
    </li>
  </ul>
</template>
