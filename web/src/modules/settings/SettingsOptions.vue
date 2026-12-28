<script setup lang="ts">
import { Bell, Check, Close, OfficeBuilding, Setting } from '@element-plus/icons-vue'
import { computed, ref } from 'vue'
import { ElButton, ElInput, ElMessage, ElOption, ElSelect } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import { usePageGuard } from '../../hooks/workspaceState'
import { confirmFormClose } from '../../hooks/useUnsavedForm'
import { useRequestError } from '../../hooks/useRequestError'
import { request } from '../../utils/apiClient'
import SysDict from '../../components/SysDict.vue'
import type { LanguageSet, ReminderSettings, NoticeDefaults, NoticeDefaultsInput } from '../../types/v1.generated'
import { activeLanguages, refreshLanguageOptions } from '../localization/activeLanguages'
import { t } from '../localization/messages'
import { reminderDays } from './settings'

const props = defineProps<{ enterprise:boolean; editable:boolean }>()
const emit = defineEmits<{saved:[]}>()
const showError = useRequestError()
type Mode = 'reminders'|'tenantLanguages'|'draftPolicy'
const mode = ref<Mode>()
const policy = ref<NoticeDefaultsInput>({})
const busy = ref(false)
const codes = ref<string[]>([])
const days = ref('')
const channel = ref('')
const locked = ref(false)
const initial = ref('')
const state = () => JSON.stringify([codes.value, days.value, channel.value, policy.value])
const dirty = () => !!mode.value && state() !== initial.value
const writable = computed(() => props.editable && (mode.value !== 'reminders' || !locked.value))
usePageGuard(dirty, () => busy.value)
async function close() {
  if (await confirmFormClose(dirty(),busy.value)) mode.value = undefined
}
async function open(key: Mode) {
  if (busy.value) return
  busy.value = true
  try {
    if (key === 'draftPolicy') {
      const {publishMode,contentFormat,receiptMode} = await request<NoticeDefaults>('/notices/draft-defaults')
      policy.value = {publishMode,contentFormat,receiptMode}
    } else if (key === 'tenantLanguages') {
      codes.value = (await request<LanguageSet>('/languages/tenant')).codes ?? []
    } else {
      const data = await request<ReminderSettings>('/expiry-reminders')
      days.value = data.days?.join(', ') ?? ''
      channel.value = data.channel ?? ''
      locked.value = !!data.explicitPlan && props.enterprise
    }
    initial.value = state()
    mode.value = key
  } catch (e) { showError(e) }
  finally { busy.value = false }
}
async function save() {
  if (busy.value || !writable.value || !mode.value) return
  busy.value = true
  try {
    if (mode.value === 'draftPolicy') {
      if (!policy.value.publishMode || !policy.value.receiptMode || !policy.value.contentFormat) return ElMessage.warning(t('parameters.selectValid'))
      await request('/notices/draft-defaults',{method:'PUT',body:policy.value})
      mode.value = undefined
      emit('saved')
    } else if (mode.value === 'tenantLanguages') {
      await request('/languages/tenant',{ method:'PUT',body:{codes: codes.value} })
      mode.value = undefined
      await refreshLanguageOptions()
    } else {
      const values = reminderDays(days.value)
      if (!values.length || !channel.value) return ElMessage.warning(t('parameters.selectValid'))
      await request('/expiry-reminders',{method:'PUT',body:{days:values,channel:channel.value}})
      mode.value = undefined
      emit('saved')
    }
    ElMessage.success(t('common.saved'))
  } catch (e) { showError(e) }
  finally { busy.value = false }
}
</script>
<template>
  <el-button :icon="Bell" :disabled="busy" @click="open('reminders')">{{ t('wave.reminders') }}</el-button>
  <el-button :icon="OfficeBuilding" v-if="enterprise" :disabled="busy" @click="open('tenantLanguages')">{{ t('wave.tenantLanguages') }}</el-button>
  <el-button :icon="Setting" v-if="enterprise" :disabled="busy" @click="open('draftPolicy')">{{ t('wave.draftPolicy') }}</el-button>
  <PageDialog v-if="mode" :model-value="true" :title="t('wave.' + mode)" :before-close="close" width="min(520px,94vw)">
    <div v-if="mode === 'tenantLanguages'" class="field-label">
      <el-select v-model="codes" multiple filterable allow-create default-first-option :disabled="!writable || busy" :aria-label="t('wave.tenantLanguages')">
        <el-option v-for="item in activeLanguages" :key="item.code" :label="item.name" :value="item.code" />
      </el-select>
      <small>{{ t('wave.languageHint') }}</small>
    </div>
    <div v-else-if="mode === 'draftPolicy'" class="form-grid">
      <p class="full-line muted">{{ t('wave.draftPolicyHint') }}</p>
      <label>{{ t('notice.publishMode') }}<SysDict v-model="policy.publishMode" code="notice_publish_mode" mode="select" :disabled="!writable || busy" /></label>
      <label>{{ t('notice.receiptMode') }}<SysDict v-model="policy.receiptMode" code="receipt_mode" mode="select" :disabled="!writable || busy" /></label>
      <label>{{ t('wave.noticeMode') }}
        <el-select v-model="policy.contentFormat" :disabled="!writable || busy">
          <el-option value="HTML" :label="t('wave.html')" />
          <el-option value="PLAIN" :label="t('wave.plain')" />
        </el-select>
      </label>
    </div>
    <div v-else class="form-grid">
      <p v-if="locked">{{ t('wave.explicit') }}</p>
      <label>{{ t('wave.days') }}<el-input v-model="days" :disabled="!writable || busy" /></label>
      <label>{{ t('wave.channel') }}
        <el-select v-model="channel" :disabled="!writable || busy">
          <el-option v-for="item in ['IN_APP','EMAIL','BOTH']" :key="item" :value="item" :label="t('wave.'+item)" />
        </el-select>
      </label>
    </div>
    <template #footer>
      <el-button :icon="Close" @click="close">{{ t('common.close') }}</el-button>
      <el-button :icon="Check" v-if="writable" type="primary" :loading="busy" @click="save">{{ t('common.save') }}</el-button>
    </template>
  </PageDialog>
</template>
