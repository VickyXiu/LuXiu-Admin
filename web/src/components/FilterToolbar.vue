<script setup lang="ts">
import { ElCollapseTransition } from 'element-plus'
defineProps<{ expanded: boolean }>()
defineEmits<{ search: [] }>()
</script>

<template>
  <el-collapse-transition>
    <form v-show="expanded || !!$slots.actions" class="toolbar" :aria-hidden="!expanded && !$slots.actions"
      @submit.prevent="expanded && $emit('search')">
      <template v-if="$slots.actions">
        <el-collapse-transition>
          <div v-show="expanded" class="filter-fields" :aria-hidden="!expanded"><slot /></div>
        </el-collapse-transition>
        <div class="inline-actions toolbar-actions"><slot name="actions" /></div>
      </template>
      <slot v-else />
    </form>
  </el-collapse-transition>
</template>

<style scoped>
.filter-fields { display:flex; align-items:center; flex-wrap:wrap; gap:inherit; min-width:0; flex:1 1 0; }
@media(max-width:900px) {
  /* 小屏上让查询、重置与专属操作共享最后一行，空间不足时自然折行。 */
  .filter-fields { display:contents; }
}
</style>
