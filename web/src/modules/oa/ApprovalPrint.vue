<script setup lang="ts">
import { ref } from 'vue'
import { ElButton } from 'element-plus'
import { Close, Printer } from '@element-plus/icons-vue'
import type { PrintRender } from '../../types/v1.generated'
import { PageDialog } from '../../components/PageOverlays'
import ListQueryError from '../../components/ListQueryError.vue'
import { useSnapshot } from '../collaboration/activity'
import HiprintFrame from '../printing/components/HiprintFrame.vue'
import { t } from '../localization/messages'
import type { Reference } from './actions'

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
  <PageDialog :model-value="true" append-to-body :title="t('oa.print')" width="min(900px,95vw)" @close="$emit('close')">
    <ListQueryError :error="error || renderError" retryable @retry="prepare" />
    <p v-if="loading">{{ t('common.loading') }}</p>
    <HiprintFrame v-else-if="!error && !renderError && data?.layoutJson && data.printData"
      ref="output" :layout-json="data.layoutJson" :print-data="data.printData"
      :paper-size="data.paperSize || undefined" :orientation="data.orientation || undefined"
      @ready="ready=true" @error="renderError=$event" />
    <template #footer>
      <el-button :icon="Close" @click="$emit('close')">{{ t('common.close') }}</el-button>
      <el-button type="primary" :disabled="!ready || !!renderError" :icon="Printer" @click="output?.print()">{{ t('printing.print') }}</el-button>
    </template>
  </PageDialog>
</template>
