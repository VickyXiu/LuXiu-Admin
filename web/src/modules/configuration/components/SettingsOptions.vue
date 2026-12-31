<script setup lang="ts">
import { Button as TButton, Input as TInput, Option as TOption, MessagePlugin } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { NotificationIcon as Bell, CheckIcon as Check, CloseIcon as Close, BuildingIcon as OfficeBuilding, SettingIcon as Setting } from 'tdesign-icons-vue-next'
import { computed, ref } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import { usePageGuard } from '../../../hooks/workspaceState'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { useRequestError } from '../../../hooks/useRequestError'
import { request } from '../../../utils/apiClient'
import SysDict from '../../../components/SysDict.vue'
import type { LanguageSet, ReminderSettings, NoticeDefaults, NoticeDefaultsInput } from '../../../types/v1.generated'
import { activeLanguages, refreshLanguageOptions } from '../composables/activeLanguagesStore'
import { t } from '../composables/messageStore'
import { reminderDays } from '../model/settings'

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
      if (!policy.value.publishMode || !policy.value.receiptMode || !policy.value.contentFormat) return MessagePlugin.warning(t('parameters.selectValid'))
      await request('/notices/draft-defaults',{method:'PUT',body:policy.value})
      mode.value = undefined
      emit('saved')
    } else if (mode.value === 'tenantLanguages') {
      await request('/languages/tenant',{ method:'PUT',body:{codes: codes.value} })
      mode.value = undefined
      await refreshLanguageOptions()
    } else {
      const values = reminderDays(days.value)
      if (!values.length || !channel.value) return MessagePlugin.warning(t('parameters.selectValid'))
      await request('/expiry-reminders',{method:'PUT',body:{days:values,channel:channel.value}})
      mode.value = undefined
      emit('saved')
    }
    MessagePlugin.success(t('common.saved'))
  } catch (e) { showError(e) }
  finally { busy.value = false }
}
</script>
<template>
  <t-button theme="default" variant="outline" :disabled="busy" @click="open('reminders')"><template #icon><Bell /></template>{{ t('wave.reminders') }}</t-button>
  <t-button theme="default" variant="outline" v-if="enterprise" :disabled="busy" @click="open('tenantLanguages')"><template #icon><OfficeBuilding /></template>{{ t('wave.tenantLanguages') }}</t-button>
  <t-button theme="default" variant="outline" v-if="enterprise" :disabled="busy" @click="open('draftPolicy')"><template #icon><Setting /></template>{{ t('wave.draftPolicy') }}</t-button>
  <PageDialog v-if="mode" :model-value="true" :title="t('wave.' + mode)" :before-close="close" width="min(520px,94vw)">
    <div v-if="mode === 'tenantLanguages'" class="form-grid">
      <AdaptiveSelect v-model="codes" multiple filterable allow-create :disabled="!writable || busy" :aria-label="t('wave.tenantLanguages')">
        <t-option v-for="item in activeLanguages" :key="item.code" :label="item.name" :value="item.code" />
      </AdaptiveSelect>
      <small>{{ t('wave.languageHint') }}</small>
    </div>
    <div v-else-if="mode === 'draftPolicy'" class="form-grid">
      <p class="full-line muted">{{ t('wave.draftPolicyHint') }}</p>
      <label>{{ t('notice.publishMode') }}<SysDict v-model="policy.publishMode" code="notice_publish_mode" mode="select" :disabled="!writable || busy" /></label>
      <label>{{ t('notice.receiptMode') }}<SysDict v-model="policy.receiptMode" code="receipt_mode" mode="select" :disabled="!writable || busy" /></label>
      <label>{{ t('wave.noticeMode') }}
        <SysDict mode="select" code="notice_content_format" v-model="policy.contentFormat" :disabled="!writable || busy" />
      </label>
    </div>
    <div v-else class="form-grid">
      <p v-if="locked">{{ t('wave.explicit') }}</p>
      <label>{{ t('wave.days') }}<t-input v-native-field v-model="days" :disabled="!writable || busy" /></label>
      <label>{{ t('wave.channel') }}
        <SysDict mode="select" code="expiry_channel" v-model="channel" :disabled="!writable || busy" />
      </label>
    </div>
    <template #footer>
      <t-button theme="default" variant="outline" @click="close"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <t-button theme="primary" v-if="writable" :loading="busy" @click="save"><template #icon><Check /></template>{{ t('common.save') }}</t-button>
    </template>
  </PageDialog>
</template>
