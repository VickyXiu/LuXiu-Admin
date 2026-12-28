<script setup lang="ts">
import type { Menu } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import OfflineIcon from '../menu/OfflineIcon.vue'

defineProps<{ type: Menu['menuType']; selected?: boolean }>()
const icons: Record<Menu['menuType'], string> = {
  GROUP: 'ri:folder-3-line',
  ROUTE: 'ri:window-line',
  REPORT: 'ri:bar-chart-box-line',
  EXTERNAL: 'ri:external-link-line',
  BUTTON: 'ri:equalizer-line',
}
</script>

<template>
  <span class="menu-type-badge" :data-type="type" :class="{ solid: selected && type === 'BUTTON' }">
    <OfflineIcon :name="icons[type]" aria-hidden="true" />{{ t('space.' + type) }}
  </span>
</template>

<style scoped>
.menu-type-badge {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  flex: none;
  vertical-align: middle;
  padding: 2px 7px;
  border-radius: 6px;
  background: color-mix(in srgb, var(--type-color) 10%, var(--panel));
  color: color-mix(in srgb, var(--type-color) 78%, var(--ink));
  font-size: 12px;
  font-weight: 600;
  line-height: 18px;
  white-space: nowrap;
}
.menu-type-badge :deep(svg) { flex: none; width: 15px; height: 15px; }
:root[data-mode="light"] .menu-type-badge:not(.solid) :deep(svg) { color: var(--type-color); }
[data-type="GROUP"] { --type-color: #536b85; }
[data-type="ROUTE"] { --type-color: var(--accent); }
[data-type="REPORT"] { --type-color: #7c3aed; }
[data-type="EXTERNAL"] { --type-color: #0d9488; }
[data-type="BUTTON"] { --type-color: var(--menu-button-sky); }
:root[data-mode="dark"] .menu-type-badge:not(.solid) {
  color: color-mix(in srgb, var(--type-color) 52%, white);
  background: color-mix(in srgb, var(--type-color) 19%, var(--panel));
}
.menu-type-badge.solid { background: var(--menu-button-sky); color: var(--menu-button-ink); }
</style>
