<script setup lang="ts">
import { provide } from 'vue'
import { routeLocationKey } from 'vue-router'
import { pageStateKey } from '../hooks/workspaceState'
import type { WorkspaceTab } from './useWorkspaceTabs'

const props = defineProps<{ tab: WorkspaceTab }>()
// useRoute 与 RouterView 一起绑定本记录，已失活的页面不能读到另一页的参数。
provide(routeLocationKey, props.tab.route)
provide(pageStateKey, props.tab.state)
</script>

<template>
  <div class="workspace-page">
    <router-view :route="tab.route" />
  </div>
</template>
