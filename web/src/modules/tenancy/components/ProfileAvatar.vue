<script setup lang="ts">
import { PageDialog } from '../../../components/PageOverlays'
import { Button as TButton, MessagePlugin } from 'tdesign-vue-next'
import { CloseIcon as Close, DeleteIcon as Delete, UploadIcon as Upload, ZoomInIcon, ZoomOutIcon } from 'tdesign-icons-vue-next'
import { onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import Cropper from 'cropperjs'
import AccountAvatar from '../../../components/AccountAvatar.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { AvatarResult } from '../../../types/v1.generated'
import { request } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'

defineOptions({ inheritAttrs: false })
const props = defineProps<{ userId?:string; name:string; url?:string; disabled:boolean }>()
const emit = defineEmits<{ saved:[url:string] }>()
const file = ref<HTMLInputElement>()
const image = ref('')
const container = ref<HTMLElement>()
const cropper = shallowRef<Cropper>()
const ready = ref(false)
const { busy, perform } = useRecordAction()
function close() {
  ready.value = false
  cropper.value?.destroy()
  cropper.value = undefined
  if (image.value) URL.revokeObjectURL(image.value)
  image.value = ''
}
onBeforeUnmount(close)
function choose() {
  const selected = file.value?.files?.[0]
  if (!selected) return
  file.value!.value = ''
  if (!['image/jpeg','image/png','image/webp'].includes(selected.type) || !selected.size || selected.size > 2 * 1024 ** 2) {
    return MessagePlugin.error(t('profile.avatarHint'))
  }
  close()
  image.value = URL.createObjectURL(selected)
}

// Cropper.js 负责图片适配、手势和裁剪。视口固定为方形，头像按圆形预览。
watch([container,image], async ([root,src]) => {
  if (!root || !src) return
  try {
    const source = new Image()
    source.src = src
    const instance = new Cropper(source, { container:root, template:
      '<cropper-canvas><cropper-image initial-fit="cover" min-fit="cover" max-inset="0" scalable translatable></cropper-image>' +
      '<cropper-handle action="move" plain></cropper-handle></cropper-canvas>' })
    cropper.value = instance
    await instance.getCropperImage()!.$ready()
    if (cropper.value === instance) ready.value = true
  } catch {
    if (image.value !== src) return
    close()
    MessagePlugin.error(t('profile.avatarHint'))
  }
}, {flush:'post'})
function zoom(amount:number) {
  cropper.value?.getCropperImage()?.$zoom(amount)
}
const path = props.userId ? '/users/' + props.userId + '/avatar' : '/account/avatar'
function clearAvatar() {
  void perform(async () => {
    await request(path,{method:'DELETE'})
    emit('saved','')
    MessagePlugin.success(t('profile.avatarCleared'))
  },t('profile.confirmClear',{name:props.name}))
}
function upload() {
  const canvas = cropper.value?.getCropperCanvas()
  if (!ready.value || !canvas || props.disabled) return
  void perform(async () => {
    const preview = await canvas.$toCanvas({ width:384, height:384 })
    const cropped = await new Promise<Blob|null>(resolve => preview.toBlob(resolve,'image/png'))
    if (!cropped) throw new Error(t('client.uploadFailed'))
    const body = new FormData()
    body.append('file', cropped, 'avatar.png')
    const { avatarUrl } = await request<AvatarResult>(path, { method:'POST', body })
    if (!avatarUrl) throw new Error(t('client.uploadFailed'))
    emit('saved',avatarUrl)
    close()
    MessagePlugin.success(t('profile.avatarSaved'))
  })
}
</script>
<template>
  <div class="photo" v-bind="$attrs">
    <AccountAvatar :name="name" :url="url" unified />
    <input ref="file" type="file" :disabled="disabled || busy" hidden accept="image/png,image/jpeg,image/webp" @change="choose" />
    <t-button :disabled="disabled || busy" @click="file?.click()" variant="outline" theme="default"><template #icon><component :is="Upload" /></template>{{ t(url ? 'profile.replace' : 'profile.upload') }}</t-button>
    <t-button :disabled="!url || disabled || busy" @click="clearAvatar" variant="outline" theme="default"><template #icon><component :is="Delete" /></template>{{ t('profile.clear') }}</t-button>
    <small>{{ t('profile.avatarHint') }}</small>
  </div>
  <PageDialog v-if="image" :model-value="true" :title="t('profile.crop')" width="min(452px,94vw)"
    :show-close="!busy" :close-on-click-modal="!busy" :close-on-press-escape="!busy" @close="!busy && close()">
    <div ref="container" class="avatar-crop" role="group" :aria-label="t('common.preview')" />
    <div class="mt-4 flex flex-wrap justify-center gap-2">
      <t-button theme="default" variant="outline" :disabled="!ready || busy" @click="zoom(-0.1)">
        <template #icon><ZoomOutIcon /></template>{{ t('printing.zoomOut') }}
      </t-button>
      <t-button theme="default" variant="outline" :disabled="!ready || busy" @click="zoom(0.1)">
        <template #icon><ZoomInIcon /></template>{{ t('printing.zoomIn') }}
      </t-button>
    </div>
    <template #footer>
      <t-button :disabled="busy" @click="close" variant="outline" theme="default"><template #icon><component :is="Close" /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :loading="busy" :disabled="!ready || disabled" @click="upload"><template #icon><component :is="Upload" /></template>{{ t('profile.upload') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.photo { display:flex; align-items:center; gap:12px; flex-wrap:wrap }
.photo .avatar { display:grid; place-items:center; width:64px; height:64px; border-radius:50%; background:var(--tint); font-size:24px }
small { color:var(--muted) }
.avatar-crop { width:min(216px,100%); aspect-ratio:1; margin:auto; border-radius:50%; background:var(--tint); overflow:clip }
.avatar-crop :deep(cropper-canvas) { width:100%; height:100%; touch-action:none }
</style>
