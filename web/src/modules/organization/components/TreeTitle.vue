<script setup lang="ts">
import { Tag as TTag } from 'tdesign-vue-next'

import { computed } from 'vue'
import { AppIcon, ChevronRightIcon as ArrowRight, LockOnIcon as Lock, TreeRoundDotIcon as Connection, FolderIcon as Folder, KeyIcon as Key, BuildingIcon as OfficeBuilding, LinkIcon as Link, ChartAnalyticsIcon as DataAnalysis } from 'tdesign-icons-vue-next'
import { menuIcon } from '../../../components/icons/iconRegistry'
import { t } from '../../configuration/composables/messageStore'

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
  return AppIcon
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
    <t-tag variant="light-outline" v-if="root" theme="primary" data-tone="info" class="root-badge" :title="t('departments.rootProtected')">
      <Lock aria-hidden="true" />{{ t('table.rootOrg') }}
      <span class="visually-hidden">{{ t('departments.rootProtected') }}</span>
    </t-tag>
    <slot />
  </div>
</template>
<style scoped>
.tree-title { display:flex; align-items:center; min-width:0; min-height:28px; }
.guide { flex:0 0 20px; align-self:stretch; position:relative }
.guide::before { content:''; position:absolute; inset-block:-8px; inset-inline-start:12px; border-inline-start:1px solid var(--hair) }
.branch { flex:0 0 24px; height:24px; display:grid; place-items:center; border:0; background:none; border-radius:8px; color:var(--muted); padding:0 }
.branch svg { width:16px; height:16px; transition:transform var(--motion-fold) var(--ease-standard) }
[dir=rtl] .branch[aria-expanded=false] svg { transform:rotate(180deg) }
.branch[aria-expanded=true] svg { transform:rotate(90deg) }
button.branch:is(:hover,:focus-visible) { background:var(--hover); color:var(--accent) }
.node-icon { flex:none; width:16px; height:16px; margin-inline:4px 8px; color:var(--muted) }
[data-kind="ORG"] .node-icon { color:var(--accent) }
.tree-name { min-width:0; white-space:normal; text-wrap:pretty; overflow-wrap:anywhere; font-weight:500; color:var(--ink) }
.tree-title[data-kind="ORG"]:has(.root-badge) { flex-wrap:wrap; row-gap:4px }
.tree-title[data-kind="ORG"] .tree-name { max-width:calc(100% - 52px) }
.tree-title :deep(.root-badge) { flex:none; margin-inline-start:8px; gap:4px }
.root-badge svg { width:12px; height:12px }
.record-list .tree-title { flex-wrap:wrap }
</style>
