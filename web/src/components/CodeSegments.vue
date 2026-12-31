<script setup lang="ts">
/** 保留可复制的原文，只在路径、参数名和表名的分隔符后提供优先换行点。 */
defineProps<{ value?: string | null; pathSegments?: boolean }>()
const codeBreak = /(?<=[/._·-])|(?<=[a-z])(?=[A-Z])/
const pathBreak = /(?<=\/)/
</script>

<template>
  <span class="wrap-anywhere [word-break:normal]" :class="{ 'whitespace-normal': !pathSegments }" dir="ltr"><template
    v-for="(part, index) in (value || '—').split(pathSegments ? pathBreak : codeBreak)" :key="index"
  ><wbr v-if="index" />{{ part }}</template></span>
</template>
