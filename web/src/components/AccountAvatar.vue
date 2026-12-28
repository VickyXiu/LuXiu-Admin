<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { readApiConfiguration, request, type Realm } from '../utils/apiClient'

const props = defineProps<{ realm?: Realm; unified?: boolean; name?: string; url?: string | null; preview?: File | null }>()
const failed = ref(false)
const local = ref('')
watch(() => props.preview, (file, _, cleanup) => {
  const url = file ? URL.createObjectURL(file) : ''
  local.value = url
  if (url) cleanup(() => URL.revokeObjectURL(url))
}, { immediate: true })
const authenticated = ref('')
const avatarPath = computed(() => props.unified && props.url?.match(/^\/api\/v1(\/account\/avatar\/[\w-]+|\/users\/\d+\/avatar)(?:\?[^#]*)?$/)?.[1])
watch(() => [avatarPath.value, props.url], async (_, __, cleanup) => {
  authenticated.value = ''
  if (!avatarPath.value) return
  let active = true
  let url = ''
  cleanup(() => { active = false; if (url) URL.revokeObjectURL(url) })
  try {
    const image = await request<Blob>(avatarPath.value, { blob:true })
    if (active) authenticated.value = url = URL.createObjectURL(image)
  } catch { /* Keep the initial when a protected image is unavailable. */ }
}, { immediate:true })
const src = computed(() => {
  if (avatarPath.value) return authenticated.value
  if (local.value) return local.value
  if (props.unified) return props.url && /^(?:https:\/\/|\/(?![\\/]))/i.test(props.url) ? props.url : ''
  // 接口返回相对 API 路径，保留版本号，按当前部署的后端地址加载。
  const scope = props.realm === 'p' ? 'platform' : 'tenant'
  if (!props.url || /^\/api\/(platform|tenant)\/users\/[\w-]+\/avatar(?:\?v=[\w-]+)?$/.exec(props.url)?.[1] !== scope) return ''
  return (readApiConfiguration().endpoint || '/api') + props.url.slice(4)
})
watch(src, () => { failed.value = false })
</script>

<template>
  <span class="avatar" aria-hidden="true">
    <img v-if="src && !failed" :key="src" :src="src" alt="" referrerpolicy="no-referrer" @error="failed = true" />
    <template v-else>{{ Array.from(name?.trim() || '')[0] }}</template>
  </span>
</template>

<style scoped>
.avatar { position: relative; }
.avatar img { position: absolute; inset: 0; width: 100%; height: 100%; border-radius: inherit; object-fit: cover; }
</style>
<style scoped>
.employee-avatar { display:grid; place-items:center; flex:none; inline-size:30px; block-size:30px; border-radius:50%; background:var(--tint); color:var(--ink) }
</style>
