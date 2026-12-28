<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { ElAlert, ElButton, ElForm, ElFormItem, ElInput, ElInputNumber } from 'element-plus'
import { Check, Close, Refresh } from '@element-plus/icons-vue'
import { useUnsavedForm } from '../hooks/useUnsavedForm'
import { writable } from '../modules/directory/resources'
import { initialChoice, initialStatus, useSessionStore } from '../modules/identity/stores/sessionStore'
import { t } from '../modules/localization/messages'
import type { DictItem, DictType, ItemInput } from '../types/v1.generated'
import { displayError, request } from '../utils/apiClient'
import BinaryChoice from './BinaryChoice.vue'
import { PageDialog } from './PageOverlays'
import SysDict from './SysDict.vue'

const props = defineProps<{ dictionary: DictType; numeric: boolean }>()
const emit = defineEmits<{ close: []; saved: [value: string] }>()
const session = useSessionStore()
const epoch = session.epoch
const ownerScope = session.tenant?.isPlatform ? 'SYSTEM' : 'TENANT'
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
    <div class="dict-context"><strong>{{ dictionary.name }}</strong><code>{{ dictionary.code }}</code></div>
    <el-form label-position="top" :disabled="pending || saved !== undefined" @submit.prevent.stop="save">
      <el-form-item required :label="t('space.label')" :error="required(!draft.label.trim())">
        <el-input v-model="draft.label" :maxlength="128" :aria-label="t('space.label')" clearable />
      </el-form-item>
      <el-form-item required :label="t('dictionary.stored')"
        :error="submitted && invalidNumber ? t('dictionary.numericValue') : required(!draft.value.trim())">
        <el-input v-model="draft.value" :maxlength="128" :aria-label="t('dictionary.stored')" clearable />
      </el-form-item>
      <div class="dict-pair">
        <el-form-item :label="t('space.ownerScope')" required>
          <el-input readonly :model-value="t('space.'+ownerScope)" :aria-label="t('space.ownerScope')" />
        </el-form-item>
        <el-form-item required :label="t('common.sortOrder')" :error="required(draft.orderNo == null)">
          <el-input-number v-model="draft.orderNo" :min="0" :precision="0" :aria-label="t('common.sortOrder')" />
        </el-form-item>
      </div>
      <el-form-item required :label="t('common.status')" :error="required(draft.status == null)">
        <SysDict v-model="draft.status" code="common_status" mode="radio" numeric :aria-label="t('common.status')" />
      </el-form-item>
      <el-form-item required :label="t('dictionary.isDefault')" :error="required(draft.isDefault == null)">
        <BinaryChoice v-model="draft.isDefault" code="yes_no" :aria-label="t('dictionary.isDefault')" />
      </el-form-item>
      <Transition name="form-feedback"><el-alert v-if="issue" :title="issue" type="error" :closable="false" /></Transition>
    </el-form>
    <template #footer>
      <el-button :icon="Close" :disabled="pending" @click="close">{{ t(saved === undefined ? 'common.cancel' : 'common.close') }}</el-button>
      <el-button type="primary" :icon="saved === undefined ? Check : Refresh" :loading="pending" @click="save">
        {{ t(saved === undefined ? 'common.save' : 'common.retry') }}
      </el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.dict-context { display:flex; flex-wrap:wrap; align-items:center; gap:4px 8px; padding:10px 12px; margin-bottom:14px;
  border-radius:8px; background:var(--el-fill-color-light); overflow-wrap:anywhere }
.dict-context code { color:var(--el-text-color-secondary); font-size:13px }
.dict-pair { display:grid; grid-template-columns:minmax(0, 1fr) minmax(148px, 1fr); gap:12px }
.dict-pair .el-input-number { width:100%; min-width:0 }
</style>
