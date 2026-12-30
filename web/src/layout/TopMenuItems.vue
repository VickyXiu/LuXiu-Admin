<script setup lang="ts">
import { Submenu as TSubmenu, MenuItem as TMenuItem } from 'tdesign-vue-next'
import type { MenuNode } from './navigation'
import MenuBadge from './MenuBadge.vue'
defineProps<{ nodes: MenuNode[]; mixed: boolean }>()
const emit = defineEmits<{ choose: [node:MenuNode] }>()
</script>
<template>
  <template v-for="item in nodes" :key="item.key">
    <t-submenu v-if="item.children && !mixed" :value="item.key">
      <template #title>
        <component :is="item.icon" class="nav-symbol" aria-hidden="true" />
        <span>{{ item.label }}</span><MenuBadge :node="item" />
      </template>
      <TopMenuItems :nodes="item.children" :mixed="false" @choose="emit('choose',$event)" />
    </t-submenu>
    <t-menu-item v-else :value="item.key" @click="emit('choose',item)">
      <component :is="item.icon" class="nav-symbol" aria-hidden="true" />
      <span>{{ item.label }}</span><MenuBadge :node="item" />
    </t-menu-item>
  </template>
</template>
