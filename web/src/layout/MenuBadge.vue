<script setup lang="ts">
import { Badge as TBadge } from 'tdesign-vue-next'
import { computed } from 'vue'
import { useActivity } from '../modules/collaboration/composables/useActivity'
import type { MenuNode } from './navigation'

const props = defineProps<{ node: MenuNode }>()
const { inboxBadge, pendingBadge } = useActivity()
function count(node: MenuNode): number {
  if (node.path === '/messages') return inboxBadge.value
  if (node.path === '/home') return pendingBadge.value
  return node.children?.reduce((sum, child) => sum + count(child), 0) ?? 0
}
const total = computed(() => count(props.node))
</script>
<template>
  <t-badge v-if="total > 0" :count="total" :max-count="99" class="menu-count" />
</template>
