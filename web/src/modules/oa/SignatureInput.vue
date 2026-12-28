<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useResizeObserver } from '@vueuse/core'
import { ElAlert, ElButton, ElColorPicker, ElSlider } from 'element-plus'
import { Delete, RefreshLeft } from '@element-plus/icons-vue'
import type SignaturePad from 'signature_pad'
import { t } from '../localization/messages'

const props = defineProps<{ disabled:boolean }>()
const emit = defineEmits<{ change:[signed:boolean] }>()
const canvas = ref<HTMLCanvasElement>()
const color = ref('#18233A')
const width = ref(3)
const signed = ref(false)
const failed = ref(false)
let pad: SignaturePad | undefined
let logicalWidth = 0

// Use the same aspect ratio at every breakpoint. Resize the stroke coordinates, not a bitmap.
function resize() {
  const el = canvas.value
  if (!el || !pad || !el.clientWidth || !el.clientHeight) return
  const ratio = Math.min(window.devicePixelRatio || 1, 3, 2048 / Math.max(el.clientWidth,el.clientHeight))
  const w = Math.round(el.clientWidth * ratio)
  const h = Math.round(el.clientHeight * ratio)
  if (el.width === w && el.height === h && logicalWidth === el.clientWidth) return
  const scale = logicalWidth ? el.clientWidth / logicalWidth : 1
  const strokes = pad.toData().map(group => ({
    ...group, points:group.points.map(point => ({...point, x:point.x*scale, y:point.y*scale})),
  }))
  logicalWidth = el.clientWidth
  el.width = w
  el.height = h
  el.getContext('2d')!.scale(ratio,ratio)
  pad.fromData(strokes)
}
useResizeObserver(canvas, resize)
function updateInk() {
  if (!pad) return
  pad.penColor = color.value || '#18233A'
  pad.minWidth = width.value / 3
  pad.maxWidth = width.value
}
function changed() {
  signed.value = !!pad && !pad.isEmpty()
  emit('change',signed.value)
}
function undo() {
  if (!pad || props.disabled) return
  pad.fromData(pad.toData().slice(0,-1))
  changed()
}
function clear() {
  if (!pad || props.disabled) return
  pad.clear()
  changed()
}
watch([width,color],updateInk)
watch(() => props.disabled, value => value ? pad?.off() : pad?.on())
onMounted(async () => {
  try {
    const { default: Pad } = await import('signature_pad')
    if (!canvas.value) return
    pad = new Pad(canvas.value, { backgroundColor:'rgba(0,0,0,0)' })
    if (props.disabled) pad.off()
    updateInk()
    resize()
    pad.addEventListener('endStroke',changed)
  } catch { failed.value=true }
})
onBeforeUnmount(() => {
  pad?.removeEventListener('endStroke',changed)
  pad?.off()
  pad = undefined
})
async function file() {
  const el = canvas.value
  if (!el || !pad || pad.isEmpty()) return
  const png = await new Promise<Blob|null>(resolve => el.toBlob(resolve,'image/png'))
  if (!png || png.size > 1024*1024) throw new Error(t('error.OA_SIGNATURE_REQUIRED'))
  return new File([png],'signature.png',{type:'image/png'})
}
defineExpose({file})
</script>
<template>
  <div class="signature">
    <el-alert v-if="failed" :title="t('common.readFailed')" :closable="false" type="error" />
    <template v-else>
      <div class="ink">
        <el-color-picker v-model="color" :aria-label="t('oa.ink')" :disabled="disabled" />
        <el-slider v-model="width" :min="1" :max="7" :aria-label="t('oa.stroke')" :disabled="disabled" />
        <el-button :icon="RefreshLeft" :disabled="disabled || !signed" @click="undo">{{ t('notice.undo') }}</el-button>
        <el-button :icon="Delete" :disabled="disabled || !signed" @click="clear">{{ t('appearance.clear') }}</el-button>
      </div>
      <canvas ref="canvas" :aria-label="t('oa.signature')" />
      <p>{{ t('oa.signHint') }}</p>
    </template>
  </div>
</template>
<style scoped>
.signature { width:100%; min-width:0 }
.ink { display:flex; flex-wrap:wrap; gap:8px; align-items:center; margin-block-end:8px }
.ink .el-slider { flex:1 1 68px; margin-inline:10px }
.ink .el-button { margin:0; padding-inline:9px }
canvas { display:block; width:100%; height:auto; aspect-ratio:2.4; box-sizing:border-box; border-radius:8px; outline:1px solid var(--el-border-color); background:#fff; touch-action:none; cursor:crosshair }
p { color:var(--el-text-color-secondary); font-size:12px; line-height:1.55; margin:6px 0 0 }
</style>
