<script setup lang="ts">
import { RefreshIcon as RefreshRight } from 'tdesign-icons-vue-next'
import { t } from '../modules/configuration/composables/localeStore'
import { Alert as TAlert, Button as TButton } from 'tdesign-vue-next'
/** 组件 --> 统一显示列表读取失败及可用的重试操作。 */
defineProps<{ error: string; retryable?: boolean }>()
defineEmits<{ retry: [] }>()
</script>

<template>
  <Transition name="form-feedback">
    <t-alert v-if="error" :message="error" theme="error" role="alert">
      <template v-if="retryable" #operation>
        <t-button theme="primary" variant="text" @click="$emit('retry')"><template #icon><RefreshRight /></template>{{ t('common.retry') }}</t-button>
      </template>
    </t-alert>
  </Transition>
</template>
