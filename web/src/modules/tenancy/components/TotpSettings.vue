<script setup lang="ts">
import { computed, onActivated, onBeforeUnmount, onDeactivated, ref, shallowRef, watch } from 'vue'
import { useEventListener, useTimeoutFn } from '@vueuse/core'
import { Button as TButton, Input as TInput, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import { CheckIcon, CloseIcon, LockOffIcon, LockOnIcon, RefreshIcon } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import { vNativeField } from '../../../components/nativeField'
import { usePageGuard } from '../../../hooks/workspaceState'
import { ApiError, displayError, isRequestCancelled, request } from '../../../utils/apiClient'
import type { TotpChange, TotpSetup, TotpStatus } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../composables/sessionStore'
import TotpSetupKey from './TotpSetupKey.vue'

const props = defineProps<{ disabled: boolean }>()
const session = useSessionStore()
const ownAccount = computed(() => !!session.current && !session.actingTenant && session.inOriginTenant)
const active = ref(true)
const enabled = ref<boolean>()
const loading = ref(false)
const busy = ref(false)
const opened = ref(false)
const enrollment = shallowRef<TotpSetup>()
const currentPassword = ref('')
const code = ref('')
const passwordIssue = ref('')
const codeIssue = ref('')
const notice = ref('')
const failure = shallowRef<Error>()
const cooldown = ref(0)
const { isPending: limited, start: startCooldown, stop: stopCooldown } = useTimeoutFn(() => {
  if (enabled.value !== undefined && failure.value instanceof ApiError && failure.value.status === 429) failure.value = undefined
}, cooldown, { immediate: false })
function showFailure(e: unknown) {
  failure.value = e as Error
  if (e instanceof ApiError && e.status === 429 && e.retryAfterSeconds) {
    cooldown.value = e.retryAfterSeconds * 1000
    startCooldown()
  }
}
const action = computed(() => t(enabled.value ? 'identity.account.totpDisable' : 'identity.account.totpEnable'))
let context: AbortController
let deadline = 0
let timer: ReturnType<typeof setTimeout> | undefined
usePageGuard(() => false, () => busy.value)

function close() {
  clearTimeout(timer)
  deadline = 0
  opened.value = false
  enrollment.value = undefined
  currentPassword.value = code.value = ''
  passwordIssue.value = codeIssue.value = ''
  failure.value = undefined
}
function expired() {
  close()
  notice.value = 'identity.account.totpSetupExpired'
}
function readStatus(data: TotpStatus) {
  if (typeof data?.enabled !== 'boolean') throw new Error(t('client.failed'))
  enabled.value = data.enabled
}
async function load() {
  if (!active.value || !ownAccount.value || loading.value || limited.value) return
  const { signal } = context
  loading.value = true
  failure.value = undefined
  notice.value = ''
  try {
    const data = await request<TotpStatus>('/account/totp', { signal })
    if (!signal.aborted) readStatus(data)
  } catch (e) {
    if (signal.aborted || isRequestCancelled(e)) return
    if (e instanceof ApiError && e.status === 403) notice.value = 'identity.account.totpSelfOnly'
    else showFailure(e)
  } finally { if (!signal.aborted) loading.value = false }
}
watch([active, ownAccount, () => session.current?.userId, () => session.epoch], (_, __, cleanup) => {
  context = new AbortController()
  cleanup(() => { context.abort(); stopCooldown(); close() })
  loading.value = busy.value = false
  enabled.value = undefined
  notice.value = ''
  void load()
}, { immediate: true })
onActivated(() => { active.value = true })
onDeactivated(() => { active.value = false })
onBeforeUnmount(close)
useEventListener('pagehide', close)
useEventListener(document, 'visibilitychange', () => {
  if (enrollment.value && !busy.value && Date.now() >= deadline) expired()
})

async function handleError(e: unknown, signal: AbortSignal) {
  if (signal.aborted || isRequestCancelled(e)) return
  const api = e instanceof ApiError ? e : undefined
  const reason = api?.body.details?.reason ?? api?.code
  code.value = ''
  if (api?.status === 400 && reason === 'CURRENT_PASSWORD_INVALID') {
    currentPassword.value = ''
    passwordIssue.value = 'error.CURRENT_PASSWORD_INVALID'
  } else if (api?.status === 400 && reason === 'TOTP_SETUP_EXPIRED') {
    expired()
  } else if (api?.status === 400 && reason === 'TOTP_INVALID') {
    if (enabled.value) codeIssue.value = 'identity.account.totpInvalid'
    else {
      // 启用时密码一旦正确，服务端已消费本次设置。不能继续使用原二维码。
      close()
      notice.value = 'identity.account.totpInvalid'
    }
  } else if (api?.status === 409) {
    close()
    enabled.value = undefined
    await load()
  } else if (api?.status === 403) {
    close()
    enabled.value = undefined
    notice.value = 'identity.account.totpSelfOnly'
  } else {
    if (!enabled.value && api?.status !== 429) close()
    showFailure(e)
  }
}
async function open() {
  if (props.disabled || limited.value || !ownAccount.value || enabled.value === undefined || busy.value || opened.value) return
  notice.value = ''
  failure.value = undefined
  if (enabled.value) { opened.value = true; return }
  const { signal } = context
  busy.value = true
  try {
    const result = await request<TotpSetup>('/account/totp/setup', { method: 'POST', signal })
    if (signal.aborted) return
    if (!result?.secret || !/^otpauth:\/\/totp\//i.test(result.otpauthUri)) throw new Error(t('client.failed'))
    enrollment.value = result
    deadline = Date.now() + 5 * 60_000
    timer = setTimeout(() => { if (!busy.value) expired() }, deadline - Date.now())
    opened.value = true
  } catch (e) { await handleError(e, signal) }
  finally { if (!signal.aborted) busy.value = false }
}
async function change() {
  if (busy.value || limited.value || props.disabled || !ownAccount.value || !opened.value) return
  if (!enabled.value && (!enrollment.value || Date.now() >= deadline)) return expired()
  passwordIssue.value = currentPassword.value ? '' : 'identity.login.enterPassword'
  codeIssue.value = /^[0-9]{6}$/.test(code.value) ? '' : 'identity.login.enterAuthenticatorCode'
  if (passwordIssue.value || codeIssue.value) return
  const { signal } = context
  const body: TotpChange = { currentPassword: currentPassword.value, code: code.value }
  const path = enabled.value ? '/account/totp/disable' : '/account/totp/enable'
  busy.value = true
  failure.value = undefined
  try {
    const result = await request<TotpStatus>(path, { method: 'POST', signal, body })
    if (signal.aborted) return
    readStatus(result)
    close()
    MessagePlugin.success(t('common.saved'))
    if (enabled.value) notice.value = 'identity.account.totpNext'
  } catch (e) { await handleError(e, signal) }
  finally {
    if (!signal.aborted) {
      busy.value = false
      if (enrollment.value && Date.now() >= deadline) expired()
    }
  }
}
</script>

<template>
  <section class="totp-settings grid min-w-0 gap-3 rounded-xl border border-[var(--lx-border)] p-4" aria-labelledby="totp-title">
    <div class="flex flex-wrap items-center gap-2">
      <h2 id="totp-title" class="me-auto mb-0">{{ t('identity.account.totpTitle') }}</h2>
      <t-tag variant="light-outline" v-if="enabled !== undefined" :theme="enabled ? 'success' : 'default'">
        {{ t(enabled ? 'status.ENABLED' : 'status.DISABLED') }}
      </t-tag>
    </div>
    <p v-if="!ownAccount" class="muted">{{ t('identity.account.totpSelfOnly') }}</p>
    <p v-else-if="notice === 'identity.account.totpNext'" class="muted" role="status">{{ t(notice) }}</p>
    <p v-else-if="notice" class="field-error" role="alert">
      {{ t(notice) }} {{ notice === 'identity.account.totpInvalid' ? t('identity.account.totpSetupExpired') : '' }}
    </p>
    <p v-if="failure && !opened" class="field-error" role="alert">{{ displayError(failure) }}</p>
    <div class="inline-actions">
      <t-button theme="primary" variant="outline" :loading="loading || (busy && !opened)"
        :disabled="disabled || !ownAccount || enabled === undefined || busy || limited" @click="open">
        <template #icon><LockOffIcon v-if="enabled" /><LockOnIcon v-else /></template>{{ action }}
      </t-button>
      <t-button v-if="ownAccount && enabled === undefined && failure" theme="default" variant="outline"
        :disabled="limited" :loading="loading" @click="load">
        <template #icon><RefreshIcon /></template>{{ t('common.retry') }}
      </t-button>
    </div>
    <PageDialog v-if="opened" :model-value="opened" :title="action" :show-close="!busy"
      :close-on-click-modal="!busy" :close-on-press-escape="!busy" @close="!busy && close()">
      <form id="totp-change" class="grid min-w-0 gap-4" novalidate @submit.prevent="change">
        <TotpSetupKey v-if="enrollment" :secret="enrollment.secret" :uri="enrollment.otpauthUri" />
        <div class="form-grid">
          <label class="full-line" data-field="currentPassword">
            <span>{{ t('profile.current') }}<span aria-hidden="true" class="required"> *</span></span>
            <t-input v-native-field="'totp-password'" v-model="currentPassword" type="password" autocomplete="current-password"
              :aria-label="t('profile.current')" :maxlength="128" required :disabled="busy" :aria-invalid="!!passwordIssue"
              :aria-describedby="passwordIssue ? 'totp-password-error' : undefined" @change="passwordIssue = ''" />
            <span v-if="passwordIssue" id="totp-password-error" class="field-error" role="alert">{{ t(passwordIssue) }}</span>
          </label>
          <label class="full-line" data-field="code">
            <span>{{ t('identity.login.authenticatorCode') }}<span aria-hidden="true" class="required"> *</span></span>
            <t-input v-native-field="'totp-code'" v-model="code" type="text" inputmode="numeric" autocomplete="one-time-code"
              :aria-label="t('identity.login.authenticatorCode')" required :maxlength="6" :disabled="busy" :aria-invalid="!!codeIssue"
              :aria-describedby="codeIssue ? 'totp-code-error' : undefined" @change="codeIssue = ''" />
            <span v-if="codeIssue" id="totp-code-error" class="field-error" role="alert">{{ t(codeIssue) }}</span>
          </label>
        </div>
        <p v-if="failure" class="field-error" role="alert">{{ displayError(failure) }}</p>
      </form>
      <template #footer>
        <t-button variant="outline" theme="default" :disabled="busy" @click="close"><template #icon><CloseIcon /></template>{{ t('common.cancel') }}</t-button>
        <t-button theme="primary" type="submit" form="totp-change" :loading="busy" :disabled="disabled || limited"><template #icon><CheckIcon /></template>{{ t('form.confirm') }}</t-button>
      </template>
    </PageDialog>
  </section>
</template>
