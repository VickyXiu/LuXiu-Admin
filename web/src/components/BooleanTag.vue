<script setup lang="ts">
import { computed } from 'vue'
import { Tag as TTag } from 'tdesign-vue-next'
import { t } from '../modules/configuration/composables/messageStore'

const props = defineProps<{ value: unknown; warning?: boolean }>()
// 字典标记使用 Y/N，缺失或未识别的值不能误报为“否”。
const flag = computed(() => {
  if (props.value === 'Y' || props.value === true) return true
  if (props.value === 'N' || props.value === false) return false
  return undefined
})
</script>

<template>
  <t-tag variant="light-outline" v-if="flag !== undefined" class="boolean-tag"
    :theme="!flag ? 'default' : warning ? 'warning' : 'primary'">
    <slot>{{ t(flag ? 'common.yes' : 'common.no') }}</slot>
  </t-tag>
  <span v-else>—</span>
</template>
