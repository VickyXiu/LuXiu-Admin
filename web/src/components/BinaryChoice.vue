<script setup lang="ts">
import { computed } from 'vue'
import { Radio as TRadio, RadioGroup as TRadioGroup } from 'tdesign-vue-next'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'
import { binaryOptions } from '../modules/configuration/composables/messageStore'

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
  <t-radio-group :model-value="model ?? undefined" aria-required="true" @update:model-value="model = $event">
    <t-radio v-for="choice in choices" :key="String(choice.value)" :value="choice.value">{{ choice.label }}</t-radio>
  </t-radio-group>
</template>
