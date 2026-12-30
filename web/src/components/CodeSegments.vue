<script setup lang="ts">
/** 保留可复制的原文，只在路径、参数名和表名的分隔符后提供优先换行点。 */
defineProps<{ value?: string | null }>()
</script>

<template>
  <span class="whitespace-normal wrap-anywhere [word-break:normal]" dir="ltr"><template
    v-for="(part, index) in (value || '—').split(/(?<=[/._·-])|(?<=[a-z])(?=[A-Z])/)" :key="index"
  ><wbr v-if="index" />{{ part }}</template></span>
</template>
