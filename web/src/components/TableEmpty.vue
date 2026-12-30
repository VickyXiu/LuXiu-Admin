<script setup lang="ts">
import { ref } from 'vue'
import { FolderOpenIcon } from 'tdesign-icons-vue-next'
import { Empty as TEmpty } from 'tdesign-vue-next'
import { t } from '../modules/localization/locale'
import { useMainListRoom } from '../hooks/useViewportRoom'

const props = defineProps<{ text?: string; standalone?: boolean }>()
const root = ref<HTMLElement>()
if (props.standalone) useMainListRoom(() => root.value)
</script>

<template>
  <span ref="root" class="table-empty" role="status">
    <t-empty :title="text ?? t('common.noRecords')" size="small">
      <template #image><span class="table-empty-icon" aria-hidden="true"><FolderOpenIcon /></span></template>
    </t-empty>
  </span>
</template>
