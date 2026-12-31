<script setup lang="ts">
import { Button as TButton, FormItem as TFormItem, Upload as TUpload, MessagePlugin } from 'tdesign-vue-next'
import { computed, ref } from 'vue'
import { Edit1Icon as EditPen, MinusCircleIcon as Remove, UploadIcon as Upload } from 'tdesign-icons-vue-next'
import type { FileObject } from '../../../types/v1.generated'
import { displayError, request } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
import { validId } from '../model/formModel'
import SignatureInput from './SignatureInput.vue'

const props=defineProps<{taskId:string; required:boolean; disabled:boolean}>()
const files=ref<{id:string; name:string}[]>([])
const signature=ref<InstanceType<typeof SignatureInput>>()
const visible=ref(false)
const signed=ref(false)
const busy=ref(false)
let signatureId:string | undefined
function inkChanged(value:boolean) {
  signed.value=value
  signatureId=undefined
}
async function upload(file:File) {
  const body=new FormData()
  body.append('file',file)
  const item=await request<FileObject>('/oa/tasks/'+props.taskId+'/evidence',{method:'POST',body})
  if (!validId(item.id)) throw new Error(t('error.OA_ATTACHMENT_INVALID'))
  return item.id
}
async function attach([file]:File[]) {
  if (props.disabled || busy.value || !file || files.value.length>=20) return
  busy.value=true
  try {
    const id=await upload(file)
    if (!files.value.some(item=>item.id===id)) files.value.push({id,name:file.name})
  } catch(e) { MessagePlugin.error(displayError(e as Error)) }
  finally { busy.value=false }
}
async function prepare() {
  if (props.disabled || busy.value) return
  busy.value=true
  try {
    if (signed.value && !signatureId) {
      const file=await signature.value?.file()
      if (!file) throw new Error(t('error.OA_SIGNATURE_REQUIRED'))
      signatureId=await upload(file)
    }
    if (props.required && !signatureId) throw new Error(t('error.OA_SIGNATURE_REQUIRED'))
    return { attachmentIds:files.value.map(item=>item.id), signatureFileId:signatureId }
  } catch(e) { MessagePlugin.error(displayError(e as Error)) }
  finally { busy.value=false }
}
defineExpose({prepare,busy,signed,dirty:computed(()=>signed.value || files.value.length>0)})
</script>
<template>
  <t-form-item :label="t('oa.evidence')">
    <t-upload :auto-upload="false" theme="custom" :disabled="disabled || busy || files.length>=20" :files="[]" @select-change="attach">
      <t-button theme="default" variant="outline" :loading="busy" :disabled="disabled || busy || files.length>=20"><template #icon><Upload /></template>
        {{ t('common.upload') }} ({{ files.length }}/20)
      </t-button>
    </t-upload>
    <div v-for="(file,index) in files" :key="file.id" class="file mt-2 flex min-w-0 basis-full items-center justify-between gap-2">
      <span>{{ file.name }}</span>
      <t-button theme="danger" variant="text" :disabled="disabled || busy" @click="files.splice(index,1)"><template #icon><Remove /></template>{{ t('common.remove') }}</t-button>
    </div>
  </t-form-item>
  <t-form-item :label="t('oa.signature')" :required-mark="required">
    <SignatureInput v-if="required || visible" ref="signature" :disabled="disabled || busy" @change="inkChanged" />
    <t-button theme="default" variant="outline" v-else :disabled="disabled || busy" @click="visible=true"><template #icon><EditPen /></template>{{ t('oa.addSignature') }}</t-button>
  </t-form-item>
</template>
<style scoped>
.file span { overflow-wrap:anywhere; line-height:1.5 }
</style>
