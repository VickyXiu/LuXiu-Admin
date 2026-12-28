<script setup lang="ts">
import { ElButton } from 'element-plus'
import { Expand, Fold } from '@element-plus/icons-vue'
import { computed } from 'vue'
import { t } from '../modules/localization/locale'

const props = defineProps<{ branches: string[]; disabled?: boolean }>()
const expanded = defineModel<Set<string>>({ required: true })
const count = computed(() => props.branches.filter(key => expanded.value.has(key)).length)
</script>

<template>
  <div v-if="branches.length" class="tree-expansion">
    <el-button :icon="Expand" :disabled="disabled || count === branches.length"
      @click="expanded = new Set(branches)">{{ t('facet.expand') }}</el-button>
    <el-button :icon="Fold" :disabled="disabled || !count"
      @click="expanded = new Set<string>()">{{ t('facet.collapse') }}</el-button>
  </div>
</template>

<style scoped>
.tree-expansion { display: inline-flex; flex-wrap: wrap; align-items: center; gap: 6px; }
.tree-expansion .el-button { margin: 0; padding-inline: 9px; }
</style>
