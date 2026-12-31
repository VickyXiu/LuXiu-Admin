<script setup lang="ts">
import { ref, watch } from 'vue'
import QRCode from 'qrcode'
import { qrOptions } from './qrCode'

const props = withDefaults(defineProps<{ value: string; size?: number; label?: string }>(), { size: 224 })
const emit = defineEmits<{ error: [error: unknown] }>()
const canvas = ref<HTMLCanvasElement>()

watch([canvas, () => props.value, () => props.size], async ([target, value, size], _, onCleanup) => {
  if (!target) return
  // 清空旧图，尤其不能在撤销绑定或生成失败时继续展示上一份密钥。
  target.width = target.height = size
  if (!value) return
  let cancelled = false
  onCleanup(() => { cancelled = true })
  try {
    await QRCode.toCanvas(target, value, qrOptions(size))
  } catch (error) {
    if (!cancelled) emit('error', error)
  }
}, { flush: 'post' })
</script>

<template>
  <canvas ref="canvas" class="qr-code-canvas" role="img" :aria-label="label || 'QR Code'" />
</template>

<style scoped>
.qr-code-canvas { display:block; max-inline-size:100%; block-size:auto !important; aspect-ratio:1; }
</style>
