<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { brandTitle } from '../modules/tenancy/model/brand'
import OfflineIcon from './icons/OfflineIcon.vue'

const props = defineProps<{ compact?: boolean; wrap?: boolean; title?: string; logoUrl?: string }>()
const name = computed(() => brandTitle(props.title))
const failed = ref(false)
watch(() => props.logoUrl, () => { failed.value = false })
</script>

<template>
  <span class="brand" :aria-label="name" :title="name" dir="ltr">
    <img v-if="logoUrl && !failed" :key="logoUrl" class="brand-mark" :src="logoUrl" alt=""
      referrerpolicy="no-referrer" @error="failed = true" />
    <OfflineIcon v-else name="custom:luxiu-logo" class="brand-mark" aria-hidden="true" focusable="false" />
    <span v-if="!compact" class="brand-name" :class="{ 'brand-wrap': wrap }" dir="auto">{{ name }}</span>
  </span>
</template>

<style scoped>
.brand {
  display: inline-flex;
  min-inline-size: 0;
  max-inline-size: 100%;
  align-items: center;
  gap: 8px;
  color: var(--ink);
  font-size: 23px;
  font-weight: 700;
  letter-spacing: normal;
  line-height: 1.24;
}
.brand-wrap {
  min-inline-size: 0;
  overflow-wrap: anywhere;
  text-wrap: balance;
}
.brand-name:not(.brand-wrap) {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.brand-mark {
  object-fit: contain;
  flex: none;
  display: block;
  inline-size: 1.5em;
  block-size: 1.5em;
}
</style>
