<script setup lang="ts">
import { Download, View } from '@element-plus/icons-vue'
import { ref } from 'vue'
import { ElButton } from 'element-plus'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request, saveBlob } from '../../../utils/apiClient'
import { t } from '../../localization/messages'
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
    <el-button :icon="View" v-if="canPreview" link :disabled="busy" @click="preview=true">{{ t('common.preview') }}</el-button>
    <el-button :icon="Download" link type="primary" :disabled="busy" :title="canPreview ? name : t('wave.downloadInstead')" @click="download">
      {{ t('common.download') }}
    </el-button>
  </slot>
  <FilePreviewDialog v-if="preview" v-model="preview" :name="name" :load="load" :download="download" />
</template>
