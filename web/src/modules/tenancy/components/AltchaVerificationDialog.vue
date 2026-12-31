<script setup lang="ts">
import 'altcha/external'
import 'altcha/altcha.css'
import 'altcha/i18n/zh-cn'
import workerUrl from 'altcha/workers/pbkdf2?url&no-inline'
import { computed, onBeforeUnmount, onMounted, ref, shallowRef } from 'vue'
import { useEventListener } from '@vueuse/core'
import { Dialog as TDialog, Button as TButton } from 'tdesign-vue-next'
import { RefreshIcon } from 'tdesign-icons-vue-next'
import type { CaptchaImage, CaptchaPass, CaptchaVerification } from '../../../types/v1.generated'
import { ApiError, displayError, request } from '../../../utils/apiClient'
import { isChineseLocale, t } from '../../configuration/composables/messageStore'

// external 版不注入内联 Worker，只从构建产物加载服务端签发的算法。
globalThis.$altcha.algorithms.set('PBKDF2/SHA-256', () => new Worker(workerUrl))
const props = defineProps<{ tenantCode?: string }>()
const emit = defineEmits<{ close: []; limited: [error: ApiError]; verified: [pass: Pick<CaptchaPass,'captchaId'|'captchaCode'>] }>()
const image = shallowRef<CaptchaImage>()
const state = ref<'loading' | 'ready' | 'checking' | 'unavailable'>('loading')
const error = ref('')
const configuration = computed(() => JSON.stringify({
  challenge:image.value?.challenge, language:isChineseLocale() ? 'zh-cn' : 'en',
  hideFooter:true, hideLogo:true, auto:'off',
}))
let deadline = 0
let timer: number | undefined
let controller: AbortController | undefined

function discard() {
  controller?.abort()
  window.clearTimeout(timer)
  image.value = undefined
}
onBeforeUnmount(discard)
function close() {
  discard()
  emit('close')
}
function rateLimited(reason: unknown) {
  if (!(reason instanceof ApiError) || reason.status !== 429) return false
  discard()
  emit('limited', reason)
  return true
}
function expire() {
  if (image.value && Date.now() >= deadline) void load(t('error.CAPTCHA_EXPIRED'))
}
useEventListener(document, 'visibilitychange', expire)
onMounted(() => load())

async function load(message = '') {
  discard()
  controller = new AbortController()
  const { signal } = controller
  state.value = 'loading'
  error.value = message
  try {
    const data = await request<CaptchaImage>('/auth/captcha', { query:{ tenantCode:props.tenantCode }, signal })
    if (signal.aborted) return
    const params = data.challenge?.parameters
    if (data.mode !== 'ALTCHA' || !data.captchaId || !data.challenge?.signature || !params ||
        !globalThis.$altcha.algorithms.has(params.algorithm)) throw new Error()
    deadline = Math.min(Date.now() + data.expiresIn * 1000, params.expiresAt * 1000)
    if (!Number.isFinite(deadline) || deadline <= Date.now()) throw new Error()
    image.value = data
    state.value = 'ready'
    timer = window.setTimeout(expire, deadline - Date.now())
  } catch (e) {
    if (signal.aborted || rateLimited(e)) return
    state.value = 'unavailable'
    error.value = e instanceof ApiError ? displayError(e) : t('identity.login.captchaLoadFailed')
  }
}
function stateChanged(event:CustomEvent<{state:string}>) {
  if (state.value !== 'ready' || !image.value || event.currentTarget !== widget.value) return
  if (event.detail.state === 'expired') void load(t('error.CAPTCHA_EXPIRED'))
  else if (event.detail.state === 'error') void load(t('error.CAPTCHA_INVALID'))
}
const widget = ref<HTMLElement>()
async function verify(event:CustomEvent<{ payload:string }>) {
  const { payload } = event.detail
  const signal = controller?.signal
  if (!image.value || !signal || signal.aborted || state.value !== 'ready' || event.currentTarget !== widget.value) return
  if (Date.now() >= deadline) return expire()
  if (typeof payload !== 'string' || !payload || payload.length > 16384) return load(t('error.CAPTCHA_INVALID'))
  state.value = 'checking'
  error.value = ''
  try {
    const body:CaptchaVerification = { captchaId:image.value.captchaId, payload }
    const pass = await request<CaptchaPass>('/auth/captcha/verify', {
      method:'POST', query:{ tenantCode:props.tenantCode }, signal, body,
    })
    if (signal.aborted) return
    if (!pass.captchaId || !pass.captchaCode || !(pass.expiresIn > 0)) return load(t('error.CAPTCHA_INVALID'))
    discard()
    emit('verified', { captchaId:pass.captchaId, captchaCode:pass.captchaCode })
  } catch (e) {
    if (!signal.aborted && !rateLimited(e)) await load(e instanceof ApiError ? displayError(e) : t('client.failed'))
  }
}
</script>

<template>
  <t-dialog visible dialog-class-name="verification-dialog" attach="body" width="min(384px, calc(100dvw - 32px))"
    placement="center" :footer="false" @close="close">
    <template #header>
      <div class="flex min-w-0 flex-1 items-center justify-between gap-2">
        <span>{{ t('identity.login.altcha') }}</span>
        <t-button class="refresh-challenge" variant="text" :loading="state === 'loading'"
          :disabled="state === 'checking'" :aria-label="t('identity.login.refreshCaptcha')" @click="load()">
          <template #icon><RefreshIcon /></template>{{ t('common.refresh') }}
        </t-button>
      </div>
    </template>
    <div class="feedback-field">
      <component :is="'altcha-widget'" v-if="image" ref="widget" :key="image.captchaId"
        :configuration="configuration" @verified="verify" @statechange="stateChanged" />
      <p v-else-if="state === 'loading'" class="muted" role="status">{{ t('common.loading') }}</p>
      <Transition name="form-feedback"><p v-if="error" class="field-error" role="alert">{{ error }}</p></Transition>
    </div>
  </t-dialog>
</template>

<style scoped>
:global(.verification-dialog > .t-dialog__header) { display:flex; align-items:center; gap:8px; padding:8px 12px 8px 20px }
:global(.verification-dialog .t-dialog__close) { position:static; margin:0 }
.refresh-challenge { padding:4px 8px; color:var(--lx-accent-text); height:28px }
altcha-widget { display:block; max-width:100%; --altcha-max-width:100%; --altcha-color-primary:var(--lx-accent) }
</style>
