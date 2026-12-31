<script setup lang="ts">
import { ImageViewer as TImageViewer, Alert as TAlert, Button as TButton, Image as TImage } from 'tdesign-vue-next'
import { CloseIcon as Close, DownloadIcon as Download } from 'tdesign-icons-vue-next'
import { t } from '../../configuration/composables/localeStore'
import { PageDialog } from '../../../components/PageOverlays'
/** 组件 --> 展示由业务接口授权返回的预览内容，并在窗口关闭时释放数据。 */
import { onDeactivated, ref, shallowRef, watch } from 'vue'
import { useObjectUrl } from '@vueuse/core'
import { displayError } from '../../../utils/apiClient'
import { previewType } from '../api/filePreview'

const props = defineProps<{ load: () => Promise<Blob>; name: string; mediaTypes?: readonly string[]; download?: () => void }>()
const open = defineModel<boolean>({ required: true })
const file = shallowRef<Blob>()
const address = useObjectUrl(file)
const kind = ref<'image' | 'pdf' | 'text'>()
const content = ref('')
const pending = ref(false)
const error = ref('')

watch([open, () => props.name, () => props.mediaTypes], async ([ready], _, onCleanup) => {
  let cancelled = false
  onCleanup(() => { cancelled = true })
  file.value = undefined
  content.value = ''
  kind.value = undefined
  error.value = ''
  pending.value = ready
  if (!ready) return
  try {
    const blob = await props.load()
    const format = previewType(blob, props.mediaTypes)
    if (format === 'pdf' && await blob.slice(0, 5).text() !== '%PDF-') throw new Error(t('files.notPdf'))
    if (format === 'text') {
      const text = new TextDecoder('utf-8',{fatal:true}).decode(await blob.arrayBuffer())
      if (cancelled) return
      content.value = text
      kind.value = format
      return
    }
    if (cancelled) return
    kind.value = format
    file.value = blob
  } catch (problem) { if (!cancelled) error.value = problem instanceof TypeError ? t('files.unsupportedPreview') : displayError(problem as Error) }
  finally { if (!cancelled) pending.value = false }
}, { immediate: true })
onDeactivated(() => {
  file.value = undefined
  open.value = false
})
</script>

<template>
  <PageDialog class="file-preview-dialog" v-model="open" :title="name" width="min(1000px, 95vw)" destroy-on-close>
    <p v-if="pending" role="status">{{ t('files.loadingPreview') }}</p>
    <Transition name="form-feedback">
      <t-alert v-if="error" :message="error" theme="error" />
    </Transition>
    <pre v-if="kind==='text'" class="plain-preview">{{ content }}</pre>
    <t-image-viewer v-if="address && kind === 'image'" :images="[address]" :title="name">
      <template #trigger="{ open: preview }">
        <t-image class="image-preview cursor-zoom-in" :src="address" :alt="name" fit="contain" tabindex="0" role="button"
          :aria-label="t('common.preview') + ' · ' + name" @click="preview()" @keydown.enter.prevent="preview()" @keydown.space.prevent="preview()" />
      </template>
    </t-image-viewer>
    <!-- 文件接口验证原始格式。浏览器原生 PDF 阅读器需要可导航的 PDF 对象 URL。 -->
    <iframe v-if="address && kind === 'pdf'" class="pdf-preview" :src="address" :title="name" referrerpolicy="no-referrer" />
    <template #footer>
      <t-button theme="default" variant="outline" v-if="error && download" @click="download"><template #icon><Download /></template>{{ t('common.download') }}</t-button>
      <t-button theme="default" variant="outline" @click="open = false"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>

<style scoped>
:global(.t-dialog.file-preview-dialog:has(.plain-preview, .image-preview, .pdf-preview)) {
  height: min(84dvh, 860px);
}
:global(.page-dialog.file-preview-dialog:has(.plain-preview, .image-preview, .pdf-preview) > .t-dialog__body) {
  display: flex; flex-direction: column; overflow: hidden;
}
.plain-preview, .image-preview, .pdf-preview { flex:1 1 auto; min-height:0; inline-size:100% }
.plain-preview { white-space:pre-wrap; overflow-wrap:anywhere; margin:0; overflow:auto; overscroll-behavior:contain }
.image-preview { display:block; height:100% }
.pdf-preview { border:0 }
</style>
