<script setup lang="ts">
import { Button as TButton, MessagePlugin } from 'tdesign-vue-next'
import { PageDialog } from '../../components/PageOverlays'
import { logLabel } from './logPresentation'
import { CloseIcon, FolderExportIcon as FolderChecked, SettingIcon as Setting } from 'tdesign-icons-vue-next'
import { computed, ref } from 'vue'
import DynamicFormDialog, { type FormField } from '../../components/DynamicFormDialog.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import type { ArchiveLimits, ArchiveInput, ArchiveSummary, LogArchiveSetting } from '../../types/v1.generated'
import { request } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'

const emit = defineEmits<{ archived:[] }>()
const manage = useSessionStore().allowed('ops.manage')
const path = '/audit/archive-settings'
const { busy, perform } = useRecordAction()
const open = ref(false)
const form = ref<{[K in keyof ArchiveInput]?: ArchiveInput[K] | null}>({})
const last = ref('')
const summary = ref<ArchiveSummary>()
const limits = ref<ArchiveLimits>({})
const sources = [
  ['audit','monitor.audit','monitor.auditDays'], ['runtime','audit.runtime.title','monitor.runtimeDays'],
  ['openApi','openapi.callRecords.title','wave.openDays'], ['task','operations.history.title','wave.taskDays'],
]
const fields = computed<FormField[]>(() => [
  ...sources.flatMap(([key,name,days]): FormField[] => [
    { key:key + 'Enabled', label:t(name), kind:'switch' },
    { key:key + 'RetentionDays', label:t(days), kind:'integer', min:limits.value.minDays, max:limits.value.maxDays, required:true },
  ]),
  { key:'runAt', required:true, label:t('wave.runAt'), placeholder:'HH:mm', validate:v => !v || /^([01]\d|2[0-3]):[0-5]\d$/.test(String(v)) ? '' : t('wave.runAt') },
  { key:'autoArchiveEnabled', label:t('monitor.autoArchive'), kind:'switch' },
])
function edit() {
  void perform(async () => {
    const [settings, policy] = await Promise.all([request<LogArchiveSetting>(path), request<ArchiveLimits>(path + '/limits')])
    const { auditRetentionDays, runtimeRetentionDays, autoArchiveEnabled, lastArchivedAt, version,
      openApiRetentionDays, taskRetentionDays, auditEnabled, runtimeEnabled, openApiEnabled, taskEnabled, runAt } = settings
    limits.value = policy
    form.value = { auditRetentionDays, runtimeRetentionDays, autoArchiveEnabled, version,
      openApiRetentionDays, taskRetentionDays, auditEnabled, runtimeEnabled, openApiEnabled, taskEnabled, runAt }
    last.value = dateTime(lastArchivedAt ?? undefined)
    open.value = true
  })
}
function save() {
  if (!manage) return
  const value = form.value
  if (![value.autoArchiveEnabled,value.auditEnabled,value.runtimeEnabled,value.openApiEnabled,value.taskEnabled].every(v=>typeof v==='boolean')) {
    MessagePlugin.warning(t('parameters.selectValid'))
    return
  }
  void perform(async () => {
    await request(path,{ method:'PUT', body:{ ...form.value } })
    open.value = false
    MessagePlugin.success(t('common.saved'))
  })
}
function run() {
  if (!manage) return
  void perform(async () => {
    summary.value = await request<ArchiveSummary>(path + '/run',{ method:'POST' })
    emit('archived')
  }, t('monitor.confirmArchive'))
}
</script>
<template>
  <t-button theme="default" variant="outline" :disabled="busy" @click="edit"><template #icon><Setting /></template>{{ t('audit.archiveSettings') }}</t-button>
  <t-button theme="default" variant="outline" v-if="manage" :disabled="busy" @click="run"><template #icon><FolderChecked /></template>{{ t('monitor.archiveNow') }}</t-button>
  <PageDialog v-if="summary" :model-value="true" :title="t('audit.archiveTitle')" width="min(480px, 94vw)" @close="summary = undefined">
    <p class="wrap-anywhere">{{ t('monitor.archiveResult',{ ...summary, time:dateTime(summary.archivedAt) }) }}</p>
    <p class="mt-2">{{ t('wave.archiveResult',{ open:summary.openApiCount, tasks:summary.taskCount }) }}</p>
    <template #footer>
      <t-button theme="primary" @click="summary = undefined"><template #icon><CloseIcon /></template>{{ t('common.close') }}</t-button>
    </template>
  </PageDialog>
  <DynamicFormDialog v-if="open" v-model="form" open :columns="2" :readonly="!manage" :title="t('audit.archiveTitle')" :fields="fields"
    :pending="busy" @close="open = false" @submit="save">
    <template #before-fields>
      <div class="full-line">{{ t('audit.archivedAt') }} · {{ last }} · {{ limits.timeZone }}
        <p>{{ t('audit.archiveLimits',{ min:limits.minDays, max:limits.maxDays, size:limits.batchSize, seconds:limits.maxRunSeconds }) }}<template v-if="limits.sources?.length"> · {{ limits.sources.map(logLabel).join(' / ') }}</template></p>
      </div>
    </template>
  </DynamicFormDialog>
</template>
