<script lang="ts">
interface Challenge {
  render(el:HTMLElement, options:Record<string,unknown>):string
  remove(id:string):void
}
let loading: Promise<Challenge> | undefined
function load() {
  const provider = () => (window as Window & { turnstile?:Challenge }).turnstile
  if (provider()) return Promise.resolve(provider()!)
  if (loading) return loading
  const url = new URL(readApiConfiguration().challengeScript ?? '')
  if (url.protocol !== 'https:') throw new Error()
  loading = new Promise<Challenge>((resolve,reject) => {
    const script = document.createElement('script')
    const fail = () => { clearTimeout(timer); script.remove(); loading = undefined; reject() }
    const timer = setTimeout(fail, __LUXIU_CONFIG_LOAD_TIMEOUT_MS__)
    script.src = url.href
    script.onload = () => { clearTimeout(timer); if (provider()) resolve(provider()!); else fail() }
    script.onerror = fail
    document.head.append(script)
  })
  return loading
}
</script>
<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { RefreshIcon as Refresh, RefreshIcon as RefreshRight } from 'tdesign-icons-vue-next'
import { onMounted, onBeforeUnmount, ref } from 'vue'
import { readApiConfiguration } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
const props = defineProps<{ siteKey?:string }>()
const emit = defineEmits<{ change:[value:string] }>()
const el = ref<HTMLElement>()
const failed = ref(false)
let dispose: (() => void) | undefined
let revision = 0
async function start() {
  const current = ++revision
  dispose?.()
  dispose = undefined
  failed.value = false
  emit('change','')
  function accept(value:string, error=false) {
    if (current !== revision) return
    failed.value = error
    emit('change', value)
  }
  try {
    if (!props.siteKey) throw new Error()
    const provider = await load()
    if (current !== revision || !el.value) return
    const id = provider.render(el.value, {
      sitekey:props.siteKey, size:'flexible', callback:(value:string) => accept(value),
      'expired-callback':() => accept(''), 'error-callback':() => accept('',true),
    })
    dispose = () => provider.remove(id)
  } catch { accept('',true) }
}
onMounted(start)
onBeforeUnmount(() => { revision++; dispose?.() })
defineExpose({ start })
</script>
<template>
  <div class="grid min-w-0 gap-2">
    <div ref="el" v-show="!failed"></div>
    <Transition name="form-feedback">
      <p v-if="failed" role="alert" class="field-error">{{ t('wave.externalFailed') }}</p>
    </Transition>
    <t-button variant="text" @click="start"><template #icon><component :is="failed ? RefreshRight : Refresh" /></template>{{ t(failed ? 'common.retry' : 'common.refresh') }}</t-button>
  </div>
</template>
