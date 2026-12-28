<script setup lang="ts">
import { shallowRef, ref } from 'vue'
import { useObjectUrl } from '@vueuse/core'
import { ElButton, ElImage, ElMessage } from 'element-plus'
import { Download, View } from '@element-plus/icons-vue'
import type { OaRecord } from '../../types/v1.generated'
import { displayError, request, saveBlob } from '../../utils/apiClient'
import { t } from '../localization/messages'

const props=defineProps<{record:OaRecord; instanceId:string; monitor?:boolean}>()
const busy=ref('')
const image=shallowRef<Blob>()
const src=useObjectUrl(image)
async function get(id:string,signature=false) {
  if (busy.value) return
  busy.value=id
  try {
    let filename=t('oa.evidence')
    const file=await request<Blob>('/oa/instances/'+props.instanceId+'/evidence/'+id,{
      blob:true, query:props.monitor ? {scope:'ALL'} : undefined, onDownloadName:name=>{filename=name},
    })
    if (signature) image.value=file
    else saveBlob(file,filename)
  } catch(e) { ElMessage.error(displayError(e as Error)) }
  finally { busy.value='' }
}
</script>
<template>
  <div class="evidence">
    <el-button v-for="(id,i) in record.attachmentIds" :key="id" :icon="Download" link type="primary"
      :loading="busy===id" :disabled="!!busy" @click="get(id)">{{ t('notice.attachments') }} {{ i+1 }}</el-button>
    <el-button v-if="record.signatureFileId && !src" :icon="View" link type="primary" :loading="busy===record.signatureFileId"
      :disabled="!!busy" @click="get(record.signatureFileId,true)">{{ t('oa.signature') }}</el-button>
    <el-image v-if="src" :src="src" :alt="t('oa.signature')" fit="contain" :preview-src-list="[src]" preview-teleported />
  </div>
</template>
<style scoped>
.evidence { display:flex; gap:6px 10px; flex-wrap:wrap; align-items:center; margin-top:6px }
.evidence .el-button { margin:0 }
.evidence .el-image { width:142px; max-width:100%; height:58px; background:#fff; border-radius:6px }
</style>
