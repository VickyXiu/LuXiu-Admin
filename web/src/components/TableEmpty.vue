<script setup lang="ts">
import { FolderOpenIcon } from 'tdesign-icons-vue-next'
import { Empty as TEmpty } from 'tdesign-vue-next'
import { t } from '../modules/configuration/composables/localeStore'

defineProps<{ text?: string; standalone?: boolean }>()
</script>

<template>
  <span class="table-empty" :class="{ standalone }" role="status">
    <t-empty :title="text ?? t('common.noRecords')" size="small">
      <template #image><span class="table-empty-icon" aria-hidden="true"><FolderOpenIcon /></span></template>
    </t-empty>
  </span>
</template>
