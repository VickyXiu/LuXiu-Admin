<script setup lang="ts">
import { computed, onDeactivated, ref, watch } from 'vue'
import type Player from 'xgplayer'
import { isChineseLocale, t } from '../modules/configuration/composables/messageStore'

const props = defineProps<{ src: string; poster?: string; autoplay?: boolean; label?: string }>()
const emit = defineEmits<{ error: [error: unknown] }>()
const host = ref<HTMLDivElement>()
const failed = ref(false)
const lang = computed(() => isChineseLocale() ? 'zh-cn' : 'en')
let player: Player | undefined

// 文件预览以同源路径或经过授权的 Blob URL 传入，不允许播放器直接请求外站。
function localSource(value: string) {
  const url = new URL(value, document.baseURI)
  if (!['http:', 'https:', 'blob:'].includes(url.protocol) || url.origin !== location.origin || url.username || url.password) {
    throw new TypeError(t('client.failed'))
  }
  return url.href
}

watch([host, () => props.src, () => props.poster, () => props.autoplay], async ([el, src, poster, autoplay], _, onCleanup) => {
  failed.value = false
  if (!el || !src.trim()) return
  let cancelled = false
  onCleanup(() => {
    cancelled = true
    player?.destroy()
    player = undefined
  })
  try {
    const url = localSource(src)
    const image = poster ? localSource(poster) : undefined
    const [{ default: XGPlayer, Events }] = await Promise.all([import('xgplayer'), import('xgplayer/dist/index.min.css')])
    if (cancelled) return
    player = new XGPlayer({
      el, url, poster: image, autoplay, lang: lang.value, width: '100%', height: '100%',
      playsinline: true, videoFillMode: 'contain',
    })
    player.on(Events.ERROR, (error: unknown) => { if (!cancelled) emit('error', error) })
  } catch (error) {
    if (cancelled) return
    failed.value = true
    emit('error', error)
  }
}, { flush: 'post' })
watch(lang, value => { if (player) player.lang = value })
onDeactivated(() => player?.pause())
</script>

<template>
  <div class="video-player relative aspect-video w-full min-w-0" :aria-label="label" role="group">
    <div ref="host" />
    <p v-if="failed" role="alert" class="field-error">{{ t('client.failed') }}</p>
  </div>
</template>
