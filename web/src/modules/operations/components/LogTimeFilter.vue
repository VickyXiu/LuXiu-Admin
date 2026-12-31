<script setup lang="ts">
import { computed } from 'vue'
import dayjs from 'dayjs'
import { DatePicker as TDatePicker } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { t } from '../../configuration/composables/messageStore'

defineProps<{ label: string }>()
const value = defineModel<string>()
// 选择器使用本地时间，请求保留用户所选时刻的 UTC 偏移。
const selected = computed({
  get: () => value.value ? new Date(value.value) : undefined,
  set: (date: Date | undefined) => { value.value = date ? dayjs(date).format('YYYY-MM-DDTHH:mm:ssZ') : undefined },
})
</script>
<template>
  <t-date-picker v-native-field v-model="selected" enable-time-picker clearable value-type="Date"
    :placeholder="t(label)" :aria-label="t(label)" :popup-props="{ overlayClassName: 'form-date-options' }" />
</template>
