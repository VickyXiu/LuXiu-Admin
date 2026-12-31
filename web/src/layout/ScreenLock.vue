<script setup lang="ts">
import { Input as TInput, Button as TButton } from 'tdesign-vue-next'
import { onMounted, onUnmounted, ref } from 'vue'
import { LogoutIcon as SwitchButton, LockOffIcon as Unlock } from 'tdesign-icons-vue-next'
import { useDateFormat, useNow, useIntervalFn } from '@vueuse/core'
import { useRouter } from 'vue-router'
import BrandLogo from '../components/BrandLogo.vue'
import AccountAvatar from '../components/AccountAvatar.vue'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'
import { t } from '../modules/configuration/composables/messageStore'
import { ApiError, displayError, request } from '../utils/apiClient'
import type { VerifyPasswordRequest } from '../types/v1.generated'

const session = useSessionStore()
const router = useRouter()
const props = defineProps<{ storageKey:string }>()
const emit = defineEmits<{ unlocked: [key: string] }>()
const clock = useDateFormat(useNow({ scheduler: cb => useIntervalFn(cb,1000) }), 'HH:mm')
const modal = ref<HTMLDialogElement>()
const password = ref('')
const busy = ref(false)
const error = ref('')
const abort = new AbortController()
onMounted(() => modal.value?.showModal())
onUnmounted(() => abort.abort())
async function submit(signOut = false) {
  if (busy.value || !session.current || (!signOut && !password.value)) return
  const epoch = session.epoch
  busy.value = true
  error.value = ''
  try {
    if (signOut) {
      const mode = session.current.logoutMode === 'ALL' ? 'ALL' : 'CURRENT'
      if (await session.logout(mode)) {
        await router.replace('/login')
      }
      return
    }
    const verified = await request<boolean>('/account/verify-password', {
      method:'POST', body:{ password:password.value } satisfies VerifyPasswordRequest, signal:abort.signal,
    })
    if (epoch !== session.epoch || abort.signal.aborted) return
    if (verified === true) emit('unlocked',props.storageKey)
    else error.value = t('error.CURRENT_PASSWORD_INVALID')
  } catch (e) {
    error.value = e instanceof ApiError && e.body.code === 'LOCAL_PASSWORD_UNAVAILABLE'
      ? t('error.LOCAL_PASSWORD_UNAVAILABLE') : e instanceof Error ? displayError(e) : t('client.failed')
  } finally {
    busy.value = false
    password.value = ''
  }
}
</script>
<template>
  <dialog ref="modal" class="screen-lock" :aria-label="t('workspace.lock')" @cancel.prevent>
    <form class="rounded-xl bg-surface p-8 shadow-lg" v-if="session.current" @submit.prevent="submit()">
      <BrandLogo v-bind="session.brand" />
      <time>{{ clock }}</time>
      <AccountAvatar unified :url="session.current.avatar" :name="session.current.realName || session.current.account" />
      <strong>{{ session.current.realName }}</strong>
      <span>{{ session.current.account }}</span>
      <div class="feedback-field w-full">
        <t-input v-model="password" autofocus type="password" autocomplete="current-password"
          :aria-label="t('identity.login.password')" :placeholder="t('identity.login.password')" :disabled="busy" />
        <Transition name="form-feedback"><p v-if="error" class="field-error" role="alert">{{ error }}</p></Transition>
      </div>
      <t-button theme="primary" type="submit" :disabled="!password || busy" :loading="busy"><template #icon><component :is="Unlock" /></template>{{ t('workspace.unlock') }}</t-button>
      <t-button variant="text" :disabled="busy" @click="submit(true)"><template #icon><component :is="SwitchButton" /></template>{{ t('common.logout') }}</t-button>
    </form>
  </dialog>
</template>
<style scoped>
.screen-lock { position:fixed; inset:0; margin:0; width:100%; max-width:none; height:100dvh; max-height:none; border:0; padding:24px;
  background:radial-gradient(ellipse at top,var(--tint),var(--page) 72%); color:var(--ink) }
.screen-lock[open] { display:grid; place-items:center }
.screen-lock form { width:min(100%,384px); display:grid; grid-template-columns:minmax(0,1fr); justify-items:center; gap:12px; overflow-wrap:anywhere }
.screen-lock time { font-size:clamp(56px,10vw,88px); font-weight:400; font-variant-numeric:tabular-nums }
.screen-lock :deep(.avatar) { width:64px; height:64px; font-size:22px }
.screen-lock .t-button { width:100%; margin:0 }
.screen-lock .feedback-field { margin-block-end:-12px }
</style>
