<script setup lang="ts">
import { useClipboard } from '@vueuse/core'
import { Alert as TAlert, Button as TButton, Checkbox as TCheckbox, Radio as TRadio, RadioGroup as TRadioGroup, MessagePlugin } from 'tdesign-vue-next'
import { CheckIcon as Check, CloseIcon as Close, FileCopyIcon as CopyDocument, UploadIcon as Upload, BrowseIcon as View } from 'tdesign-icons-vue-next'
import ExportDropdown from '../../../components/ExportDropdown.vue'
import { computed, onMounted, ref, shallowRef } from 'vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListPagination from '../../../components/ListPagination.vue'
import { PageDialog } from '../../../components/PageOverlays'
import { usePageGuard } from '../../../hooks/workspaceState'
import { displayError, ApiError, request, saveBlob } from '../../../utils/apiClient'
import { dictionaryChoices, t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { labelKey } from '../model/resources'

import type { ImportLimits, ImportPreview, ImportResult, ImportRow, InitialPasswordItem, ImportCommit } from '../../../types/v1.generated'

type Present<T> = { [K in keyof T]-?: NonNullable<T[K]> }
type Preview = Present<ImportPreview>
type Result = Omit<Present<ImportResult>, 'initialPasswords'> & { initialPasswords: Present<InitialPasswordItem>[] }
const props = defineProps<{ kind: 'users' | 'orgs' }>()
const emit = defineEmits<{ close: []; saved: [] }>()
const employees = props.kind === 'users'
const title = computed(() => t('imports.title', { kind: t(employees ? 'imports.employees' : 'organization.departments.title') }))
const file = shallowRef<File>()
const filePicker = shallowRef<HTMLInputElement>()
const pending = ref(false)
const limits = ref<ImportLimits>()
const session = useSessionStore()
const modes = computed(() => dictionaryChoices(session.dicts.import_mode))
const mode = ref<'CREATE_ONLY' | 'UPSERT'>()
const receipt = ref('')
onMounted(async () => {
  try { limits.value = await request<ImportLimits>('/org-imports/limits') }
  catch (e) { failure.value = displayError(e as Error) }
})
const skipErrors = ref(false)
const failure = ref('')
const preview = shallowRef<Preview>()
const result = shallowRef<Result>()
const page = ref(1)
const size = ref(session.pagination.defaultSize)
const allRows = computed(() => result.value?.failedRows ?? preview.value?.rows ?? [])
const visible = computed(() => allRows.value.slice((page.value - 1) * size.value, page.value * size.value))
const hasErrors = computed(() => !!preview.value?.summary.errorCount)
const canCommit = computed(() => !!mode.value && !!preview.value?.importToken && (!hasErrors.value || skipErrors.value) &&
  (preview.value.summary.total ?? 0) > (preview.value.summary.errorCount ?? 0))
const delivering = () => !!result.value?.initialPasswords?.length
usePageGuard(() => false, () => pending.value || delivering(), delivering)
function close() {
  if (pending.value) return
  result.value = undefined
  preview.value = undefined
  emit('close')
}
function select(event: Event) {
  file.value = (event.target as HTMLInputElement).files?.[0]
  preview.value = undefined
  skipErrors.value = false
  failure.value = ''
}
async function run(step: 'template' | 'preview' | 'commit' | 'errors', format = 'xlsx') {
  if (pending.value || (result.value && step !== 'errors') || (step === 'commit' && !canCommit.value)) return
  pending.value = true
  failure.value = ''
  try {
    if (step === 'errors') {
      const importToken = preview.value?.importToken ?? receipt.value
      if (!importToken) return
      saveBlob(await request<Blob>('/org-imports/errors',{method:'POST',query:{format},body:{importToken},blob:true}),props.kind + '-errors.' + format)
    } else if (step === 'template') {
      const blob = await request<Blob>('/org-imports/template', { query: { kind: props.kind, format }, blob: true })
      saveBlob(blob, props.kind + '.' + format)
    } else if (step === 'preview') {
      preview.value = undefined
      skipErrors.value = false
      if (!file.value?.size) throw new Error(t(file.value ? 'settings.emptyFile' : 'files.chooseRequired'))
      if (limits.value?.maxUploadBytes && file.value.size > limits.value.maxUploadBytes)
        throw new Error(t('wave.tooLarge',{bytes:limits.value.maxUploadBytes}))
      const body = new FormData()
      if (!mode.value) return
      body.append('mode',mode.value)
      body.append('file', file.value)
      body.append('kind', props.kind)
      const data = await request<Preview>('/org-imports/preview', { method: 'POST', body })
      if (data.kind !== props.kind) throw new Error(t('client.failed'))
      page.value = 1
      preview.value = data
    } else {
      if (!mode.value) return
      const body: ImportCommit = { mode: mode.value, importToken: preview.value!.importToken, skipErrors: skipErrors.value }
      result.value = await request<Result>('/org-imports/commit', { method: 'POST', body })
      receipt.value = preview.value!.importToken
      preview.value = undefined
      file.value = undefined
      page.value = 1
      emit('saved')
    }
  } catch (e) {
    if (e instanceof ApiError && ['IMPORT_TOKEN_INVALID', 'IMPORT_CHANGED'].includes(e.code ?? '')) preview.value = undefined
    failure.value = displayError(e as Error)
  } finally { pending.value = false }
}
const { copy:copyText } = useClipboard({ legacy:true })
async function copy(password: string) {
  try {
    await copyText(password)
    MessagePlugin.success(t('common.copied'))
  } catch { MessagePlugin.warning(t('credentials.copyManually')) }
}
const captions: Record<string, string> = { orgCode: 'departments.code', posCode: 'positions.code', parentCode: 'settings.parentCode' }
function action(row: ImportRow) {
  if (!row.valid) return t('settings.invalid')
  if (row.action === 'CREATE') return t('common.add')
  if (row.action === 'UPDATE') return t('settings.update')
  return t('settings.unchanged')
}
</script>

<template>
  <PageDialog :model-value="true" :title="title" width="min(880px,94vw)" :close-on-click-modal="false" :before-close="close">
    <div class="import-flow">
      <template v-if="!result">
        <small>{{ t(employees ? 'imports.employeeHint' : 'imports.departmentHint') }}</small>
        <small v-if="limits">{{ t('wave.limits',{rows:limits.maxRows,bytes:limits.maxUploadBytes}) }}</small>
        <div class="field-label grid gap-2 text-[13px] font-medium">
          <span>{{ t('imports.mode') }}<span class="required" aria-hidden="true"> *</span></span>
          <t-radio-group v-model="mode" :aria-label="t('imports.mode')" :disabled="pending" @change="preview = undefined; skipErrors = false">
            <t-radio v-for="item in modes" :key="item.value" :value="item.value">{{ item.label }}</t-radio>
          </t-radio-group>
        </div>
        <div class="file-actions">
          <ExportDropdown :disabled="pending" :label="t('common.download')" :excel-label="t('sheets.template')"
            :csv-label="t('settings.template')" @select="run('template', $event)" />
          <input ref="filePicker" hidden type="file" accept=".xlsx,.csv,text/csv,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" :aria-label="t('files.local')" :disabled="pending" @change="select" />
          <t-button theme="default" variant="outline" :disabled="pending" @click="filePicker?.click()">
            <template #icon><Upload /></template>{{ t('files.local') }}
          </t-button>
          <span v-if="file" class="min-w-0 truncate" :title="file.name">{{ file.name }}</span>
          <t-button theme="default" variant="outline" :disabled="!file || !mode || pending" @click="run('preview')"><template #icon><View /></template>{{ t('imports.preview') }}</t-button>
        </div>
        <template v-if="preview">
          <strong>{{ t('settings.summary', { ...preview.summary }) }}</strong>
          <t-checkbox v-if="hasErrors" v-model="skipErrors" :disabled="pending">{{ t('imports.partial') }}</t-checkbox>
        </template>
      </template>
      <template v-else>
        <strong>{{ t('settings.result', { createdCount: result.createdCount, updatedCount: result.updatedCount,
          skippedCount: result.skippedCount, failed: result.failedRows?.length ?? 0 }) }}</strong>
        <Transition name="form-feedback">
          <t-alert v-if="delivering()" theme="warning" :title="t('credentials.once')" />
        </Transition>
        <div v-for="item in result.initialPasswords" :key="item.account" class="credentials">
          <b>{{ item.account }}</b><code>{{ item.initialPassword }}</code>
          <t-button theme="default" variant="outline" @click="copy(item.initialPassword)"><template #icon><CopyDocument /></template>{{ t('common.copy') }}</t-button>
        </div>
      </template>
      <p v-if="employees && (result?.deliveryMode || limits?.deliveryMode)">{{ t((result?.deliveryMode || limits?.deliveryMode) === 'EMAIL' ? 'wave.email' : 'wave.manual') }}</p>
      <Transition name="form-feedback">
        <t-alert v-if="result?.deliveryFailures?.length" theme="warning" :title="t('wave.failedDelivery') + ' · ' + result.deliveryFailures.join(', ')" />
      </Transition>
      <div v-if="hasErrors || result?.failedRows?.length" class="file-actions">
        <ExportDropdown :disabled="pending" :label="t('wave.receipt')" @select="run('errors', $event)" />
      </div>
      <Transition name="form-feedback"><t-alert v-if="failure" theme="error" :title="failure" /></Transition>
      <div v-if="allRows.length">
        <AdaptiveTable :data="visible" row-key="rowNo" data-card-below="640">
          <RecordColumn col-key="rowNo" :title="t('settings.row')" width="80" />
          <RecordColumn :title="t('imports.action')" width="106">
            <template #default="{ row }"><span :class="{ invalid: !row.valid }">{{ action(row) }}</span></template>
          </RecordColumn>
          <RecordColumn :title="t('settings.data')" min-width="220">
            <template #default="{ row }">
              <span v-for="(value, key) in row.data" :key="key" class="datum">{{ t(captions[key] ?? labelKey(String(key)), {}, String(key)) }} · {{ value || '—' }}</span>
            </template>
          </RecordColumn>
          <RecordColumn col-key="reason" :title="t('imports.result')" min-width="146" />
        </AdaptiveTable>
        <ListPagination :total="allRows.length" :page="page" :size="size" @change="page = $event" @size="size = $event; page = 1" />
      </div>
    </div>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="pending" @click="close"><template #icon><component :is="result ? Check : Close" /></template>{{ t(result ? 'common.done' : 'common.close') }}</t-button>
      <t-button theme="primary" v-if="!result" :disabled="!canCommit || pending" @click="run('commit')"><template #icon><Upload /></template>{{ t('imports.commit') }}</t-button>
    </template>
  </PageDialog>
</template>

<style scoped>
.import-flow { display:grid; grid-template-columns:minmax(0,1fr); gap:12px; overflow-wrap:anywhere }
.file-actions,.credentials { display:flex; align-items:center; gap:8px; flex-wrap:wrap }
.credentials code { user-select:all }
.datum { display:inline-block; margin-inline-end:12px; max-width:100% }
.invalid { color:var(--td-error-color) }
</style>
