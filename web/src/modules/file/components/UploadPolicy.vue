<script setup lang="ts">
import { Loading as TLoading, Button as TButton, Progress as TProgress } from 'tdesign-vue-next'
import { RefreshIcon as RefreshRight } from 'tdesign-icons-vue-next'
import { fileSize } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
import type { useUploadPolicy } from '../composables/useUploadPolicy'
const props = defineProps<{ policy: ReturnType<typeof useUploadPolicy> }>()
const { limits, loading, error, progress, load } = props.policy
</script>
<template>
  <div class="full-line muted grid min-w-0 grid-cols-1 gap-1" role="status">
    <span v-if="loading">{{ t('files.readLimits') }}</span>
    <template v-else-if="error">{{ error }} <t-button theme="default" variant="text" @click="load"><template #icon><RefreshRight /></template>{{ t('common.retry') }}</t-button></template>
    <template v-else-if="limits">
      <span>{{ t('files.perFile',{size:fileSize(limits.maxFileBytes!)}) }}</span>
      <div v-if="limits.allowedExtensions?.length">{{ t('wave.uploadAllowed') }} · {{ limits.allowedExtensions.join(', ') }}</div>
      <div v-if="limits.blockedExtensions?.length">{{ t('wave.uploadBlocked') }} · {{ limits.blockedExtensions.join(', ') }}</div>
    </template>
    <template v-if="progress !== undefined">
      <span>{{ t(progress === 100 ? 'files.saving' : 'files.uploading') }}</span>
      <t-loading v-if="progress === null" size="small" />
      <t-progress v-else :percentage="progress" />
    </template>
  </div>
</template>
<style scoped>.muted { overflow-wrap:anywhere; font-size:var(--td-font-size-body-small) }</style>
