<script setup lang="ts">
import { computed } from 'vue'
import { ElWatermark } from 'element-plus'
import { appearance } from '../appearance/useAppearance'
import type { Identity } from '../modules/identity/stores/sessionStore'

const props = defineProps<{ fullscreen?: boolean; text?: string | null; user: Pick<Identity, 'realName' | 'account' | 'watermarkConfig'> | null }>()
const config = computed(() => props.user?.watermarkConfig)
const lines = computed(() => {
  const account = props.user?.account?.trim()
  const realName = props.user?.realName?.trim()
  const identity = [account, realName].filter(Boolean).join('-')
  if (!identity) return []
  const text = props.text?.trim()
  return text ? [text, identity] : [identity]
})
const options = computed(() => {
  const c = config.value
  if (!c?.enabled || c.gapX == null || c.gapY == null || c.opacity == null || c.fontSize == null) return
  const rgb = appearance.mode === 'dark' ? '255, 255, 255' : '15, 23, 42'
  return {
    gap: [c.gapX, c.gapY] as [number, number],
    font: { fontSize: c.fontSize, color: 'rgba(' + rgb + ', ' + c.opacity / 100 + ')' },
  }
})
</script>

<template>
  <el-watermark v-if="lines.length && options" class="brand-watermark" aria-hidden="true"
    :style="{ position: fullscreen ? 'fixed' : 'absolute' }" :content="lines" v-bind="options" />
</template>

<style scoped>
.brand-watermark { inset: 0; z-index: 9; pointer-events: none; }
</style>
