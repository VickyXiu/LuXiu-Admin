<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { useEventListener } from '@vueuse/core'
import { ElButton } from 'element-plus'
import { RefreshRight } from '@element-plus/icons-vue'
import { PageDialog } from '../../../components/PageOverlays'
import type { CaptchaImage, CaptchaPass, CaptchaPoint } from '../../../types/v1.generated'
import { ApiError, displayError, request } from '../../../utils/apiClient'
import { t } from '../../localization/messages'
import SlideChallenge from './SlideChallenge.vue'

const props = defineProps<{ tenantCode?: string }>()
type Pass = { captchaId: string; captchaCode: string }
const emit = defineEmits<{ close: []; verified: [pass: Pass] }>()
const open = ref(true)
let pass: Pass | undefined
const controller = new AbortController()
const { signal } = controller
const puzzle = ref<CaptchaImage & { captchaId: string }>()
const state = ref<'loading' | 'ready' | 'checking' | 'failed' | 'verified' | 'unavailable'>('loading')
const error = ref('')
let deadline = 0
let timer: number | undefined

function dispose() {
  controller.abort()
  window.clearTimeout(timer)
}
onBeforeUnmount(dispose)
function close(done: () => void) {
  dispose()
  pass = undefined
  done()
}
function closed() {
  if (pass) emit('verified', pass)
  else emit('close')
}
function unavailable() {
  window.clearTimeout(timer)
  puzzle.value = undefined
  state.value = 'unavailable'
  error.value = t('identity.login.captchaLoadFailed')
}

async function load(message = '') {
  window.clearTimeout(timer)
  state.value = 'loading'
  error.value = message
  puzzle.value = undefined
  try {
    const image = await request<CaptchaImage>('/auth/captcha', { query: { tenantCode: props.tenantCode }, signal })
    if (signal.aborted) return
    const { backgroundWidth: w, backgroundHeight: h, sliderWidth, sliderHeight, sliderY, expiresIn } = image
    if (image.mode !== 'SLIDE' || !image.captchaId || !/^data:image\/(png|jpeg|webp);base64,/.test(image.imageBase64 ?? '') ||
        !image.sliderImageBase64?.startsWith('data:image/png;base64,') || !expiresIn || expiresIn <= 0 ||
        !w || !h || !sliderWidth || !sliderHeight || sliderY == null || sliderY < 0 ||
        sliderWidth >= w || sliderHeight + sliderY > h) return unavailable()
    puzzle.value = { ...image, captchaId: image.captchaId }
    state.value = 'ready'
    deadline = Date.now() + expiresIn * 1000
    timer = window.setTimeout(expire, expiresIn * 1000)
  } catch (e) {
    if (signal.aborted) return
    unavailable()
    if (e instanceof ApiError) error.value = displayError(e)
  }
}
function expire() {
  if (state.value === 'ready' && Date.now() >= deadline) void load(t('error.CAPTCHA_EXPIRED'))
}
useEventListener(document, 'visibilitychange', expire)
onMounted(() => load())

function retry(message: string) {
  state.value = 'failed'
  error.value = message
  timer = window.setTimeout(() => load(message), 320)
}

async function verify(tracks: CaptchaPoint[]) {
  if (state.value !== 'ready' || !puzzle.value || signal.aborted) return
  window.clearTimeout(timer)
  if (Date.now() >= deadline) return expire()
  if (tracks.length < 10 || tracks[tracks.length - 1].t! < 300) return retry(t('error.CAPTCHA_INVALID'))
  state.value = 'checking'
  error.value = ''
  try {
    const { captchaId, captchaCode, expiresIn } = await request<CaptchaPass>('/auth/captcha/verify', {
      method: 'POST', query: { tenantCode: props.tenantCode }, signal,
      body: { captchaId: puzzle.value.captchaId, tracks },
    })
    if (signal.aborted) return
    if (!captchaId || !captchaCode || !expiresIn || expiresIn <= 0) return retry(t('error.CAPTCHA_INVALID'))
    state.value = 'verified'
    timer = window.setTimeout(() => {
      pass = { captchaId, captchaCode }
      open.value = false
    }, 280)
  } catch (e) {
    if (!signal.aborted) retry(e instanceof ApiError ? displayError(e) : t('client.failed'))
  }
}
</script>

<template>
  <PageDialog v-model="open" class="slide-dialog" width="374px" align-center append-to-body
    :title="t('identity.login.captcha')" :before-close="close" @closed="closed">
    <template #header="{ titleId, titleClass }">
      <div class="verification-header">
        <span :id="titleId" :class="titleClass">{{ t('identity.login.captcha') }}</span>
        <el-button class="refresh-puzzle" text :icon="RefreshRight" :loading="state === 'loading'"
          :disabled="state !== 'ready' && state !== 'unavailable'" :aria-label="t('identity.login.refreshCaptcha')"
          @click="load()">{{ t('common.refresh') }}</el-button>
      </div>
    </template>
    <SlideChallenge v-if="puzzle" :key="puzzle.captchaId" :puzzle="puzzle" :state="state"
      @failed="unavailable" @verify="verify" />
    <div v-else-if="state === 'loading'" class="loading-puzzle" role="status">{{ t('common.loading') }}</div>
    <Transition name="form-feedback"><p v-if="error" class="field-error" role="alert">{{ error }}</p></Transition>
  </PageDialog>
</template>

<style scoped>
:global(.slide-dialog.el-dialog) { max-block-size:none }
:global(.slide-dialog > .el-dialog__body) { flex:none; overflow:visible }
:global(.slide-dialog > .el-dialog__header) { display:flex; align-items:center; gap:8px; padding:8px 10px 8px 18px }
:global(.slide-dialog .el-dialog__headerbtn) { position:static; margin:0 }
.verification-header { display:flex; flex:1; align-items:center; justify-content:space-between; gap:8px }
.refresh-puzzle { padding:4px 8px; color:var(--lx-accent-text); height:28px }
.loading-puzzle { display:grid; place-items:center; min-height:180px; color:var(--muted) }
.field-error { margin:10px 0 0 }
</style>
