<script lang="ts">
export const listClasses = ['default', 'primary', 'success', 'warning', 'danger', 'info'] as const
</script>

<script setup lang="ts">
import { t } from '../modules/localization/locale'

defineProps<{ label: string; listClass?: string; isDefault?: boolean; tagStyle?: Record<string,string>; tagClass?: string }>()
</script>

<template>
  <span class="dict-value">
    <span class="dict-tag" :class="tagClass" :style="tagStyle" :data-kind="listClass">{{ label }}</span>
    <small v-if="isDefault" class="muted">{{ t('dictionary.default') }}</small>
  </span>
</template>

<style scoped>
.dict-value { display: inline-flex; flex-wrap: wrap; gap: 6px; align-items: center; max-width: 100%; }
.dict-tag {
  border-radius: 5px; padding: 2px 7px; line-height: 1.45; overflow-wrap: anywhere; white-space: normal;
  background: color-mix(in srgb, currentColor 9%, var(--panel));
  border: 1px solid color-mix(in srgb, currentColor 20%, transparent);
}
.dict-tag[data-kind='primary'] { color: var(--accent); }
.dict-tag[data-kind='success'] { color: var(--good); }
.dict-tag[data-kind='warning'] { color: var(--warning); }
.dict-tag[data-kind='danger'] { color: var(--bad); }
.dict-tag[data-kind='info'] { color: var(--muted); border-style: dashed; }
</style>
