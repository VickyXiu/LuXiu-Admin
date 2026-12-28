<script setup lang="ts">
import { computed, ref, watchEffect } from 'vue'
import { ElIcon, ElOption } from 'element-plus'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { t } from '../localization/messages'
import { iconNames, menuIcon } from './iconRegistry'
import { providerIcons } from '../identity/components/AuthProviderIcon.vue'
import { customIcons } from './customIcons'
import { elementNames } from './elementIcons'
import { packs, packFor, searchIconNames } from './offlineIcons'

defineProps<{ disabled?: boolean }>()
const value = defineModel<string | null>()
const search = ref('')
const query = computed(() => search.value.trim().toLowerCase())
const local = [...iconNames, ...Object.keys(providerIcons), ...customIcons.keys()]
const prefixes = [...Object.keys(packs), 'custom'].map(prefix => prefix + ':')
const sources = computed(() => {
  const pack = packFor(query.value)
  if (pack) return [pack]
  if (prefixes.some(key => key.startsWith(query.value))) return []
  return query.value.length >= 2 && !query.value.includes(':') ? Object.values(packs) : []
})
watchEffect(() => { for (const source of sources.value) void source.ensure() })
const loading = computed(() => sources.value.some(source => !source.names.value && !source.failed.value))
const names = computed(() => {
  if (!query.value) return value.value && !local.includes(value.value) ? [value.value, ...local] : local
  return searchIconNames(query.value, [
    [...local, ...elementNames],
    ...sources.value.map(source => source.names.value ?? []),
  ], 48)
})
function filter(text:string) { search.value = text }
</script>

<template>
  <AdaptiveSelect v-model="value" class="menu-icon-picker" filterable clearable default-first-option
    :filter-method="filter" @visible-change="open=>{ if (!open) search='' }" :value-on-clear="null"
    popper-class="menu-icon-grid" :disabled="disabled" :aria-label="t('menus.icon')" :placeholder="t('devtools.icons.pick')">
    <template #header>
      <small role="status">{{ loading ? t('common.loading') : prefixes.join(' · ') }}</small>
    </template>
    <template v-if="value" #prefix>
      <el-icon :size="18" aria-hidden="true"><component :is="menuIcon(value)" /></el-icon>
    </template>
    <el-option v-for="name in names" :key="name" :label="name" :value="name" :title="name">
      <el-icon :size="20" aria-hidden="true"><component :is="menuIcon(name)" /></el-icon>
      <span>{{ name }}</span>
    </el-option>
  </AdaptiveSelect>
</template>

<style>
.menu-icon-grid .el-select-dropdown__header { white-space:normal; overflow-wrap:anywhere; line-height:1.5 }
.menu-icon-grid .el-select-dropdown__list {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(116px, 100%), 1fr));
  gap: 4px;
  padding-block: 10px;
}
.menu-icon-grid .el-select-dropdown .el-select-dropdown__item {
  flex-direction: column;
  justify-content: center;
  gap: 5px;
  margin: 0;
  padding: 9px 4px;
  font-size: 12px;
}
.menu-icon-grid .el-select-dropdown__item > span { white-space:normal; text-align:center; line-height:1.3 }
.el-popper.menu-icon-grid .el-select-dropdown .el-select-dropdown__item.is-selected::after {
  inset-block-start: 12px;
  inset-inline-end: 9px;
}
</style>
