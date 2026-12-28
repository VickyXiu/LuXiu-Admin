<script setup lang="ts">
import { ref } from 'vue'
import { Files } from '@element-plus/icons-vue'
import { t } from '../modules/localization/locale'
import { useMainListRoom } from '../hooks/useViewportRoom'

const props = defineProps<{ text?: string; standalone?: boolean }>()
const root = ref<HTMLElement>()
if (props.standalone) useMainListRoom(() => root.value)
</script>

<template>
  <span ref="root" class="table-empty" role="status">
    <span class="table-empty-icon" aria-hidden="true"><Files /></span>
    <span>{{ text ?? t('common.noRecords') }}</span>
  </span>
</template>
