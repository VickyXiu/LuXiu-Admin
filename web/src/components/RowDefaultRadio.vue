<script setup lang="ts">
import { Radio as TRadio } from 'tdesign-vue-next'
import { computed } from 'vue'
import { t } from '../modules/configuration/composables/messageStore'

const props = defineProps<{ selected: boolean; name?: string; disabled: boolean }>()
const emit = defineEmits<{ select: [] }>()
const label = computed(() => [t('storage.setDefault'), props.name].filter(Boolean).join(' · '))

// 保留服务端选中态，提交成功并刷新列表后再切换圆点。
function select() {
  if (!props.selected && !props.disabled) emit('select')
}
</script>

<template>
  <t-radio class="row-default-radio m-0 w-8 max-w-full justify-center align-middle" :checked="selected" :disabled="disabled"
    :title="label" @click.capture.prevent.stop="select">
    <span class="visually-hidden">{{ label }}</span>
  </t-radio>
</template>
