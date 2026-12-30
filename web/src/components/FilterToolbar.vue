<script setup lang="ts">
defineProps<{ expanded: boolean }>()
defineEmits<{ search: [] }>()
</script>

<template>
  <Transition name="grid-fold">
    <div v-show="expanded || !!$slots.actions" class="grid-fold toolbar-fold" :inert="!expanded && !$slots.actions ? true : undefined">
      <div>
        <form class="toolbar" :aria-hidden="!expanded && !$slots.actions" @submit.prevent="expanded && $emit('search')">
          <template v-if="$slots.actions">
            <Transition name="grid-fold">
              <div v-show="expanded" class="grid-fold filter-fold" :inert="!expanded ? true : undefined">
                <div class="filter-fields flex min-w-0 flex-wrap items-center gap-[inherit]" :aria-hidden="!expanded"><slot /></div>
              </div>
            </Transition>
            <div class="inline-actions toolbar-actions"><slot name="actions" /></div>
          </template>
          <slot v-else />
        </form>
      </div>
    </div>
  </Transition>
</template>
