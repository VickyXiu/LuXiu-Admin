<script setup lang="ts">
import { RefreshRight } from '@element-plus/icons-vue'
import { ElButton, ElProgress } from 'element-plus'
import { fileSize } from '../../../utils/displayFormatters'
import { t } from '../../localization/messages'
import type { useUploadPolicy } from '../uploadPolicy'
const props = defineProps<{ policy: ReturnType<typeof useUploadPolicy> }>()
const { limits, loading, error, progress, load } = props.policy
</script>
<template>
  <div class="full-line muted" role="status">
    <span v-if="loading">{{ t('files.readLimits') }}</span>
    <template v-else-if="error">{{ error }} <el-button :icon="RefreshRight" link @click="load">{{ t('common.retry') }}</el-button></template>
    <template v-else-if="limits">
      {{ t('files.perFile',{size:fileSize(limits.maxFileBytes!)}) }}
      <div v-if="limits.allowedExtensions?.length">{{ t('wave.uploadAllowed') }} · {{ limits.allowedExtensions.join(', ') }}</div>
      <div v-if="limits.blockedExtensions?.length">{{ t('wave.uploadBlocked') }} · {{ limits.blockedExtensions.join(', ') }}</div>
    </template>
    <template v-if="progress !== undefined">
      {{ t(progress === 100 ? 'files.saving' : 'files.uploading') }}
      <el-progress :percentage="progress ?? 0" :indeterminate="progress === null" />
    </template>
  </div>
</template>
<style scoped>.muted { overflow-wrap:anywhere; font-size:13px }</style>
