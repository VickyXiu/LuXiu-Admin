<script setup lang="ts">
import { computed, ref, shallowRef } from 'vue'
import { ElCollapseTransition, ElAlert, ElButton, ElCheckbox, ElForm, ElFormItem, ElInput, ElMessage, ElUpload, type UploadFile } from 'element-plus'
import { Check, Close, FolderOpened } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import SysDict from '../../components/SysDict.vue'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import { displayError, request } from '../../utils/apiClient'
import type { OaCloneInput, OaDefinition, OaDefinitionInput } from '../../types/v1.generated'
import { initialStatus, useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { validCode } from './flow'
import { readDefinition } from './transfer'

const props=defineProps<{source?:OaDefinition}>()
const emit=defineEmits<{close:[]; saved:[]}>()
const session=useSessionStore()
const file=shallowRef<OaDefinitionInput>()
const pending=ref(false)
const failure=ref('')
const code=ref('')
const name=ref('')
const originalStatus=initialStatus(session.dicts.common_status)
const status=ref<number|undefined>(props.source?originalStatus:undefined)
const detach=ref(false)
const submitted=ref(false)
const error=computed(()=>!validCode(code.value) || code.value===(props.source?.code ?? file.value?.code) ? t('oa.uniqueCode') : '')
const canClose=useUnsavedForm(()=>!!(file.value || code.value || name.value || (props.source && status.value!==originalStatus)),()=>pending.value)
async function close(){ if(await canClose()) emit('close') }
async function select(item:UploadFile) {
  if (pending.value || props.source) return
  pending.value=true
  file.value=undefined
  failure.value=''
  submitted.value=false
  try {
    if(!item.raw || item.raw.size>4*1024*1024) throw new Error(t('error.OA_TRANSFER_INVALID'))
    file.value=readDefinition(await item.raw.text())
    code.value=''
    name.value=file.value.name
    status.value=file.value.status
    detach.value=false
  } catch(e){failure.value=displayError(e as Error)}
  finally{pending.value=false}
}
async function save() {
  if (pending.value || !session.allowed('oa.definition.manage')) return
  submitted.value=true
  failure.value=''
  if(error.value || !name.value.trim() || !status.value || (!props.source && !file.value)) return
  const common={code:code.value,name:name.value.trim(),status:status.value}
  pending.value=true
  try {
    if(props.source) {
      if(!props.source.id || props.source.version==null) throw new Error(t('oa.changed'))
      await request('/oa/definitions/'+props.source.id+'/clone',{method:'POST',body:{...common,version:props.source.version} satisfies OaCloneInput})
    } else {
      const body:OaDefinitionInput={...file.value!,...common}
      if(detach.value) delete body.printTemplateId
      await request('/oa/definitions/import',{method:'POST',body})
    }
    ElMessage.success(t('oa.finishDraft'))
    emit('saved')
  } catch(e){failure.value=displayError(e as Error)}
  finally{pending.value=false}
}
</script>
<template>
  <PageDialog :model-value="true" :title="t(source?'oa.clone':'oa.import')" width="min(500px,95vw)" :before-close="close">
    <el-form label-position="top" :disabled="pending" @submit.prevent="save">
      <el-upload v-if="!source" accept=".json,application/json" :auto-upload="false" :show-file-list="false" :on-change="select">
        <el-button :icon="FolderOpened">{{ t('oa.selectJson') }}</el-button>
      </el-upload>
      <p>{{ t('oa.transferHint') }}</p>
      <el-collapse-transition>
        <div v-if="source || file">
          <strong>{{ source?.name || file?.name }} · {{ source?.code || file?.code }}</strong>
          <el-form-item required :label="t('oa.processCode')" :error="submitted ? error : ''">
            <el-input v-model.trim="code" :aria-label="t('oa.processCode')" maxlength="64" />
          </el-form-item>
          <el-form-item required :label="t('oa.name')" :error="submitted && !name.trim() ? t('form.requiredLabel') : ''">
            <el-input v-model="name" :aria-label="t('oa.name')" maxlength="100" />
          </el-form-item>
          <el-form-item required :label="t('common.status')" :error="submitted && !status ? t('form.requiredLabel') : ''">
            <SysDict v-model="status" mode="radio" code="common_status" numeric />
          </el-form-item>
          <el-checkbox v-if="file?.printTemplateId" v-model="detach">{{ t('oa.detachPrint') }}</el-checkbox>
        </div>
      </el-collapse-transition>
    </el-form>
    <Transition name="form-feedback"><el-alert v-if="failure" type="error" :title="failure" :closable="false" /></Transition>
    <template #footer>
      <el-button :icon="Close" :disabled="pending" @click="close">{{ t('common.cancel') }}</el-button>
      <el-button type="primary" :icon="Check" :loading="pending" :disabled="!file && !source" @click="save">{{ t('form.confirm') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
p { color:var(--el-text-color-secondary); line-height:1.6 }
strong { display:block; margin-bottom:14px; overflow-wrap:anywhere }
.el-checkbox { white-space:normal; height:auto }
</style>
