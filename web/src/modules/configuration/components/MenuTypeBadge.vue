<script setup lang="ts">
import { Tag as TTag } from 'tdesign-vue-next'
import type { Menu } from '../../tenancy/composables/sessionStore'
import { t } from '../composables/messageStore'

defineProps<{ type: Menu['menuType'] }>()
const themes = {
  GROUP: { theme: 'warning' },
  ROUTE: { theme: 'primary', 'data-tone': 'info' },
  BUTTON: { theme: 'success' },
  REPORT: { theme: 'primary', 'data-tone': 'violet' },
  EXTERNAL: { theme: 'primary', 'data-tone': 'sky' },
} as const satisfies Record<Menu['menuType'], object>
</script>

<template>
  <t-tag variant="light-outline" v-bind="themes[type]" class="menu-type-badge shrink-0" :data-type="type">
    {{ t('space.' + type, {}, '—') }}
  </t-tag>
</template>
