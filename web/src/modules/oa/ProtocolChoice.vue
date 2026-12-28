<script setup lang="ts">
import { ElOption } from 'element-plus'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { t } from '../localization/messages'

defineProps<{ label:string; codes:readonly string[]; group:string; modelValue?:string|null }>()
defineEmits<{ 'update:modelValue':[value:string] }>()
</script>
<template>
  <AdaptiveSelect :model-value="modelValue || undefined" clearable :aria-label="label" :placeholder="t('form.pick')"
    @update:model-value="$emit('update:modelValue',$event ?? '')">
    <el-option v-for="code in codes" :key="code" :label="t('oa.' + group + '.' + code)" :value="code" />
  </AdaptiveSelect>
</template>
