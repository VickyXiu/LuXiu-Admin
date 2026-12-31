<script setup lang="ts">
import { Alert as TAlert, Button as TButton, Option as TOption, Progress as TProgress, Radio as TRadio, RadioGroup as TRadioGroup, MessagePlugin } from 'tdesign-vue-next'
import { computed, onBeforeUnmount, onDeactivated, ref, watch } from 'vue'
import { CloseIcon as Close, RefreshIcon as Refresh, SettingIcon as Setting } from 'tdesign-icons-vue-next'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { PageDialog } from '../../../components/PageOverlays'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePageGuard } from '../../../hooks/workspaceState'
import type { Region, RegionSyncInput, RegionSyncStatus } from '../../../types/v1.generated'
import { displayError, request } from '../../../utils/apiClient'
import { onPageVisit } from '../../collaboration/composables/useActivity'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { booleanOptions, dictionaryChoices, listSeparator, t } from '../composables/messageStore'

const props = defineProps<{ provinces: Region[] }>()
const emit = defineEmits<{ synced: [] }>()
const path = '/regions/sync-amap'
const open = ref(false)
const session = useSessionStore()
const level = ref<number>()
const specific = ref<boolean>()
const levels = computed(() => dictionaryChoices(session.dicts.region_sync_level))
const selected = ref<string[]>([])
const options = computed(() => props.provinces.flatMap(row => {
  const code = row.code?.trim()
  return row.level === 1 && code && /^\d{2}(0000)?$/.test(code)
    ? [{ code:code.padEnd(6,'0'), name:row.name?.trim() || '—' }] : []
}))
watch(options, items => {
  selected.value = selected.value.filter(code => items.some(item => item.code === code))
  if (!items.length && specific.value) specific.value = undefined
})
const scopes = computed(() => booleanOptions(session.dicts.region_sync_scope).filter(item => !item.value || options.value.length))
const ready = computed(() => levels.value.some(item => Number(item.value) === level.value)
  && scopes.value.some(item => !item.disabled && item.value === specific.value) && (!specific.value || selected.value.length > 0))
const result = ref<RegionSyncStatus>()
const running = computed(() => result.value?.status === 'RUNNING')
const progress = computed(() => result.value?.progressPercent ?? 0)
const label = computed(() => running.value ? t('regions.syncing',{progress:progress.value}) : t('regions.sync'))
const coverage = computed(() => result.value?.provinceCodes?.map(code =>
  options.value.find(item => item.code === code)?.name ?? '—').join(listSeparator()) || t('regions.nationwide'))
const submitting = ref(false)
const checking = ref(false)
const error = ref('')
const statusError = ref('')
let timer: ReturnType<typeof setTimeout> | undefined
let controller: AbortController | undefined
usePageGuard(() => false, () => submitting.value)

function update(state: RegionSyncStatus, started = false) {
  const tracking = started || running.value
  result.value = state
  if (running.value) {
    timer = setTimeout(check, 1500)
  } else if (tracking && state.status === 'SUCCEEDED') {
    MessagePlugin.success(t('regions.succeeded'))
    emit('synced')
  } else if (tracking && state.status === 'FAILED' && !open.value) {
    MessagePlugin.error(state.errorMessage || t('error.REGION_AMAP_FAILED'))
  }
}
async function check() {
  clearTimeout(timer)
  const signal = controller?.signal
  if (!signal || signal.aborted || checking.value) return
  checking.value = true
  try {
    const state = await request<RegionSyncStatus>(path + '/status', {signal})
    if (signal.aborted) return
    statusError.value = ''
    update(state)
  } catch (e) {
    if (!signal.aborted) {
      statusError.value = displayError(e as Error)
      if (running.value) timer = setTimeout(check, 4000)
    }
  } finally { if (!signal.aborted) checking.value = false }
}
function stop() {
  clearTimeout(timer)
  controller?.abort()
  checking.value = submitting.value = open.value = false
}
onPageVisit(() => {
  controller = new AbortController()
  void check()
})
onDeactivated(stop)
onBeforeUnmount(stop)

function show() {
  error.value = ''
  if (!running.value) {
    level.value = undefined
    specific.value = undefined
    selected.value = []
    if (result.value?.status === 'SUCCEEDED') result.value = undefined
  }
  open.value = true
}
async function start() {
  const signal = controller?.signal
  if (!signal || signal.aborted || running.value || submitting.value || checking.value || statusError.value) return
  if (!ready.value) return
  const provinceCodes = specific.value ? [...selected.value] : []
  const body: RegionSyncInput = { maxLevel:level.value, provinceCodes }
  submitting.value = true
  error.value = ''
  try {
    const state = await request<RegionSyncStatus>(path, {method:'POST', body, signal})
    if (!signal.aborted) update(state, true)
  } catch (e) {
    if (!signal.aborted) {
      error.value = displayError(e as Error)
      if ((e as { code?:string }).code === 'REGION_AMAP_BUSY') await check()
    }
  } finally { if (!signal.aborted) submitting.value = false }
}
defineExpose({ show, label })
</script>
<template>
  <t-button theme="primary" class="region-sync" @click="show"><template #icon><Refresh /></template>
    {{ label }}
  </t-button>
  <PageDialog v-if="open" :model-value="true" :title="t('regions.sync')" width="min(560px,94vw)" align-center
    :close-on-click-modal="!submitting" :close-on-press-escape="!submitting" :show-close="!submitting" @close="open=false">
    <div class="sync-body">
      <ListQueryError v-if="statusError" :error="statusError" retryable @retry="check" />
      <section v-if="result && result.status !== 'IDLE'" class="sync-progress" aria-live="polite">
        <strong>{{ result.status === 'SUCCEEDED' ? t('regions.succeeded') : running ? t('regions.syncing',{progress}) : t('status.FAILURE') }}</strong>
        <p>{{ coverage }} · {{ levels.find(item => Number(item.value) === result?.maxLevel)?.label ?? '—' }}</p>
        <t-progress :percentage="progress" :stroke-width="8" :status="running ? undefined : result.status === 'SUCCEEDED' ? 'success' : 'error'" />
        <div class="batch"><span>{{ t('regions.batches') }}</span><b>{{ result.completedBatches ?? 0 }} / {{ result.totalBatches ?? 0 }}</b></div>
        <dl class="sync-counts">
          <div v-for="(value,key) in {created:result.createdCount,updated:result.updatedCount,unchanged:result.unchangedCount,total:result.totalCount}" :key="key">
            <dt>{{ t(key === 'unchanged' ? 'settings.unchanged' : 'regions.'+key) }}</dt><dd>{{ value ?? 0 }}</dd>
          </div>
        </dl>
        <p v-if="running">{{ t('regions.background') }}</p>
        <Transition name="form-feedback">
          <t-alert v-if="result.status === 'FAILED'" theme="error" :message="result.errorMessage || t('error.REGION_AMAP_FAILED')" />
        </Transition>
      </section>
      <template v-if="!running && result?.status !== 'SUCCEEDED'">
        <div class="sync-options">
          <strong>{{ t('regions.syncLevel') }}</strong>
          <t-radio-group v-model="level" :aria-label="t('regions.syncLevel')" :disabled="submitting">
            <t-radio v-for="item in levels" :key="item.value" :value="Number(item.value)">{{ item.label }}</t-radio>
          </t-radio-group>
        </div>
        <div class="sync-options">
          <strong>{{ t('regions.scope') }}</strong>
          <t-radio-group v-model="specific" :aria-label="t('regions.scope')" :disabled="submitting">
            <t-radio v-for="item in scopes" :key="String(item.value)" :value="item.value" :disabled="item.disabled">{{ item.label }}</t-radio>
          </t-radio-group>
          <Transition name="form-feedback">
            <AdaptiveSelect v-if="specific" v-model="selected" multiple clearable filterable collapse-tags :max-collapse-tags="2"
              :disabled="submitting" :placeholder="t('regions.provinces')" :aria-label="t('regions.provinces')">
              <t-option v-for="item in options" :key="item.code" :value="item.code" :label="item.name" />
            </AdaptiveSelect>
          </Transition>
        </div>
        <Transition name="form-feedback"><t-alert v-if="error" theme="error" :message="error" /></Transition>
        <div class="sync-hint">
          <p>{{ t('regions.keyHint') }}</p>
          <t-button theme="primary" variant="text" :disabled="submitting" @click="$router.push('/parameters?groupCode=region')"><template #icon><Setting /></template>{{ t('regions.configure') }}</t-button>
        </div>
      </template>
    </div>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="submitting" @click="open=false"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <t-button theme="primary" v-if="result?.status === 'SUCCEEDED'" @click="show"><template #icon><Refresh /></template>{{ t('regions.again') }}</t-button>
      <t-button theme="primary" v-else-if="!running" :loading="submitting" :disabled="checking || !!statusError || !ready" @click="start"><template #icon><Refresh /></template>{{ t('regions.start') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.sync-body,.sync-progress,.sync-options { display:grid; grid-template-columns:minmax(0,1fr); gap:8px; overflow-wrap:anywhere }
.sync-body { gap:16px }
.sync-body p,.sync-counts dt { color:var(--muted); line-height:1.55 }
.sync-hint,.sync-counts { background:var(--hover); border-radius: 8px; padding:12px }
.sync-hint .t-button { height:auto; min-height:32px; margin:4px 0 0; margin-inline-start:-8px; padding:4px 8px; white-space:normal }
.sync-options :deep(.t-radio) { height:auto; min-height:32px; white-space:normal; margin-inline-end:16px }
.sync-options :deep(.t-radio__label) { line-height:1.45 }
.batch { display:flex; justify-content:space-between }
.sync-counts { display:grid; grid-template-columns:repeat(4,minmax(0,1fr)); gap:12px; margin:4px 0 }
.sync-counts dd { margin:4px 0 0; font-size:18px; color:var(--ink); font-weight:600 }
@media(max-width:540px) { .sync-counts { grid-template-columns:repeat(2,minmax(0,1fr)) } }
</style>
