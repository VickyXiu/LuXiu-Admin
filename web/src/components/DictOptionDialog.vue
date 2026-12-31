<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { Alert as TAlert, Button as TButton, Form as TForm, FormItem as TFormItem, Input as TInput, InputNumber as TInputNumber } from 'tdesign-vue-next'
import { CheckIcon, CloseIcon, RefreshIcon } from 'tdesign-icons-vue-next'
import { vNativeField } from './nativeField'
import { useUnsavedForm } from '../hooks/useUnsavedForm'
import { writable } from '../modules/organization/model/resources'
import { initialChoice, initialStatus, useSessionStore } from '../modules/tenancy/composables/sessionStore'
import { t } from '../modules/configuration/composables/messageStore'
import type { DictItem, DictType, ItemInput } from '../types/v1.generated'
import { displayError, request } from '../utils/apiClient'
import BinaryChoice from './BinaryChoice.vue'
import { PageDialog } from './PageOverlays'
import SysDict from './SysDict.vue'

const props = defineProps<{ dictionary: DictType; numeric: boolean }>()
const emit = defineEmits<{ close: []; saved: [value: string] }>()
const session = useSessionStore()
const epoch = session.epoch
const ownerScope = session.isSystem ? 'SYSTEM' : 'TENANT'
const draft = reactive({
  label: '', value: '', orderNo: undefined as number | undefined,
  status: initialStatus(session.dicts.common_status),
  isDefault: initialChoice(session.dicts.yes_no, true, false),
})
const original = JSON.stringify(draft)
const pending = ref(false)
const submitted = ref(false)
const saved = ref<string>()
const issue = ref('')
const canClose = useUnsavedForm(() => saved.value === undefined && JSON.stringify(draft) !== original, () => pending.value)
async function close() { if (await canClose()) emit('close') }
const invalidNumber = computed(() => props.numeric && !!draft.value.trim() && !Number.isFinite(Number(draft.value)))
function required(missing: boolean) { return submitted.value && missing ? t('form.requiredLabel') : '' }
function feedback(tips: string) { return { tips, status: tips ? 'error' as const : undefined } }
async function save() {
  if (pending.value || session.epoch !== epoch || !writable(session,'dict-items',undefined,props.dictionary)) return
  submitted.value = true
  const { orderNo, status, isDefault } = draft
  const label = draft.label.trim(), value = draft.value.trim()
  if (!label || !value || invalidNumber.value || orderNo == null || status == null || isDefault == null) return
  pending.value = true
  issue.value = ''
  try {
    // 写入成功后重试只刷新字典，避免重复创建。
    if (saved.value === undefined) {
      const body: ItemInput = { dictTypeId:props.dictionary.id, ownerScope, label, value, orderNo, status, isDefault }
      const item = await request<DictItem>('/dict-items', { method:'POST', body })
      if (session.epoch !== epoch) return
      saved.value = item.value ?? value
    }
    await session.reloadDictionaries()
    if (session.epoch === epoch) emit('saved', saved.value)
  } catch (error) {
    issue.value = saved.value === undefined ? displayError(error as Error) : t('dictionary.refreshFailed')
  } finally { pending.value = false }
}
</script>
<template>
  <PageDialog :model-value="true" append-to-body align-center class="dict-option-dialog"
    :before-close="close" :title="t('dictionary.addOption')" width="min(480px, 94vw)">
    <div class="mb-4 rounded-lg bg-subtle px-3 py-2 [overflow-wrap:anywhere]"><strong>{{ dictionary.name }}</strong></div>
    <t-form label-align="top" :data="draft" :disabled="pending || saved !== undefined" @submit="save">
      <t-form-item required-mark :label="t('space.label')" v-bind="feedback(required(!draft.label.trim()))">
        <t-input v-native-field v-model="draft.label" :maxlength="128" :aria-label="t('space.label')" clearable />
      </t-form-item>
      <t-form-item required-mark :label="t('dictionary.stored')"
        v-bind="feedback(submitted && invalidNumber ? t('dictionary.numericValue') : required(!draft.value.trim()))">
        <t-input v-native-field v-model="draft.value" :maxlength="128" :aria-label="t('dictionary.stored')" clearable />
      </t-form-item>
      <div class="grid grid-cols-1 gap-x-3 sm:grid-cols-2">
        <t-form-item :label="t('space.ownerScope')" required-mark>
          <t-input v-native-field readonly :model-value="t('space.'+ownerScope)" :aria-label="t('space.ownerScope')" />
        </t-form-item>
        <t-form-item required-mark :label="t('common.sortOrder')" v-bind="feedback(required(draft.orderNo == null))">
          <t-input-number v-native-field v-model="draft.orderNo" :min="0" :decimal-places="0" class="w-full" :aria-label="t('common.sortOrder')" />
        </t-form-item>
      </div>
      <t-form-item required-mark :label="t('common.status')" v-bind="feedback(required(draft.status == null))">
        <SysDict v-model="draft.status" code="common_status" mode="radio" numeric :aria-label="t('common.status')" />
      </t-form-item>
      <t-form-item required-mark :label="t('dictionary.isDefault')" v-bind="feedback(required(draft.isDefault == null))">
        <BinaryChoice v-model="draft.isDefault" code="yes_no" :aria-label="t('dictionary.isDefault')" />
      </t-form-item>
      <Transition name="form-feedback"><t-alert v-if="issue" theme="error">{{ issue }}</t-alert></Transition>
    </t-form>
    <template #footer>
      <t-button variant="outline" theme="default" :disabled="pending" @click="close"><template #icon><CloseIcon /></template>{{ t(saved === undefined ? 'common.cancel' : 'common.close') }}</t-button>
      <t-button theme="primary" :loading="pending" @click="save">
        <template #icon><component :is="saved === undefined ? CheckIcon : RefreshIcon" /></template>
        {{ t(saved === undefined ? 'common.save' : 'common.retry') }}
      </t-button>
    </template>
  </PageDialog>
</template>
