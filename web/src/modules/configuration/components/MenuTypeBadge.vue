<script setup lang="ts">
import type { Menu } from '../../tenancy/composables/sessionStore'
import { t } from '../composables/messageStore'
import OfflineIcon from '../../../components/icons/OfflineIcon.vue'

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
  <span class="menu-type-badge inline-flex shrink-0 items-center gap-1 whitespace-nowrap px-2 align-middle text-xs font-semibold" :data-type="type" :class="{ solid: selected && type === 'BUTTON' }">
    <OfflineIcon v-if="icons[type]" :name="icons[type]" aria-hidden="true" />{{ t('space.' + type, {}, '—') }}
  </span>
</template>

<style scoped>
.menu-type-badge {
  border-radius: 6px;
  background: color-mix(in srgb, var(--type-color) 10%, var(--panel));
  color: color-mix(in srgb, var(--type-color) 78%, var(--ink));
  line-height: 20px;
}
.menu-type-badge :deep(svg) { flex: none; width: 16px; height: 16px; }
:root[data-mode="light"] .menu-type-badge:not(.solid) :deep(svg) { color: var(--type-color); }
[data-type="GROUP"] { --type-color: #59616e; }
[data-type="ROUTE"] { --type-color: var(--accent); }
[data-type="REPORT"] { --type-color: #7c3aed; }
[data-type="EXTERNAL"] { --type-color: #087863; }
[data-type="BUTTON"] { --type-color: var(--menu-button-sky); }
:root[data-theme="purple"] [data-type="REPORT"] { --type-color: #a64b09; }
:root:is([data-theme="green"],[data-theme="celadon"]) [data-type="EXTERNAL"] { --type-color: #b62359; }
:root[data-mode="dark"] .menu-type-badge:not(.solid) {
  color: color-mix(in srgb, var(--type-color) 52%, white);
  background: color-mix(in srgb, var(--type-color) 19%, var(--panel));
}
.menu-type-badge.solid { background: var(--type-color); color: var(--lx-accent-ink); }
</style>
