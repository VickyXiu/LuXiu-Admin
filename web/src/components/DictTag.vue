<script lang="ts">
export const listClasses = ['default', 'primary', 'success', 'warning', 'danger', 'info'] as const
</script>

<script setup lang="ts">
import { Tag as TTag } from 'tdesign-vue-next'
import { t } from '../modules/configuration/composables/localeStore'

defineProps<{ label: string; listClass?: string; isDefault?: boolean; tagStyle?: Record<string,string>; tagClass?: string }>()
</script>

<template>
  <span class="dict-value inline-flex max-w-full flex-wrap items-center gap-1">
    <t-tag variant="light" :theme="listClass === 'danger' || listClass === 'success' || listClass === 'warning' || listClass === 'primary' ? listClass : 'default'"
      class="dict-tag" :class="tagClass" :style="tagStyle" :data-kind="listClass">{{ label }}</t-tag>
    <small v-if="isDefault" class="muted">{{ t('dictionary.default') }}</small>
  </span>
</template>

<style scoped>
.dict-tag { height:auto; min-height:24px; max-width:100%; white-space:normal; overflow-wrap:anywhere }
.dict-tag[data-kind="info"] { color:var(--muted) }
</style>
