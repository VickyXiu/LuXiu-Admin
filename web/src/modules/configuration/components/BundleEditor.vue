<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { CloseIcon as Close } from 'tdesign-icons-vue-next'
import { ref } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import { t } from '../composables/messageStore'
import type { BundleLanguage } from '../model/bundleTerms'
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
    <template #footer><t-button theme="default" variant="outline" @click="close"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
