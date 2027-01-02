<script setup lang="ts">
import { MenuItem as TMenuItem, Submenu as TSubmenu } from 'tdesign-vue-next'
import { ChevronDownIcon, ChevronRightIcon } from 'tdesign-icons-vue-next'
import { computed, ref } from 'vue'
import { useListFocus } from '../hooks/useListFocus'
import { localeState, t } from '../modules/configuration/composables/localeStore'
import { currentItem, type MenuNode } from './navigation'
import MenuBadge from './MenuBadge.vue'

const props = withDefaults(defineProps<{
  nodes: MenuNode[]; path: string; expanded: string[]; rail: boolean; depth?: number; parentKey?: string
}>(), { depth: 0 })
const emit = defineEmits<{ choose: [node: MenuNode] }>()
const compact = computed(() => props.rail && !props.depth)
const focusRow = useListFocus()
const focusBranch = ref<string>()

function button(key: string, scope: ParentNode = document) {
  return Array.from(scope.querySelectorAll<HTMLElement>('.sidebar-scroll .nav-row, .domain-rail .domain-link, .group-fly .nav-row'))
    .find(el => el.dataset.key === key && !el.closest('[style*="display: none"]'))
}

// 折叠栏由 TDesign 接管浮层与跨层悬停。键盘和触屏复用其打开、关闭路径。
function enterBranch(event: MouseEvent | KeyboardEvent, node: MenuNode) {
  if (!props.rail || !node.children) return
  const row = event.currentTarget as HTMLElement
  if (event.detail === 0) {
    if (props.expanded.includes(node.key)) button(node.children[0].key)?.focus()
    else focusBranch.value = node.key
  }
  row.closest('li')?.dispatchEvent(new MouseEvent('mouseenter'))
}

function focusChild(node: MenuNode) {
  if (focusBranch.value !== node.key) return
  focusBranch.value = undefined
  if (node.children?.length) button(node.children[0].key)?.focus()
}

function keyboard(event: KeyboardEvent, node: MenuNode) {
  const row = event.currentTarget as HTMLButtonElement
  const rtl = localeState.direction === 'rtl'
  const expanded = props.expanded.includes(node.key)
  if (event.key === (rtl ? 'ArrowLeft' : 'ArrowRight') && node.children) {
    if (props.rail) enterBranch(event, node)
    else if (expanded) button(node.children[0].key, row.closest('.sidebar-scroll') ?? document)?.focus()
    else row.click()
  } else if (event.key === (rtl ? 'ArrowRight' : 'ArrowLeft') || event.key === 'Escape') {
    const parent = props.parentKey && button(props.parentKey, row.closest('.sidebar-scroll') ?? document)
    if (props.rail) {
      const trigger = expanded ? row : parent
      if (!trigger) return
      row.closest('.t-menu__spacer')?.dispatchEvent(new MouseEvent('mouseleave', { relatedTarget: trigger }))
      trigger.closest('li')?.dispatchEvent(new MouseEvent('mouseleave'))
      trigger.focus()
    } else if (expanded) row.click()
    else if (parent) parent.focus()
    else return
  } else {
    focusRow(event, row.closest<HTMLElement>('.sidebar-scroll, .group-fly') ?? undefined, '.nav-row')
    return
  }
  event.preventDefault()
  event.stopPropagation()
}
</script>

<template>
  <component :is="node.children ? TSubmenu : TMenuItem" v-for="node in nodes" :key="node.key" :value="node.key"
    v-bind="node.children ? { popupProps: { overlayInnerClassName: 'group-fly', destroyOnClose: true } }
      : { onClick: () => emit('choose', node) }">
    <template #icon>
      <slot name="trigger" :node="node" :keyboard="keyboard">
        <button type="button" class="nav-row" :data-key="node.key" :style="{ '--depth': depth }"
          :class="{ active: currentItem(node, path), 'rail-root': compact }"
          :aria-label="compact ? node.label : undefined"
          :aria-current="node.path && currentItem(node, path) ? 'page' : undefined"
          :aria-haspopup="rail && node.children ? 'true' : undefined"
          :aria-expanded="node.children ? expanded.includes(node.key) : undefined"
          @keydown="keyboard($event, node)" @click="enterBranch($event, node)">
          <component :is="node.icon" class="nav-symbol" aria-hidden="true" />
          <span v-if="!compact" :title="node.label">{{ node.label }}</span><MenuBadge :node="node" />
          <span v-if="node.newTabUrl" class="visually-hidden">{{ t('menus.newTab') }}</span>
          <component :is="rail ? ChevronRightIcon : ChevronDownIcon" v-if="!compact && node.children" class="nav-chevron" aria-hidden="true" />
        </button>
      </slot>
    </template>
    <template v-if="node.children">
      <li v-if="rail" class="fly-heading" @vue:mounted="focusChild(node)">{{ node.label }}</li>
      <MenuTree :nodes="node.children" :expanded="expanded" :parent-key="node.key"
        :depth="depth + 1" :path="path" :rail="rail" @choose="emit('choose', $event)" />
    </template>
    <template v-else>{{ node.label }}</template>
  </component>
</template>
