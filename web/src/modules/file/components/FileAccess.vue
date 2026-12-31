<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { DownloadIcon as Download, BrowseIcon as View } from 'tdesign-icons-vue-next'
import { ref } from 'vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request, saveBlob } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
import FilePreviewDialog from './FilePreviewDialog.vue'

const props = defineProps<{ path:string; name:string; canPreview?:boolean }>()
const {busy,perform} = useRecordAction()
const preview = ref(false)
const load = () => request<Blob>(props.path + '/preview',{blob:true})
function download() {
  void perform(async () => {
    saveBlob(await request<Blob>(props.path + '/download',{blob:true}),props.name)
  })
}
</script>
<template>
  <slot :preview="() => preview = true" :download="download" :busy="busy">
    <t-button theme="default" variant="text" v-if="canPreview" :disabled="busy" @click="preview=true"><template #icon><View /></template>{{ t('common.preview') }}</t-button>
    <t-button theme="primary" variant="text" :disabled="busy" :title="canPreview ? name : t('wave.downloadInstead')" @click="download"><template #icon><Download /></template>
      {{ t('common.download') }}
    </t-button>
  </slot>
  <FilePreviewDialog v-if="preview" v-model="preview" :name="name" :load="load" :download="download" />
</template>
