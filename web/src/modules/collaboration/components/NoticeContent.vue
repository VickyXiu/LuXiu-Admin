<script setup lang="ts">
import { isRichText, sanitizeHtml } from '../../../utils/sanitizeHtml'
import { t } from '../../configuration/composables/localeStore'
/** 组件 --> 公告预览和阅读页共用正文样式、纯文本换行和附件顺序。 */
import { fileSize } from '../../../utils/displayFormatters'
import type { Row } from '../../../utils/apiClient'

defineProps<{ content: string; format: string; attachments?: Row[]; priority?: Row | null }>()
</script>

<template>
  <p v-if="priority" class="article-meta">
    {{ t('notice.priorityValue', {
      label: priority.enabled === false ? t('common.disabledHint', { label: priority.label }) : priority.label,
    }) }}
  </p>
  <div v-if="isRichText(format)" class="article-content" v-html="sanitizeHtml(content)"></div>
  <div v-else class="article-content plain">{{ content }}</div>
  <section v-if="attachments?.length" class="attachments">
    <h2>{{ t('notice.attachments') }}</h2>
    <div v-for="file in attachments" :key="file.id" class="attachment-row">
      <span
        >{{ file.originalName }} <small class="muted">{{ fileSize(file.sizeBytes) }}</small></span
      >
      <slot name="attachment-action" :file="file" />
    </div>
  </section>
</template>
