<script setup lang="ts">
import { computed, ref } from 'vue'
import { ElButton, ElFormItem, ElMessage, ElUpload, type UploadFile } from 'element-plus'
import { EditPen, Remove, Upload } from '@element-plus/icons-vue'
import type { FileObject } from '../../types/v1.generated'
import { displayError, request } from '../../utils/apiClient'
import { t } from '../localization/messages'
import { validId } from './formModel'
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
async function attach(file:UploadFile) {
  if (props.disabled || busy.value || !file.raw || files.value.length>=20) return
  busy.value=true
  try {
    const id=await upload(file.raw)
    if (!files.value.some(item=>item.id===id)) files.value.push({id,name:file.name})
  } catch(e) { ElMessage.error(displayError(e as Error)) }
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
  } catch(e) { ElMessage.error(displayError(e as Error)) }
  finally { busy.value=false }
}
defineExpose({prepare,busy,signed,dirty:computed(()=>signed.value || files.value.length>0)})
</script>
<template>
  <el-form-item :label="t('oa.evidence')">
    <el-upload :auto-upload="false" :show-file-list="false" :disabled="disabled || busy || files.length>=20" :on-change="attach">
      <el-button :icon="Upload" :loading="busy" :disabled="disabled || busy || files.length>=20">
        {{ t('common.upload') }} ({{ files.length }}/20)
      </el-button>
    </el-upload>
    <div v-for="(file,index) in files" :key="file.id" class="file">
      <span>{{ file.name }}</span>
      <el-button link type="danger" :icon="Remove" :disabled="disabled || busy" @click="files.splice(index,1)">{{ t('common.remove') }}</el-button>
    </div>
  </el-form-item>
  <el-form-item :label="t('oa.signature')" :required="required">
    <SignatureInput v-if="required || visible" ref="signature" :disabled="disabled || busy" @change="inkChanged" />
    <el-button v-else :icon="EditPen" :disabled="disabled || busy" @click="visible=true">{{ t('oa.addSignature') }}</el-button>
  </el-form-item>
</template>
<style scoped>
.file { display:flex; flex:0 0 100%; min-width:0; justify-content:space-between; align-items:center; gap:8px; margin-top:6px }
.file span { overflow-wrap:anywhere; line-height:1.5 }
</style>
