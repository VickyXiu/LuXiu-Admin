<script setup lang="ts">
import AdaptiveSelect, { matchesNamedOption } from '../../../components/AdaptiveSelect'
import { relationName } from '../../../utils/displayFormatters'
import { vNativeField } from '../../../components/nativeField'
import { Option as TOption, Button as TButton, Input as TInput, Dialog as TDialog } from 'tdesign-vue-next'
import { defineAsyncComponent, h } from 'vue'
import { authorize, oauthChoices } from '../api/oauth'
import AuthProviderIcon from '../components/AuthProviderIcon.vue'
import type { ProviderOptions } from '../../../types/v1.generated'
import ExternalChallenge from '../components/ExternalChallenge.vue'
import { computed, onBeforeUnmount, reactive, ref, watch, watchEffect } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { BuildingIcon, CloseIcon as Close, KeyIcon as Key, LockOnIcon as Lock, SendIcon as Promotion, RefreshIcon as RefreshRight, ArrowRightIcon as Right, UserIcon as User } from 'tdesign-icons-vue-next'
import '../styles/login.css'
import BrandLogo from '../../../components/BrandLogo.vue'
import { isChineseLocale } from '../../configuration/composables/messageStore'
import { localeState, t } from '../../configuration/composables/localeStore'
import { activeLanguages, loadLanguages, selectLanguage } from '../../configuration/composables/activeLanguagesStore'
import type { CaptchaImage, CaptchaPass } from '../../../types/v1.generated'
import { appearance } from '../../../appearance/useAppearance'
import AppearanceControls from '../../../components/AppearanceControls.vue'
import { useSessionStore } from '../composables/sessionStore'
import { siteLogoUrl, ApiError, displayError, isRequestCancelled, request } from '../../../utils/apiClient'

type FieldKey = 'username' | 'password' | 'captcha'

const route = useRoute()
const router = useRouter()
const session = useSessionStore()
const brand = computed(() => session.branding && { ...session.branding, ...session.brand })
const choose = computed(() => brand.value?.allowTenantSelect && !brand.value.matched && brand.value.tenants.length > 0)

const tenantId = ref('')
const initialCode = typeof route.query.tenantCode === 'string' ? route.query.tenantCode.trim() : undefined
const selectedTenant = computed(() => brand.value?.tenants?.find(item => item.id === tenantId.value))
const tenantCode = computed(() => brand.value?.matched ? brand.value.code : selectedTenant.value?.code)
const providers = ref<ProviderOptions>({})
const ldap = computed(()=>providers.value.providers?.filter(p=>p.providerType==='LDAP') ?? [])
const oauth = computed(()=>oauthChoices(providers.value.providers ?? []))
const method = ref('')
const directory = ref(false)
const providerId = computed(()=>ldap.value.length === 1 ? ldap.value[0].id : method.value)
const username = ref('')
const password = ref('')
const response = ref('')
const errorState = ref<{ apiError?: ApiError; retryAfter?: number } | null>(null)
const captchaFailure = ref<ApiError>()
const busy = ref(false)
const usernameInput = ref<{ focus?: () => void; $el?: HTMLElement }>()
const passwordInput = ref<{ focus?: () => void; $el?: HTMLElement }>()
const captchaInput = ref<{ focus?: () => void; $el?: HTMLElement }>()
const fieldErrorKeys = reactive<Record<FieldKey, string>>({
  username: '',
  password: '',
  captcha: '',
})


/** 字段级与页内错误均按翻译键实时派生，切换界面语言时现有错误提示即时刷新。 */
const fieldErrors = computed<Record<FieldKey, string>>(() => ({
  username: fieldErrorKeys.username ? t(fieldErrorKeys.username) : '',
  password: fieldErrorKeys.password ? t(fieldErrorKeys.password) : '',
  captcha: captchaError.value,
}))

const captchaError = computed(() => {
  if (!fieldErrorKeys.captcha) return ''
  const label = t(fieldErrorKeys.captcha)
  const reason = captchaFailure.value && displayError(captchaFailure.value)
  return reason && reason !== t('client.failed') && reason !== error.value ? label + ' · ' + reason : label
})

const error = computed(() => {
  const state = errorState.value
  if (!state) return ''
  const base = state.apiError ? displayError(state.apiError) : t('client.failed')
  if (!base) return ''
  if (state.apiError && ['ACCOUNT_LOCKED','LOGIN_WAIT'].includes(state.apiError.code ?? '') && state.retryAfter !== undefined) {
    // The server has already formatted the original duration. Keep custom text, replacing just that number.
    const duration = new RegExp('(?<![0-9])' + state.apiError.retryAfterSeconds + '(?![0-9])')
    if (duration.test(base)) return base.replace(duration, String(state.retryAfter))
  }
  const attempts = state.apiError?.body.details?.remainingAttempts
  if (typeof attempts === 'number' && state.retryAfter === undefined) return base + ' ' + t('entry.attemptsLeft', { count: attempts })
  return state.retryAfter !== undefined
    ? base + t('identity.login.retryAfterSuffix', { seconds: state.retryAfter })
    : base
})

// 仅随本次登录限流提示计时。重试、切换入口、替换错误或卸载时由侦听器统一清理。
watch(errorState, (state, _, cleanup) => {
  if (!state?.retryAfter || (state.apiError?.status !== 429 && state.apiError?.body.code !== 'ACCOUNT_LOCKED')) return
  const deadline = Date.now() + state.retryAfter * 1000
  const tick = () => {
    const seconds = Math.ceil((deadline - Date.now()) / 1000)
    if (seconds > 0) state.retryAfter = seconds
    else errorState.value = null
  }
  const timer = window.setInterval(tick, 1000)
  document.addEventListener('visibilitychange', tick)
  cleanup(() => {
    window.clearInterval(timer)
    document.removeEventListener('visibilitychange', tick)
  })
  tick()
}, { flush: 'sync' })

const footerHint = computed(() => [brand.value?.copyright, brand.value?.icp].filter(Boolean).join(' · '))
const hasAnyError = computed(
  () =>
    Boolean(
      error.value ||
        fieldErrorKeys.username ||
        fieldErrorKeys.password ||
        fieldErrorKeys.captcha,
    ),
)

const background = computed(() => siteLogoUrl(brand.value?.loginBackground))
const failedBackground = ref('')

watchEffect(() => {
  if (typeof document !== 'undefined') document.title = `${t('space.login')} · ${session.brand.title}`
})

/** 清空单个字段的客户端校验提示。 */
function clearFieldError(field: FieldKey) {
  fieldErrorKeys[field] = ''
}

/** 重置全部字段级校验提示。 */
function clearFieldErrors() {
  fieldErrorKeys.username = ''
  fieldErrorKeys.password = ''
  fieldErrorKeys.captcha = ''
}

const loading = ref(false)
const controller = new AbortController()
onBeforeUnmount(() => controller.abort())
const external = computed(() => brand.value?.captchaEnabled && brand.value.captchaMode === 'TURNSTILE')
const widget = ref<InstanceType<typeof ExternalChallenge>>()
const forgot = ref(false)
const account = ref('')
const sent = ref(false)
const sending = ref(false)
const mailFailure = ref<Error>()
const recoveryInput = ref<{ focus: () => void }>()
const accountMissing = ref(false)
watch(account, () => {
  accountMissing.value = false
  mailFailure.value = undefined
})
const enterprise = computed(() => !!tenantId.value && (brand.value?.matched || !!selectedTenant.value))
async function forgotPassword() {
  if (!enterprise.value || sending.value || sent.value) return
  if (!account.value.trim()) {
    accountMissing.value = true
    recoveryInput.value?.focus()
    return
  }
  sending.value = true
  mailFailure.value = undefined
  try {
    await request('/auth/forgot',{ method:'POST', body:{ tenantId:tenantId.value, account:account.value.trim() }, signal:controller.signal })
    sent.value = true
  } catch (e) { if (!isRequestCancelled(e)) mailFailure.value = e as Error }
  finally { sending.value = false }
}
const AltchaVerificationDialog = defineAsyncComponent(() => import('../components/AltchaVerificationDialog.vue'))
const altcha = computed(() => brand.value?.captchaEnabled && brand.value.captchaMode === 'ALTCHA')
const captcha = ref<CaptchaImage & { captchaId: string; imageBase64: string; deadline: number }>()
const fetchingCode = ref(false)
const verificationOpen = ref(false)
const secondsLeft = ref(0)
const captchaTime = computed(() => t('identity.login.captchaRemaining', { seconds: secondsLeft.value }))
function updateCountdown() {
  if (!captcha.value) return
  secondsLeft.value = Math.max(0, Math.ceil((captcha.value.deadline - Date.now()) / 1000))
  if (!secondsLeft.value) {
    captcha.value = undefined
    response.value = ''
    fieldErrorKeys.captcha = 'error.CAPTCHA_EXPIRED'
  }
}
watch(captcha, (value, _, cleanup) => {
  if (!value) return
  const timer = window.setInterval(updateCountdown, 1000)
  document.addEventListener('visibilitychange', updateCountdown)
  cleanup(() => {
    window.clearInterval(timer)
    document.removeEventListener('visibilitychange', updateCountdown)
  })
  updateCountdown()
}, { flush: 'sync' })

function captchaImageFailed() {
  captcha.value = undefined
  response.value = ''
  fieldErrorKeys.captcha = 'identity.login.captchaLoadFailed'
}

async function challenge() {
  if (!brand.value?.captchaEnabled || altcha.value || fetchingCode.value) return
  if (external.value) { response.value = ''; widget.value?.start(); return }
  fetchingCode.value = true
  captchaFailure.value = undefined
  response.value = ''
  clearFieldError('captcha')
  captcha.value = undefined
  try {
    const image = await request<CaptchaImage>('/auth/captcha', { query:{tenantCode:tenantCode.value || undefined}, signal: controller.signal })
    const { captchaId, imageBase64, expiresIn } = image
    const { captchaMode } = brand.value
    if (!captchaId || !imageBase64 || !expiresIn || !Number.isFinite(expiresIn) || expiresIn <= 0 ||
        (image.mode && image.mode !== captchaMode)) return captchaImageFailed()
    const gif = captchaMode === 'ANIMATED' || captchaMode === 'ARITHMETIC'
    if (!imageBase64.startsWith(gif ? 'data:image/gif;base64,' : 'data:image/png;base64,')) return captchaImageFailed()
    captcha.value = { ...image, captchaId, imageBase64, deadline: Date.now() + expiresIn * 1000 }
  } catch (e) {
    if (controller.signal.aborted || isRequestCancelled(e)) return
    if (e instanceof ApiError) captchaFailure.value = e
    fieldErrorKeys.captcha = 'identity.login.captchaLoadFailed'
  } finally { fetchingCode.value = false }
}
async function init() {
  loading.value = true
  errorState.value = null
  try {
    await session.loadBranding(controller.signal)
    const initial = choose.value && initialCode
      ? brand.value?.tenants.find(item => item.code === initialCode) : undefined
    if (initial) await session.loadBranding(controller.signal, initial.code)
    tenantId.value = brand.value?.matched ? brand.value.tenantId ?? '' : initial?.id ?? ''
    if (!external.value) await challenge()
    if (session.epoch > 0) void loadLanguages(controller.signal,tenantId.value,false,tenantCode.value || undefined).catch(() => {})
  } catch (e) {
    if (!controller.signal.aborted && !isRequestCancelled(e)) errorState.value = { apiError: e instanceof ApiError ? e : undefined }
  }
  finally { loading.value = false }
}
async function selectTenant() {
  if (!choose.value) return
  const previous = brand.value?.tenantId
  loading.value=true
  errorState.value=null
  captcha.value=undefined
  captchaFailure.value=undefined
  response.value=''
  try {
    await session.loadBranding(controller.signal,tenantCode.value)
    void loadLanguages(controller.signal,tenantId.value,false,tenantCode.value).catch(()=>{})
    if (!external.value) await challenge()
  } catch (e) {
    if (!controller.signal.aborted) {
      tenantId.value = previous && previous !== '0' ? previous : ''
      errorState.value={apiError:e instanceof ApiError?e:undefined}
    }
  } finally { loading.value=false }
}
watch([tenantCode,tenantId],async (_,__,cleanup)=>{
  providers.value={}
  method.value=''
  directory.value=false
  if (!enterprise.value) return
  const pending=new AbortController()
  cleanup(()=>pending.abort())
  try {
    const data=await request<ProviderOptions>('/auth/providers',{query:{tenantCode:tenantCode.value || undefined},signal:pending.signal})
    if (!pending.signal.aborted && data) providers.value=data
  } catch { /* Password sign-in remains available when discovery is offline. */ }
})
watch([directory,method,tenantCode],()=>{
  verificationOpen.value=false
  errorState.value=null
  clearFieldErrors()
  response.value=''
})
// 只有用户主动切换认证方式或 LDAP 源时才清空密码，租户切换引起的认证源重载保留输入。
function selectDirectory(enabled: boolean) {
  if (directory.value === enabled) return
  password.value = ''
  directory.value = enabled
}
async function start(id:string) {
  if (busy.value) return
  busy.value=true
  try { await authorize(id,tenantCode.value || undefined,false,controller.signal) }
  catch(e) { if (!controller.signal.aborted) errorState.value={apiError:e instanceof ApiError?e:undefined} }
  finally { busy.value=false }
}
void init()
function verificationLimited(apiError: ApiError) {
  verificationOpen.value = false
  errorState.value = { apiError, retryAfter: apiError.retryAfterSeconds }
}
async function login(pass?: Pick<CaptchaPass,'captchaId'|'captchaCode'>) {
  if (pass ? !verificationOpen.value || !altcha.value || directory.value : verificationOpen.value) return
  verificationOpen.value = false
  if (busy.value || loading.value || !brand.value || (!directory.value && fetchingCode.value)) return
  if (directory.value && !providerId.value) return
  updateCountdown()
  if (!directory.value && brand.value.captchaEnabled && !external.value && !altcha.value && !captcha.value) {
    if (!fetchingCode.value) await challenge()
    captchaInput.value?.focus?.()
    return
  }
  clearFieldErrors()
  errorState.value = null
  if (!username.value.trim()) fieldErrorKeys.username = 'identity.login.enterUsername'
  if (!password.value) fieldErrorKeys.password = 'identity.login.enterPassword'
  if (!directory.value && external.value && !response.value) fieldErrorKeys.captcha = 'wave.challenge'
  else if (!directory.value && !external.value && !altcha.value && brand.value.captchaEnabled && (!captcha.value || !response.value.trim())) fieldErrorKeys.captcha = 'identity.login.captchaRequired'
  if (hasAnyError.value) {
    const target = fieldErrorKeys.username ? usernameInput :
      fieldErrorKeys.password ? passwordInput : captchaInput
    target.value?.focus?.()
    return
  }
  if (!directory.value && altcha.value && !pass) {
    verificationOpen.value = true
    return
  }
  busy.value = true
  try {
    const credentials={account:username.value.trim(),password:password.value,tenantCode:tenantCode.value || undefined}
    const user = directory.value
      ? await session.externalLogin('/auth/ldap',{...credentials,providerId:providerId.value},controller.signal,tenantId.value || undefined)
      : await session.login({
      account: username.value.trim(), password: password.value, tenantId: tenantId.value || undefined,
      ...(pass ?? (external.value ? { challengeResponse:response.value } : brand.value.captchaEnabled ? { captchaId: captcha.value?.captchaId, captchaCode: response.value.trim() } : {})),
    }, controller.signal)
    const next = route.query.next
    const safe = typeof next === 'string' && /^\/[a-z]/.test(next) && !next.includes('\\') &&
      router.resolve(next).matched.some(record => record.meta.titleKey)
    await router.replace(user.mustChangePassword ? '/account' : safe ? next : '/home')
  } catch (e) {
    if (!controller.signal.aborted && !isRequestCancelled(e)) {
      if (!brand.value) await init()
      else if (!directory.value) await challenge()
      errorState.value = e instanceof ApiError ? { apiError: e, retryAfter: e.retryAfterSeconds } : {}
    }
  } finally { busy.value = false }
}

</script>

<template>
  <div class="login-screen grid min-h-dvh text-ink" :data-theme="appearance.theme" :data-mode="appearance.mode">
    <div v-if="background && failedBackground !== background" class="login-scenery" aria-hidden="true">
      <img :key="background" :src="background" alt=""
        referrerpolicy="no-referrer" @error="failedBackground = background" />
    </div>
    <header class="login-topbar flex min-w-0 items-center justify-end px-4 sm:px-8">
      <div class="login-utilities flex items-center justify-end gap-3">
        <AppearanceControls />
        <AdaptiveSelect class="login-language" :disabled="busy" :model-value="localeState.code" :aria-label="t('common.language')" @change="selectLanguage($event,tenantId,controller.signal,tenantCode || undefined)">
          <t-option v-for="item in activeLanguages" :key="item.code" :label="item.name" :value="item.code" />
        </AdaptiveSelect>
      </div>
    </header>
    <main class="login-side grid min-w-0 place-items-center px-4 py-6">
      <div class="login-stage grid w-full min-w-0 bg-surface">
        <section class="login-intro">
          <div class="login-intro-copy">
            <h1 class="login-hero flex min-w-0"><BrandLogo v-bind="session.brand" /></h1>
            <p>{{ brand?.viceTitle?.trim() || t('identity.login.tenantArtDesc') }}</p>
          </div>
          <div class="login-artwork" aria-hidden="true">
            <svg class="login-illustration" viewBox="36 32 348 252" fill="none" focusable="false">
              <defs>
                <linearGradient id="login-art-brand" x1="0" y1="0" x2="1" y2="1">
                  <stop offset="0%" stop-color="var(--td-brand-color)" />
                  <stop offset="100%" stop-color="var(--art-mid)" />
                </linearGradient>
                <linearGradient id="login-art-base" x1="0" y1="0" x2="1" y2="1">
                  <stop offset="0%" stop-color="var(--art-pale)" />
                  <stop offset="100%" stop-color="var(--art-soft)" />
                </linearGradient>
                <filter id="login-art-shadow" x="-15%" y="-15%" width="130%" height="130%">
                  <feDropShadow dx="0" dy="10" stdDeviation="10" flood-color="var(--art-shadow)" flood-opacity="0.10"/>
                </filter>
              </defs>

              <polygon points="210,268 48,194 210,120 372,194" fill="url(#login-art-base)" />
              <polygon points="210,268 48,194 48,202 210,276" fill="var(--art-soft)" opacity="0.85" />
              <polygon points="210,268 372,194 372,202 210,276" fill="var(--td-brand-color)" opacity="0.18" />

              <path d="M129,157 L291,231 M169,139 L331,213 M129,231 L291,157 M89,213 L251,139" stroke="var(--td-brand-color)" stroke-opacity="0.12" stroke-width="1" />

              <g filter="url(#login-art-shadow)">
                <rect x="88" y="42" width="218" height="146" rx="12" fill="var(--lx-surface)" stroke="var(--art-line)" stroke-width="1.5" />
                <rect x="88" y="42" width="218" height="24" rx="12" fill="var(--art-pale)" />
                <rect x="88" y="54" width="218" height="12" fill="var(--art-pale)" />
                <circle cx="104" cy="54" r="3.5" fill="var(--td-brand-color)" opacity="0.65" />
                <circle cx="116" cy="54" r="3.5" fill="var(--art-mid)" opacity="0.45" />
                <circle cx="128" cy="54" r="3.5" fill="var(--td-brand-color)" opacity="0.25" />

                <rect x="100" y="76" width="38" height="98" rx="6" fill="var(--page)" />
                <rect x="106" y="84" width="26" height="6" rx="3" fill="url(#login-art-brand)" />
                <rect x="106" y="96" width="20" height="5" rx="2.5" fill="var(--art-line)" />
                <rect x="106" y="107" width="24" height="5" rx="2.5" fill="var(--art-line)" />
                <rect x="106" y="118" width="18" height="5" rx="2.5" fill="var(--art-line)" />
                <rect x="106" y="129" width="22" height="5" rx="2.5" fill="var(--art-line)" />

                <rect x="148" y="76" width="44" height="26" rx="6" fill="var(--art-pale)" />
                <rect x="154" y="83" width="18" height="4" rx="2" fill="var(--td-brand-color)" opacity="0.45" />
                <rect x="154" y="91" width="28" height="6" rx="3" fill="var(--td-brand-color)" />

                <rect x="198" y="76" width="44" height="26" rx="6" fill="var(--page)" stroke="var(--art-line)" />
                <rect x="204" y="83" width="16" height="4" rx="2" fill="var(--muted)" opacity="0.4" />
                <rect x="204" y="91" width="26" height="6" rx="3" fill="var(--art-mid)" />

                <rect x="248" y="76" width="46" height="26" rx="6" fill="var(--page)" stroke="var(--art-line)" />
                <rect x="254" y="83" width="20" height="4" rx="2" fill="var(--muted)" opacity="0.4" />
                <rect x="254" y="91" width="24" height="6" rx="3" fill="var(--td-success-color)" />

                <rect x="148" y="110" width="146" height="64" rx="6" fill="var(--page)" />
                <rect x="160" y="144" width="12" height="22" rx="3" fill="var(--art-soft)" />
                <rect x="179" y="132" width="12" height="34" rx="3" fill="var(--art-mid)" opacity="0.7" />
                <rect x="198" y="138" width="12" height="28" rx="3" fill="var(--art-soft)" />
                <rect x="217" y="120" width="12" height="46" rx="3" fill="url(#login-art-brand)" />
                <rect x="236" y="128" width="12" height="38" rx="3" fill="var(--art-mid)" opacity="0.8" />
                <rect x="255" y="116" width="12" height="50" rx="3" fill="url(#login-art-brand)" />
                <rect x="274" y="134" width="12" height="32" rx="3" fill="var(--art-soft)" />
                <polyline points="166,140 185,127 204,133 223,115 242,122 261,111 280,126" stroke="var(--td-success-color)" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" />
                <circle cx="223" cy="115" r="3" fill="var(--td-success-color)" />
                <circle cx="261" cy="111" r="3" fill="var(--td-success-color)" />
              </g>

              <g filter="url(#login-art-shadow)">
                <rect x="284" y="124" width="84" height="92" rx="12" fill="var(--lx-surface)" stroke="var(--art-line)" stroke-width="1.5" />
                <path d="M326 140 L348 148 V166 C348 180 338 190 326 196 C314 190 304 180 304 166 V148 L326 140 Z" fill="url(#login-art-brand)" />
                <path d="M317 167 L323 173 L336 159" stroke="#ffffff" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" />
                <rect x="304" y="203" width="44" height="5" rx="2.5" fill="var(--art-soft)" />
              </g>

              <g filter="url(#login-art-shadow)">
                <rect x="48" y="156" width="112" height="72" rx="12" fill="var(--lx-surface)" stroke="var(--art-line)" stroke-width="1.5" />
                <circle cx="74" cy="192" r="12" fill="url(#login-art-brand)" />
                <circle cx="74" cy="192" r="5" fill="#ffffff" />
                <line x1="86" y1="192" x2="108" y2="178" stroke="var(--art-mid)" stroke-width="2" />
                <line x1="86" y1="192" x2="108" y2="206" stroke="var(--art-mid)" stroke-width="2" />
                <rect x="108" y="170" width="38" height="16" rx="5" fill="var(--art-pale)" stroke="var(--td-brand-color)" stroke-opacity="0.35" />
                <rect x="108" y="198" width="38" height="16" rx="5" fill="var(--art-pale)" stroke="var(--td-brand-color)" stroke-opacity="0.35" />
              </g>
            </svg>
          </div>
        </section>
        <div class="login-panel">
          <header class="login-heading">
            <h2>{{ directory ? t('authx.directory') : isChineseLocale() ? '账号登录' : t('identity.login.submit') }}</h2>
          </header>
          <form class="login-form grid" novalidate @submit.prevent="login()">
            <div class="login-fields grid min-w-0">
              <div v-if="choose" class="login-field feedback-field">
                <label class="sr-only" for="login-tenant">{{ t('space.tenant') }}</label>
                <AdaptiveSelect id="login-tenant" v-model="tenantId" clearable value-on-clear="" size="medium" filterable
                  :prefix-icon="() => h(BuildingIcon)" :filter="matchesNamedOption" :title="relationName(tenantId, selectedTenant?.name)"
                  :disabled="busy || loading || fetchingCode" :placeholder="t('identity.login.hostHint')" :aria-label="t('space.tenant')"
                  @change="selectTenant">
                  <t-option v-for="item in brand?.tenants" :key="item.id" :value="item.id"
                    :label="relationName(item.id, item.name) || '—'" :data-code="item.code">
                    {{ relationName(item.id, item.name) || '—' }}<span v-if="item.code" class="option-code"> · {{ item.code }}</span>
                  </t-option>
                </AdaptiveSelect>
              </div>
              <section v-if="oauth.length" class="other-login" :aria-label="t('authx.other')">
                <div class="external-buttons">
                  <t-button v-for="p in oauth" :key="p.id" :disabled="busy" @click="start(p.id!)" variant="outline" theme="default">
                    <AuthProviderIcon :type="p.providerType" />{{ p.name || t('authx.'+p.providerType) }}
                  </t-button>
                </div>
                <div class="other-title">{{ t('identity.login.orPassword') }}</div>
              </section>
              <div v-if="ldap.length" class="login-method" role="group" :aria-label="t('authx.mode')">
                <t-button variant="text" :aria-pressed="!directory" :disabled="busy || fetchingCode" @click="selectDirectory(false)"><template #icon><component :is="Lock" /></template>{{ t('authx.password') }}</t-button>
                <t-button variant="text" :aria-pressed="directory" :disabled="busy || fetchingCode" @click="selectDirectory(true)">
                  <AuthProviderIcon type="LDAP" />{{ t('authx.directory') }}
                </t-button>
              </div>
              <AdaptiveSelect v-if="directory && ldap.length > 1" v-model="method" :disabled="busy" :aria-label="t('authx.select')" :placeholder="t('authx.select')" @change="password = ''">
                <t-option v-for="p in ldap" :key="p.id" :value="p.id!" :label="p.name?.trim() || '—'" />
              </AdaptiveSelect>
              <div class="login-field feedback-field" :class="{ 'has-error': fieldErrors.username }">
                <t-input
                  v-native-field="'login-username'"
                  ref="usernameInput"
                  v-model="username"
                  name="username"
                  type="text"
                  size="medium"
                  :prefix-icon="() => h(User)"
                  :placeholder="t('common.username')"
                  :maxlength="64" clearable
                  autocomplete="username"
                  required
                  aria-required="true"
                  :aria-invalid="fieldErrors.username ? 'true' : 'false'"
                  :aria-describedby="fieldErrors.username ? 'login-username-error' : undefined"
                  :disabled="busy"
                  :aria-label="t('identity.login.username')"
                  @change="clearFieldError('username')"
                />
                <Transition name="form-feedback">
                  <p v-if="fieldErrors.username" id="login-username-error" class="field-error" role="alert">
                    {{ fieldErrors.username }}
                  </p>
                </Transition>
              </div>

              <div
                class="login-field feedback-field"
                :class="{ 'has-error': fieldErrors.password }"
              >
                <t-input
                  v-native-field="'login-password'"
                  ref="passwordInput"
                  v-model="password"
                  name="password"
                  type="password"
                  size="medium"
                  :prefix-icon="() => h(Lock)"
                  :placeholder="t('identity.login.enterPassword')"
                  autocomplete="current-password"
                  :aria-label="t('identity.login.password')"
                  required
                  aria-required="true"
                  :aria-invalid="fieldErrors.password ? 'true' : 'false'"
                  :aria-describedby="fieldErrors.password ? 'login-password-error' : undefined"
                  :disabled="busy"
                  @change="clearFieldError('password')"
                />
                <Transition name="form-feedback">
                  <p v-if="fieldErrors.password" id="login-password-error" class="field-error" role="alert">
                    {{ fieldErrors.password }}
                  </p>
                </Transition>
              </div>

              <div v-if="!directory && external" class="login-field feedback-field">
                <ExternalChallenge v-if="!loading" ref="widget" :site-key="brand?.siteKey" @change="response = $event; clearFieldError('captcha')" />
                <Transition name="form-feedback">
                  <p v-if="fieldErrors.captcha" role="alert" class="field-error">{{ fieldErrors.captcha }}</p>
                </Transition>
              </div>
              <div v-else-if="!directory && !altcha && brand?.captchaEnabled" class="login-field feedback-field">
                <t-input v-native-field="'login-captcha'" ref="captchaInput" v-model="response" class="captcha-row"
                  :prefix-icon="() => h(Key)" required autocomplete="off" :disabled="busy || !captcha"
                  :placeholder="brand.captchaMode === 'ARITHMETIC' ? t('identity.login.arithmetic') : isChineseLocale() ? '验证码' : t('identity.login.captcha')"
                  :aria-label="t('identity.login.captcha')" :aria-invalid="!!fieldErrors.captcha"
                  :aria-describedby="fieldErrors.captcha ? 'captcha-error' : captcha ? 'captcha-time' : undefined"
                  @change="clearFieldError('captcha')">
                  <template #suffix>
                    <t-button class="captcha-image-btn" type="button" theme="default" variant="text"
                      :loading="fetchingCode" :disabled="busy || loading || fetchingCode" :aria-busy="fetchingCode"
                      :aria-label="t('identity.login.refreshCaptcha')"
                      :title="captcha ? t('identity.login.refreshCaptcha') + ' · ' + captchaTime : t('identity.login.refreshCaptcha')"
                      @click.stop="challenge()">
                      <template v-if="!captcha" #icon><RefreshRight /></template>
                      <img v-if="captcha" :src="captcha.imageBase64" width="140" height="50" alt="" @error="captchaImageFailed" />
                      <template v-else>{{ t(fetchingCode ? 'common.loading' : 'common.retry') }}</template>
                    </t-button>
                    <small v-if="captcha" id="captcha-time" class="sr-only" role="timer">{{ captchaTime }}</small>
                  </template>
                </t-input>
                <Transition name="form-feedback">
                  <p v-if="fieldErrors.captcha" id="captcha-error" role="alert" class="field-error">{{ fieldErrors.captcha }}</p>
                </Transition>
              </div>
            </div>
            <Transition name="form-feedback">
              <p v-if="error" class="login-alert field-error" role="alert">{{ error }}</p>
            </Transition>
            <t-button v-if="enterprise && !directory" class="login-forgot" variant="text" :disabled="busy"
              @click="account=username; sent=false; accountMissing=false; mailFailure=undefined; forgot=true">
              <template #icon><Key /></template>{{ t('wave.forgot') }}{{ isChineseLocale() ? '？' : '?' }}
            </t-button>
            <t-button v-if="!brand" class="login-submit" :loading="loading" @click="init" variant="outline" theme="default"><template #icon><component :is="RefreshRight" /></template>{{ t('common.retry') }}</t-button>
            <t-button v-else theme="primary" type="submit" class="login-submit" :loading="busy" :disabled="busy || loading || (directory ? !providerId : fetchingCode || verificationOpen)"><template #icon><component :is="Right" /></template>
              {{ t(busy ? 'identity.login.pending' : 'identity.login.submit') }}
            </t-button>
          </form>
          <AltchaVerificationDialog v-if="verificationOpen && altcha && !directory" :key="tenantId" :tenant-code="tenantCode || undefined"
            @close="verificationOpen = false" @limited="verificationLimited" @verified="login" />
          <t-dialog v-if="forgot" attach="body" placement="center" dialog-class-name="page-dialog" v-model:visible="forgot" :header="t('wave.forgot')" width="min(432px,94vw)" :close-on-overlay-click="!sending" :close-on-esc-keydown="!sending" :close-btn="!sending">
            <p v-if="sent" role="status">{{ t('wave.forgotDone') }}</p>
            <form v-else id="forgot" class="feedback-field" novalidate @submit.prevent="forgotPassword">
              <t-input v-native-field ref="recoveryInput" v-model="account" required :aria-label="t('identity.login.username')"
                :placeholder="t('identity.login.username')" :disabled="sending" :aria-invalid="accountMissing"
                :aria-describedby="accountMissing || mailFailure ? 'recover-error' : undefined" />
              <Transition name="form-feedback">
                <p v-if="accountMissing || mailFailure" id="recover-error" class="field-error" role="alert">
                  {{ accountMissing ? t('identity.login.enterUsername') : displayError(mailFailure!) }}
                </p>
              </Transition>
            </form>
            <template #footer>
              <t-button :disabled="sending" @click="forgot=false" variant="outline" theme="default"><template #icon><component :is="Close" /></template>{{ t('common.close') }}</t-button>
              <t-button v-if="!sent" theme="primary" form="forgot" type="submit" :loading="sending"><template #icon><component :is="Promotion" /></template>{{ t('wave.sendLink') }}</t-button>
            </template>
          </t-dialog>
        </div>
      </div>
    </main>
    <footer v-if="footerHint" class="login-footer">{{ footerHint }}</footer>
  </div>
</template>
<style scoped>
.external-buttons { container-type:inline-size; display:flex; flex-wrap:wrap; gap:8px; justify-content:center }
.external-buttons button { flex:1 1 26%; margin:0; min-width:0; max-width:100%; padding:8px 4px; border-radius:8px; min-height:40px; font-size:12px; white-space:normal; height:auto; line-height:1.3; overflow-wrap:anywhere }
.other-title { display:flex; align-items:center; gap:12px; font-size:12px; color:var(--lx-ink-secondary); margin-top:16px }
.other-title::before,.other-title::after { content:''; border-block-start:1px solid var(--hair); flex:1 }
.login-method { display:grid; grid-template-columns:1fr 1fr; padding:4px; border-radius:8px; background:var(--sub) }
.login-method button { margin:0; min-width:0; padding:8px; border-radius:8px; font-size:13px }
.login-method button[aria-pressed=true] { background:var(--panel); color:var(--lx-accent-text); box-shadow:0 1px 4px #0002 }
@container (max-width: 384px) {
  .external-buttons:has(> button:nth-child(4):last-child) button { flex-basis:calc(50% - 4px) }
}
.login-method :deep(button > span),.external-buttons :deep(button > span) { gap:4px }
</style>
