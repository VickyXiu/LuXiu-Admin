<script setup lang="ts">
import { Close } from '@element-plus/icons-vue'
import { ref } from 'vue'
import { ElButton } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import { t } from '../localization/messages'
import type { BundleLanguage } from './bundleTerms'
import BundlePanel from './BundlePanel.vue'

defineProps<{ code: string; languageName?: string; languages?: BundleLanguage[] }>()
const emit = defineEmits<{ close: []; changed: [] }>()
const panel = ref<InstanceType<typeof BundlePanel>>()
async function close() {
  if (await panel.value?.canLeave()) emit('close')
}
</script>

<template>
  <PageDialog :model-value="true" :title="t('wave.bundle') + ' · ' + code" :before-close="close" width="min(1060px,96vw)">
    <BundlePanel ref="panel" :code="code" :languages="languages" :language-name="languageName" @changed="emit('changed')" />
    <template #footer><el-button :icon="Close" @click="close">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
