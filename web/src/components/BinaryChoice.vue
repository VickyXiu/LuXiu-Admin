<script setup lang="ts">
import { computed } from 'vue'
import { ElRadio, ElRadioGroup } from 'element-plus'
import { useSessionStore } from '../modules/identity/stores/sessionStore'
import { binaryOptions } from '../modules/localization/messages'

const props = defineProps<{ code: 'yes_no' | 'common_status'; flag?: boolean; positiveOnly?: boolean }>()
const model = defineModel<boolean | string | number | null>()
const session = useSessionStore()
const choices = computed(() => {
  const items = session.dicts[props.code]?.filter(item => Number(item.status) !== 2 &&
    (!props.positiveOnly || Number(item.value) === 1))
  return props.flag ? binaryOptions(items, 'Y', 'N') : binaryOptions(items, true, false)
})
</script>

<template>
  <el-radio-group :model-value="model ?? undefined" aria-required="true" @update:model-value="model = $event">
    <el-radio v-for="choice in choices" :key="String(choice.value)" :value="choice.value">{{ choice.label }}</el-radio>
  </el-radio-group>
</template>
