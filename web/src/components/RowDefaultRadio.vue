<script setup lang="ts">
import { ElRadio } from 'element-plus'
import { computed } from 'vue'
import { t } from '../modules/localization/messages'

const props = defineProps<{ selected: boolean; name?: string; disabled: boolean }>()
const emit = defineEmits<{ select: [] }>()
const label = computed(() => [t('storage.setDefault'), props.name].filter(Boolean).join(' · '))

// 保留服务端选中态，提交成功并刷新列表后再切换圆点。
function select() {
  if (!props.selected && !props.disabled) emit('select')
}
</script>

<template>
  <el-radio class="row-default-radio" :model-value="selected" :value="true" :disabled="disabled"
    :title="label" @click.stop @update:model-value="select">
    <span class="visually-hidden">{{ label }}</span>
  </el-radio>
</template>

<style scoped>
.el-radio.row-default-radio {
  margin: 0;
  width: 32px;
  max-width: 100%;
  justify-content: center;
  vertical-align: middle;
}
.row-default-radio :deep(.el-radio__label) { padding: 0; }
@media (max-width: 860px) {
  .el-radio.row-default-radio { width: 36px; min-height: 36px; }
}
</style>
