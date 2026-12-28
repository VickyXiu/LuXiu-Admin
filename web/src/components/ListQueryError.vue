<script setup lang="ts">
import { RefreshRight } from '@element-plus/icons-vue'
import { t } from '../modules/localization/locale'
import { ElAlert, ElButton } from 'element-plus'
/** 组件 --> 统一显示列表读取失败及可用的重试操作。 */
defineProps<{ error: string; retryable?: boolean }>()
defineEmits<{ retry: [] }>()
</script>

<template>
  <Transition name="form-feedback">
    <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon>
      <el-button :icon="RefreshRight" v-if="retryable" type="primary" link @click="$emit('retry')">{{ t('common.retry') }}</el-button>
    </el-alert>
  </Transition>
</template>
