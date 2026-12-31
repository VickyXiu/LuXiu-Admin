<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { ref } from 'vue'
import { CloseIcon as Close, PrintIcon as Printer } from 'tdesign-icons-vue-next'
import type { PrintRender } from '../../../types/v1.generated'
import { PageDialog } from '../../../components/PageOverlays'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useSnapshot } from '../../collaboration/composables/useActivity'
import HiprintFrame from '../../reporting/components/HiprintFrame.vue'
import { t } from '../../configuration/composables/messageStore'
import type { Reference } from '../model/actions'

const props = defineProps<{ instanceId: string; reference: Reference }>()
defineEmits<{ close: [] }>()
const output = ref<InstanceType<typeof HiprintFrame>>()
const ready = ref(false)
const renderError = ref('')
const { data, load, error, loading } = useSnapshot<PrintRender>('/oa/instances/' + props.instanceId + '/print')
async function prepare() {
  const {context,id} = props.reference
  if (context === 'monitor') return
  ready.value = false
  renderError.value = ''
  const ok = await load(context === 'task' ? {taskId:id} : context === 'cc' ? {ccId:id} : undefined)
  if (ok && (!data.value?.layoutJson || !data.value.printData)) renderError.value = t('printing.unsupported')
}
void prepare()
</script>
<template>
  <PageDialog :model-value="true" :title="t('oa.print')" width="min(900px,95vw)" @close="$emit('close')">
    <ListQueryError :error="error || renderError" retryable @retry="prepare" />
    <p v-if="loading">{{ t('common.loading') }}</p>
    <HiprintFrame v-else-if="!error && !renderError && data?.layoutJson && data.printData"
      ref="output" :layout-json="data.layoutJson" :print-data="data.printData"
      :paper-size="data.paperSize || undefined" :orientation="data.orientation || undefined"
      @ready="ready=true" @error="renderError=$event" />
    <template #footer>
      <t-button theme="default" variant="outline" @click="$emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <t-button theme="primary" :disabled="!ready || !!renderError" @click="output?.print()"><template #icon><Printer /></template>{{ t('printing.print') }}</t-button>
    </template>
  </PageDialog>
</template>
