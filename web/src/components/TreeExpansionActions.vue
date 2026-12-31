<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { MenuUnfoldIcon as Expand, MenuFoldIcon as Fold } from 'tdesign-icons-vue-next'
import { computed } from 'vue'
import { t } from '../modules/configuration/composables/localeStore'

const props = defineProps<{ branches: string[]; disabled?: boolean }>()
const expanded = defineModel<Set<string>>({ required: true })
const count = computed(() => props.branches.filter(key => expanded.value.has(key)).length)
</script>

<template>
  <div v-if="branches.length" class="tree-expansion inline-flex flex-wrap items-center gap-1">
    <t-button theme="default" variant="outline" :disabled="disabled || count === branches.length"
      @click="expanded = new Set(branches)"><template #icon><Expand /></template>{{ t('facet.expand') }}</t-button>
    <t-button theme="default" variant="outline" :disabled="disabled || !count"
      @click="expanded = new Set<string>()"><template #icon><Fold /></template>{{ t('facet.collapse') }}</t-button>
  </div>
</template>
