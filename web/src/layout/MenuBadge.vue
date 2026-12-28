<script setup lang="ts">
import { computed } from 'vue'
import { ElBadge } from 'element-plus'
import { useActivity } from '../modules/collaboration/activity'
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
  <el-badge v-if="total > 0" :value="total" :max="99" class="menu-count" />
</template>
