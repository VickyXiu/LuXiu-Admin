<script setup lang="ts">
import { computed } from 'vue'
import { ArrowRight, Lock, Connection, Folder, Key, OfficeBuilding, Link, DataAnalysis } from '@element-plus/icons-vue'
import { menuIcon } from '../menu/iconRegistry'
import { t } from '../localization/messages'

const props = defineProps<{
  title: string; icon?: string; kind?: string; depth: number; branch?: boolean; expanded?: boolean; root?: boolean
}>()
defineEmits<{ toggle: [] }>()
const icon = computed(() => {
  if (props.kind === 'ORG') return props.root ? OfficeBuilding : Connection
  if (props.kind === 'BUTTON') return Key
  if (props.icon) return menuIcon(props.icon)
  if (props.kind === 'GROUP') return Folder
  if (props.kind === 'EXTERNAL') return Link
  if (props.kind === 'REPORT') return DataAnalysis
  return menuIcon()
})
</script>
<template>
  <div class="tree-title" :data-depth="depth" :data-kind="kind">
    <span v-for="i in Math.min(depth, 5)" :key="i" class="guide" aria-hidden="true" />
    <button v-if="branch" type="button" class="branch" :aria-label="t('facet.toggle',{name:title})"
      :aria-expanded="expanded" @click.stop="$emit('toggle')"><ArrowRight /></button>
    <span v-else class="branch" aria-hidden="true" />
    <component :is="icon" class="node-icon" aria-hidden="true" />
    <span class="tree-name" :title="title">{{ title }}</span>
    <small v-if="root" class="table-badge" :title="t('departments.rootProtected')">
      <Lock aria-hidden="true" />{{ t('table.rootOrg') }}
      <span class="visually-hidden">{{ t('departments.rootProtected') }}</span>
    </small>
    <slot />
  </div>
</template>
<style scoped>
.tree-title { display:flex; align-items:center; min-width:0; min-height:28px; }
.guide { flex:0 0 18px; align-self:stretch; position:relative }
.guide::before { content:''; position:absolute; inset-block:-9px; inset-inline-start:11px; border-inline-start:1px solid var(--hair) }
.branch { flex:0 0 23px; height:24px; display:grid; place-items:center; border:0; background:none; border-radius:7px; color:var(--muted); padding:0 }
.branch svg { width:14px; height:14px; transition:transform var(--motion-fold) var(--ease-standard) }
.branch[aria-expanded=true] svg { transform:rotate(90deg) }
button.branch:is(:hover,:focus-visible) { background:var(--hover); color:var(--accent) }
.node-icon { flex:none; width:16px; height:16px; margin-inline:4px 7px; color:var(--muted) }
[data-kind="GROUP"] .node-icon, [data-kind="ORG"] .node-icon { color:var(--accent) }
.tree-name { min-width:0; overflow:hidden; text-overflow:ellipsis; font-weight:550; color:var(--ink) }
.tree-title :deep(.table-badge) { flex:none; margin-inline-start:6px; gap:3px; padding-inline:5px }
.table-badge svg { width:12px; height:12px }
.record-list .tree-title { flex-wrap:wrap }
</style>
