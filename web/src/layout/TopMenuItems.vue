<script setup lang="ts">
import { ElMenuItem, ElSubMenu } from 'element-plus'
import type { MenuNode } from './navigation'
import MenuBadge from './MenuBadge.vue'
defineProps<{ nodes: MenuNode[]; mixed: boolean }>()
const emit = defineEmits<{ choose: [node:MenuNode] }>()
</script>
<template>
  <template v-for="item in nodes" :key="item.key">
    <el-sub-menu v-if="item.children && !mixed" :index="item.key">
      <template #title>
        <component :is="item.icon" class="nav-symbol" aria-hidden="true" />
        <span>{{ item.label }}</span><MenuBadge :node="item" />
      </template>
      <TopMenuItems :nodes="item.children" :mixed="false" @choose="emit('choose',$event)" />
    </el-sub-menu>
    <el-menu-item v-else :index="item.key" @click="emit('choose',item)">
      <component :is="item.icon" class="nav-symbol" aria-hidden="true" />
      <span>{{ item.label }}</span><MenuBadge :node="item" />
    </el-menu-item>
  </template>
</template>
