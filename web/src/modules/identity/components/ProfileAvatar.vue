<script setup lang="ts">
import { Close, Delete, Upload } from '@element-plus/icons-vue'
import { onBeforeUnmount, reactive, ref, shallowRef, watchPostEffect } from 'vue'
import { ElButton, ElMessage } from 'element-plus'
import AccountAvatar from '../../../components/AccountAvatar.vue'
import { PageDialog } from '../../../components/PageOverlays'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { AvatarResult } from '../../../types/v1.generated'
import { request } from '../../../utils/apiClient'
import { t } from '../../localization/messages'

defineOptions({ inheritAttrs: false })
const props = defineProps<{ userId?:string; name:string; url?:string; disabled:boolean }>()
const emit = defineEmits<{ saved:[url:string] }>()
const file = ref<HTMLInputElement>()
const image = shallowRef<ImageBitmap>()
const canvas = ref<HTMLCanvasElement>()
const crop = reactive({ zoom:1, x:50, y:50 })
const { busy, perform } = useRecordAction()
let active = true
function close() {
  image.value?.close()
  image.value = undefined
}
onBeforeUnmount(() => { active = false; close() })
function choose() {
  const selected = file.value?.files?.[0]
  if (!selected) return
  file.value!.value = ''
  if (!['image/jpeg','image/png','image/webp'].includes(selected.type) || !selected.size || selected.size > 2 * 1024 ** 2) {
    return ElMessage.error(t('profile.avatarHint'))
  }
  void perform(async () => {
    Object.assign(crop, { zoom:1, x:50, y:50 })
    const bitmap = await createImageBitmap(selected).catch(() => { throw new Error(t('profile.avatarHint')) })
    if (active) image.value = bitmap
    else bitmap.close()
  })
}
watchPostEffect(() => {
  const source = image.value
  const ctx = canvas.value?.getContext('2d')
  if (!source || !ctx) return
  const { width, height } = source
  const side = Math.min(width,height) / crop.zoom
  ctx.clearRect(0,0,384,384)
  ctx.drawImage(source,(width-side)*crop.x/100,(height-side)*crop.y/100,side,side,0,0,384,384)
})
const path = props.userId ? '/users/' + props.userId + '/avatar' : '/account/avatar'
function clearAvatar() {
  void perform(async () => {
    await request(path,{method:'DELETE'})
    emit('saved','')
    ElMessage.success(t('profile.avatarCleared'))
  },t('profile.confirmClear',{name:props.name}))
}
function upload() {
  if (!canvas.value) return
  const preview = canvas.value
  void perform(async () => {
    const cropped = await new Promise<Blob|null>(resolve => preview.toBlob(resolve,'image/png'))
    if (!cropped) throw new Error(t('client.uploadFailed'))
    const body = new FormData()
    body.append('file', cropped, 'avatar.png')
    const { avatarUrl } = await request<AvatarResult>(path, { method:'POST', body })
    if (!avatarUrl) throw new Error(t('client.uploadFailed'))
    emit('saved',avatarUrl)
    close()
    ElMessage.success(t('profile.avatarSaved'))
  })
}
</script>
<template>
  <div class="photo" v-bind="$attrs">
    <AccountAvatar :name="name" :url="url" unified />
    <input ref="file" type="file" :disabled="disabled || busy" hidden accept="image/png,image/jpeg,image/webp" @change="choose" />
    <el-button :icon="Upload" :disabled="disabled || busy" @click="file?.click()">{{ t(url ? 'profile.replace' : 'profile.upload') }}</el-button>
    <el-button :icon="Delete" v-if="url" :disabled="disabled || busy" @click="clearAvatar">{{ t('profile.clear') }}</el-button>
    <small>{{ t('profile.avatarHint') }}</small>
  </div>
  <PageDialog v-if="image" :append-to-body="!!userId" :model-value="true" :title="t('profile.crop')" width="min(450px,94vw)" :before-close="done => !busy && done()" @close="close">
    <canvas ref="canvas" width="384" height="384" :aria-label="t('common.preview')" />
    <label v-for="key in (['zoom','x','y'] as const)" :key="key">{{ t('profile.' + key) }}
      <input v-model.number="crop[key]" type="range" :min="key === 'zoom' ? 1 : 0" :max="key === 'zoom' ? 4 : 100" :step="key === 'zoom' ? 0.01 : 1" :disabled="busy" />
    </label>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="close">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Upload" type="primary" :loading="busy" @click="upload">{{ t('profile.upload') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.photo { display:flex; align-items:center; gap:12px; flex-wrap:wrap }
.photo .avatar { display:grid; place-items:center; width:64px; height:64px; border-radius:50%; background:var(--tint); font-size:24px }
small { color:var(--muted) }
canvas { display:block; margin:0 auto 16px; width:min(216px,100%); border-radius:50%; background:var(--tint) }
label { display:flex; gap:12px; align-items:center; margin-top:10px }
input { flex:1; min-width:0; accent-color:var(--el-color-primary) }
</style>
