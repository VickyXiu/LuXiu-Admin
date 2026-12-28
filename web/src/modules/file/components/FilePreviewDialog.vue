<script setup lang="ts">
import { Close, Download } from '@element-plus/icons-vue'
import { t } from '../../localization/locale'
import { PageDialog as ElDialog } from '../../../components/PageOverlays'
import { ElAlert, ElButton, ElImage } from 'element-plus'
/** 组件 --> 展示由业务接口授权返回的预览内容，并在窗口关闭时释放数据。 */
import { onDeactivated, ref, shallowRef, watch } from 'vue'
import { useObjectUrl } from '@vueuse/core'
import { displayError } from '../../../utils/apiClient'
import { previewType } from '../filePreview'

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
  <el-dialog v-model="open" append-to-body :title="name" width="min(1000px, 95vw)" destroy-on-close>
    <p v-if="pending" role="status">{{ t('files.loadingPreview') }}</p>
    <Transition name="form-feedback">
      <el-alert v-if="error" :title="error" type="error" show-icon :closable="false" />
    </Transition>
    <pre v-if="kind==='text'" class="plain-preview">{{ content }}</pre>
    <el-image v-if="address && kind === 'image'" class="image-preview" :src="address" :alt="name"
      :preview-src-list="[address]" preview-teleported fit="contain" />
    <!-- 文件接口验证原始格式。浏览器原生 PDF 阅读器需要可导航的 PDF 对象 URL。 -->
    <iframe v-if="address && kind === 'pdf'" class="pdf-preview" :src="address" :title="name" referrerpolicy="no-referrer" />
    <template #footer>
      <el-button :icon="Download" v-if="error && download" @click="download">{{ t('common.download') }}</el-button>
      <el-button :icon="Close" @click="open = false">{{ t('common.close') }}</el-button></template>
  </el-dialog>
</template>

<style scoped>
.plain-preview { white-space:pre-wrap; overflow-wrap:anywhere; max-height:65vh; overflow:auto }
.image-preview { display: block; inline-size: 100%; block-size: min(65dvh, 720px); }
.pdf-preview { inline-size: 100%; block-size: 65vh; border: 0; }
</style>
