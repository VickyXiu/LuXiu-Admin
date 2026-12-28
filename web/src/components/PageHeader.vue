<script setup lang="ts">
/** 组件 --> 统一页面标题和页面级操作的位置。 */
import { inject, watchEffect } from 'vue'
import { pageStateKey } from '../hooks/workspaceState'
const props = defineProps<{ title: string; intro?: string }>()
const dialog = inject(pageStateKey, null)?.dialog
if (dialog) watchEffect(() => dialog.setTitle(props.title))
</script>

<template>
  <header v-if="!dialog || intro || $slots.tabs || $slots.actions" class="page-heading">
    <h1 v-if="$slots.tabs && !dialog && !intro">{{ title }}</h1>
    <div v-else-if="!dialog || intro">
      <h1 v-if="!dialog">{{ title }}</h1>
      <p v-if="intro">{{ intro }}</p>
    </div>
    <slot name="tabs" />
    <div v-if="$slots.actions" class="heading-actions"><slot name="actions" /></div>
  </header>
</template>
