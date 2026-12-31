<script setup lang="ts">
import { Alert as TAlert, Button as TButton, Checkbox as TCheckbox, Form as TForm, FormItem as TFormItem, Input as TInput, Upload as TUpload, MessagePlugin } from 'tdesign-vue-next'
import { fieldFeedback } from '../model/formModel'
import { vNativeField } from '../../../components/nativeField'
import { computed, ref, shallowRef } from 'vue'
import { CheckIcon as Check, CloseIcon as Close, FolderOpenIcon as FolderOpened } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import SysDict from '../../../components/SysDict.vue'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { displayError, request } from '../../../utils/apiClient'
import type { OaCloneInput, OaDefinition, OaDefinitionInput } from '../../../types/v1.generated'
import { initialStatus, useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { validCode } from '../model/flow'
import { readDefinition } from '../model/transfer'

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
async function select([item]:File[]) {
  if (pending.value || props.source) return
  pending.value=true
  file.value=undefined
  failure.value=''
  submitted.value=false
  try {
    if(!item || item.size>4*1024*1024) throw new Error(t('error.OA_TRANSFER_INVALID'))
    file.value=readDefinition(await item.text())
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
    MessagePlugin.success(t('oa.finishDraft'))
    emit('saved')
  } catch(e){failure.value=displayError(e as Error)}
  finally{pending.value=false}
}
</script>
<template>
  <PageDialog :model-value="true" :title="t(source?'oa.clone':'oa.import')" width="min(500px,95vw)" :before-close="close">
    <t-form label-align="top" :disabled="pending" @submit="save">
      <t-upload v-if="!source" accept=".json,application/json" :auto-upload="false" theme="custom" :files="[]" :disabled="pending" @select-change="select">
        <t-button theme="default" variant="outline"><template #icon><FolderOpened /></template>{{ t('oa.selectJson') }}</t-button>
      </t-upload>
      <p>{{ t('oa.transferHint') }}</p>
      <Transition name="form-feedback">
        <div v-if="source || file">
          <strong>{{ source?.name || file?.name }} · {{ source?.code || file?.code }}</strong>
          <t-form-item required-mark :label="t('oa.processCode')" v-bind="fieldFeedback(submitted ? error : '')">
            <t-input v-native-field v-model.trim="code" :aria-label="t('oa.processCode')" :maxlength="64" />
          </t-form-item>
          <t-form-item required-mark :label="t('oa.name')" v-bind="fieldFeedback(submitted && !name.trim() ? t('form.requiredLabel') : '')">
            <t-input v-native-field v-model="name" :aria-label="t('oa.name')" :maxlength="100" />
          </t-form-item>
          <t-form-item required-mark :label="t('common.status')" v-bind="fieldFeedback(submitted && !status ? t('form.requiredLabel') : '')">
            <SysDict :disabled="pending" v-model="status" mode="radio" code="common_status" numeric />
          </t-form-item>
          <t-checkbox v-if="file?.printTemplateId" v-model="detach">{{ t('oa.detachPrint') }}</t-checkbox>
        </div>
      </Transition>
    </t-form>
    <Transition name="form-feedback"><t-alert v-if="failure" theme="error" :title="failure" /></Transition>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="pending" @click="close"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :loading="pending" :disabled="!file && !source" @click="save"><template #icon><Check /></template>{{ t('form.confirm') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
p { color:var(--td-text-color-secondary); line-height:1.6 }
strong { display:block; margin-bottom:16px; overflow-wrap:anywhere }
.t-checkbox { white-space:normal; height:auto }
</style>
