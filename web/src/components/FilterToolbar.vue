<script setup lang="ts">
import CollapseTransition from './CollapseTransition.vue'

defineProps<{ expanded: boolean }>()
defineEmits<{ search: [] }>()
</script>

<template>
  <CollapseTransition>
    <form v-show="expanded || !!$slots.actions" class="toolbar" :aria-hidden="!expanded && !$slots.actions"
      @submit.prevent="expanded && $emit('search')">
      <template v-if="$slots.actions">
        <CollapseTransition>
          <div v-show="expanded" class="filter-fields flex min-w-0 flex-1 flex-wrap items-center gap-[inherit] max-[900px]:contents" :aria-hidden="!expanded"><slot /></div>
        </CollapseTransition>
        <div class="inline-actions toolbar-actions"><slot name="actions" /></div>
      </template>
      <slot v-else />
    </form>
  </CollapseTransition>
</template>
