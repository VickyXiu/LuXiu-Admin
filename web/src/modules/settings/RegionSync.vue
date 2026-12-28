<script setup lang="ts">
import { computed, onBeforeUnmount, onDeactivated, ref, watch } from 'vue'
import { ElAlert, ElButton, ElMessage, ElOption, ElProgress, ElRadio, ElRadioGroup } from 'element-plus'
import { Close, Refresh, Setting } from '@element-plus/icons-vue'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { PageDialog } from '../../components/PageOverlays'
import ListQueryError from '../../components/ListQueryError.vue'
import { usePageGuard } from '../../hooks/workspaceState'
import type { Region, RegionSyncInput, RegionSyncStatus } from '../../types/v1.generated'
import { displayError, request } from '../../utils/apiClient'
import { onPageVisit } from '../collaboration/activity'
import { listSeparator, t } from '../localization/messages'

const props = defineProps<{ provinces: Region[] }>()
const emit = defineEmits<{ synced: [] }>()
const path = '/regions/sync-amap'
const open = ref(false)
const level = ref(4)
const specific = ref(false)
const selected = ref<string[]>([])
const options = computed(() => props.provinces.flatMap(row => {
  const code = row.code?.trim()
  return row.level === 1 && code && /^\d{2}(0000)?$/.test(code)
    ? [{ code:code.padEnd(6,'0'), name:row.name || code }] : []
}))
watch(options, items => {
  selected.value = selected.value.filter(code => items.some(item => item.code === code))
  if (!items.length) specific.value = false
})
const result = ref<RegionSyncStatus>()
const running = computed(() => result.value?.status === 'RUNNING')
const progress = computed(() => result.value?.progressPercent ?? 0)
const label = computed(() => running.value ? t('regions.syncing',{progress:progress.value}) : t('regions.sync'))
const coverage = computed(() => result.value?.provinceCodes?.map(code =>
  options.value.find(item => item.code === code)?.name ?? code).join(listSeparator()) || t('regions.nationwide'))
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
    ElMessage.success(t('regions.succeeded'))
    emit('synced')
  } else if (tracking && state.status === 'FAILED' && !open.value) {
    ElMessage.error(state.errorMessage || t('error.REGION_AMAP_FAILED'))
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
    level.value = 4
    specific.value = false
    selected.value = []
    if (result.value?.status === 'SUCCEEDED') result.value = undefined
  }
  open.value = true
}
async function start() {
  const signal = controller?.signal
  if (!signal || signal.aborted || running.value || submitting.value || checking.value || statusError.value) return
  const provinceCodes = specific.value ? [...selected.value] : []
  if (specific.value && !provinceCodes.length) return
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
  <el-button class="region-sync" type="primary" :icon="Refresh" @click="show">
    {{ label }}
  </el-button>
  <PageDialog v-if="open" :model-value="true" :title="t('regions.sync')" width="min(560px,94vw)" append-to-body align-center
    :close-on-click-modal="!submitting" :close-on-press-escape="!submitting" :show-close="!submitting" @close="open=false">
    <div class="sync-body">
      <ListQueryError v-if="statusError" :error="statusError" retryable @retry="check" />
      <section v-if="result && result.status !== 'IDLE'" class="sync-progress" aria-live="polite">
        <strong>{{ result.status === 'SUCCEEDED' ? t('regions.succeeded') : running ? t('regions.syncing',{progress}) : t('status.FAILURE') }}</strong>
        <p>{{ coverage }} · {{ t(result.maxLevel === 3 ? 'regions.three' : 'regions.four') }}</p>
        <el-progress :percentage="progress" :stroke-width="8" :status="running ? undefined : result.status === 'SUCCEEDED' ? 'success' : 'exception'" />
        <div class="batch"><span>{{ t('regions.batches') }}</span><b>{{ result.completedBatches ?? 0 }} / {{ result.totalBatches ?? 0 }}</b></div>
        <dl class="sync-counts">
          <div v-for="(value,key) in {created:result.createdCount,updated:result.updatedCount,unchanged:result.unchangedCount,total:result.totalCount}" :key="key">
            <dt>{{ t(key === 'unchanged' ? 'settings.unchanged' : 'regions.'+key) }}</dt><dd>{{ value ?? 0 }}</dd>
          </div>
        </dl>
        <p v-if="running">{{ t('regions.background') }}</p>
        <Transition name="form-feedback">
          <el-alert v-if="result.status === 'FAILED'" type="error" :closable="false" :title="result.errorMessage || t('error.REGION_AMAP_FAILED')" />
        </Transition>
      </section>
      <template v-if="!running && result?.status !== 'SUCCEEDED'">
        <div class="sync-options">
          <strong>{{ t('regions.syncLevel') }}</strong>
          <el-radio-group v-model="level" :aria-label="t('regions.syncLevel')" :disabled="submitting">
            <el-radio :value="4">{{ t('regions.four') }}</el-radio>
            <el-radio :value="3">{{ t('regions.three') }}</el-radio>
          </el-radio-group>
        </div>
        <div class="sync-options">
          <strong>{{ t('regions.scope') }}</strong>
          <el-radio-group v-model="specific" :aria-label="t('regions.scope')" :disabled="submitting">
            <el-radio :value="false">{{ t('regions.nationwide') }}</el-radio>
            <el-radio v-if="options.length" :value="true">{{ t('regions.specific') }}</el-radio>
          </el-radio-group>
          <AdaptiveSelect v-if="specific" v-model="selected" multiple clearable filterable collapse-tags :max-collapse-tags="2"
            :disabled="submitting" :placeholder="t('regions.provinces')" :aria-label="t('regions.provinces')">
            <el-option v-for="item in options" :key="item.code" :value="item.code" :label="item.name" />
          </AdaptiveSelect>
        </div>
        <Transition name="form-feedback"><el-alert v-if="error" type="error" :closable="false" :title="error" /></Transition>
        <div class="sync-hint">
          <p>{{ t('regions.keyHint') }}</p>
          <el-button :icon="Setting" link type="primary" :disabled="submitting" @click="$router.push('/parameters?groupCode=region')">{{ t('regions.configure') }}</el-button>
        </div>
      </template>
    </div>
    <template #footer>
      <el-button :icon="Close" :disabled="submitting" @click="open=false">{{ t('common.close') }}</el-button>
      <el-button :icon="Refresh" v-if="result?.status === 'SUCCEEDED'" type="primary" @click="show">{{ t('regions.again') }}</el-button>
      <el-button :icon="Refresh" v-else-if="!running" type="primary" :loading="submitting" :disabled="checking || !!statusError || (specific && !selected.length)" @click="start">{{ t('regions.start') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.sync-body,.sync-progress,.sync-options { display:grid; grid-template-columns:minmax(0,1fr); gap:8px; overflow-wrap:anywhere }
.sync-body { gap:16px }
.sync-body p,.sync-counts dt { color:var(--muted); line-height:1.55 }
.sync-hint,.sync-counts { background:var(--hover); border-radius:10px; padding:12px }
.sync-hint button { margin-top:6px }
.sync-options :deep(.el-radio) { height:auto; min-height:32px; white-space:normal; margin-inline-end:16px }
.sync-options :deep(.el-radio__label) { line-height:1.45 }
.batch { display:flex; justify-content:space-between }
.sync-counts { display:grid; grid-template-columns:repeat(4,minmax(0,1fr)); gap:10px; margin:4px 0 }
.sync-counts dd { margin:3px 0 0; font-size:18px; color:var(--ink); font-weight:600 }
@media(max-width:540px) { .sync-counts { grid-template-columns:repeat(2,minmax(0,1fr)) } }
</style>
