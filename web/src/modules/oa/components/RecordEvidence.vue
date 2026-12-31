<script setup lang="ts">
import { Button as TButton, Image as TImage, ImageViewer as TImageViewer, MessagePlugin } from 'tdesign-vue-next'
import { shallowRef, ref } from 'vue'
import { useObjectUrl } from '@vueuse/core'
import { DownloadIcon as Download, BrowseIcon as View } from 'tdesign-icons-vue-next'
import type { OaRecord } from '../../../types/v1.generated'
import { displayError, request, saveBlob } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'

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
  } catch(e) { MessagePlugin.error(displayError(e as Error)) }
  finally { busy.value='' }
}
</script>
<template>
  <div class="mt-2 flex min-w-0 flex-wrap items-center gap-2">
    <t-button theme="primary" variant="text" v-for="(id,i) in record.attachmentIds" :key="id"
      :loading="busy===id" :disabled="!!busy" @click="get(id)"><template #icon><Download /></template>{{ t('notice.attachments') }} {{ i+1 }}</t-button>
    <t-button theme="primary" variant="text" v-if="record.signatureFileId && !src" :loading="busy===record.signatureFileId"
      :disabled="!!busy" @click="get(record.signatureFileId,true)"><template #icon><View /></template>{{ t('oa.signature') }}</t-button>
    <template v-if="src">
      <t-image :src="src" :alt="t('oa.signature')" fit="contain" class="h-16 w-36 max-w-full rounded-md bg-white" />
      <t-image-viewer :images="[src]" :title="t('oa.signature')">
        <template #trigger="{open}">
          <t-button theme="primary" variant="text" @click="open()"><template #icon><View /></template>{{ t('oa.signature') }}</t-button>
        </template>
      </t-image-viewer>
    </template>
  </div>
</template>
