<script setup lang="ts">
import { computed, ref, watchEffect } from 'vue'
import { Option as TOption } from 'tdesign-vue-next'
import AdaptiveSelect from '../AdaptiveSelect'
import { t } from '../../modules/configuration/composables/messageStore'
import { iconNames, menuIcon } from './iconRegistry'
import { providerIcons } from '../../modules/tenancy/components/AuthProviderIcon.vue'
import { customIcons } from './customIcons'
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
    local,
    ...sources.value.map(source => source.names.value ?? []),
  ], 48)
})
function filter(text:string) { search.value = text }
</script>

<template>
  <AdaptiveSelect v-model="value" class="menu-icon-picker" filterable clearable
    :filter-method="filter" @visible-change="open=>{ if (!open) search='' }" :value-on-clear="null"
    popper-class="menu-icon-grid" :disabled="disabled" :aria-label="t('menus.icon')" :placeholder="t('devtools.icons.pick')">
    <template #header>
      <small role="status" class="flex flex-wrap items-center gap-1">
        <template v-if="loading">{{ t('common.loading') }}</template>
        <template v-else>
          <span v-for="(prefix, index) in prefixes" :key="prefix" class="whitespace-nowrap">{{ index ? '· ' : '' }}{{ prefix }}</span>
        </template>
      </small>
    </template>
    <template v-if="value" #prefix>
      <component :is="menuIcon(value)" class="size-4" aria-hidden="true" />
    </template>
    <t-option v-for="name in names" :key="name" :label="name" :value="name" :title="name">
      <component :is="menuIcon(name)" class="size-5" aria-hidden="true" />
      <span>{{ name }}</span>
    </t-option>
  </AdaptiveSelect>
</template>

<style>
.menu-icon-grid small { white-space:normal; overflow-wrap:anywhere; line-height:1.5 }
.menu-icon-grid .t-select__list {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(116px, 100%), 1fr));
  gap: 4px;
  padding-block: 8px;
}
.menu-icon-grid .t-select-option {
  flex-direction: column;
  justify-content: center;
  gap: 4px;
  margin: 0;
  padding: 8px 4px;
}
.menu-icon-grid .t-select-option > span {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 4px;
  width: 100%;
  text-align: center;
}
.menu-icon-grid .t-select-option.t-is-selected { background:var(--tint); color:var(--accent) }
</style>
