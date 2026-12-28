<script setup lang="ts">
import { authorize, oauthChoices } from '../oauth'
import AuthProviderIcon from '../components/AuthProviderIcon.vue'
import type { ProviderOptions } from '../../../types/v1.generated'
import ExternalChallenge from '../components/ExternalChallenge.vue'
import { PageDialog } from '../../../components/PageOverlays'
import ClearableInput from '../../../components/ClearableInput.vue'
import { computed, onBeforeUnmount, reactive, ref, watch, watchEffect } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElOption, ElAlert, ElButton, ElIcon, ElInput } from 'element-plus'
import {
  Close, Hide, Key, Lock, Promotion, RefreshRight, Right,
  User, View,
} from '@element-plus/icons-vue'
import '../../../assets/styles/login.css'
import BrandLogo from '../../../components/BrandLogo.vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { localeState, t } from '../../localization/locale'
import { activeLanguages, loadLanguages, selectLanguage } from '../../localization/activeLanguages'
import SlideVerificationDialog from '../components/SlideVerificationDialog.vue'
import type { CaptchaImage, CaptchaPass } from '../../../types/v1.generated'
import { appearance } from '../../../appearance/useAppearance'
import AppearanceControls from '../../../components/AppearanceControls.vue'
import { useSessionStore } from '../stores/sessionStore'
import { siteLogoUrl, ApiError, displayError, isRequestCancelled, request } from '../../../utils/apiClient'

type FieldKey = 'tenantId' | 'username' | 'password' | 'captcha'

const route = useRoute()
const router = useRouter()
const session = useSessionStore()
const brand = computed(() => session.branding && { ...session.branding, ...session.brand })
const choose = computed(() => brand.value?.allowTenantSelect && !brand.value.matched)

const tenantId = ref('')
const initialCode = typeof route.query.tenantCode === 'string' ? route.query.tenantCode.trim() : undefined
const tenantCode = computed(()=>choose.value ? brand.value?.tenants?.find(item=>item.id===tenantId.value)?.code : brand.value?.code || initialCode)
const providers = ref<ProviderOptions>({})
const ldap = computed(()=>providers.value.providers?.filter(p=>p.providerType==='LDAP') ?? [])
const oauth = computed(()=>oauthChoices(providers.value.providers ?? []))
const method = ref('')
const directory = ref(false)
const providerId = computed(()=>ldap.value.length === 1 ? ldap.value[0].id : method.value)
const username = ref('')
const password = ref('')
const passwordVisible = ref(false)
const response = ref('')
const errorState = ref<{ apiError?: ApiError; retryAfter?: number } | null>(null)
const captchaFailure = ref<ApiError>()
const busy = ref(false)
const tenantIdInput = ref<{ focus?: () => void; $el?: HTMLElement }>()
const usernameInput = ref<{ focus?: () => void; $el?: HTMLElement }>()
const passwordInput = ref<{ focus?: () => void; $el?: HTMLElement }>()
const captchaInput = ref<{ focus?: () => void; $el?: HTMLElement }>()
const fieldErrorKeys = reactive<Record<FieldKey, string>>({
  tenantId: '',
  username: '',
  password: '',
  captcha: '',
})


/** 字段级与页内错误均按翻译键实时派生，切换界面语言时现有错误提示即时刷新。 */
const fieldErrors = computed<Record<FieldKey, string>>(() => ({
  tenantId: fieldErrorKeys.tenantId ? t(fieldErrorKeys.tenantId) : '',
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
        fieldErrorKeys.tenantId ||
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
  fieldErrorKeys.tenantId = ''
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
const enterprise = computed(() => {
  const target = brand.value?.matched ? brand.value : brand.value?.tenants?.find(row => row.id === tenantId.value)
  return !!tenantId.value && !!target && target.isPlatform === false
})
async function forgotPassword() {
  if (!enterprise.value || !account.value.trim() || sending.value || sent.value) return
  sending.value = true
  mailFailure.value = undefined
  try {
    await request('/auth/forgot',{ method:'POST', body:{ tenantId:tenantId.value, account:account.value.trim() }, signal:controller.signal })
    sent.value = true
  } catch (e) { if (!isRequestCancelled(e)) mailFailure.value = e as Error }
  finally { sending.value = false }
}
const slide = computed(() => brand.value?.captchaEnabled && brand.value.captchaMode === 'SLIDE')
const captcha = ref<CaptchaImage & { captchaId: string; imageBase64: string; deadline: number }>()
const fetchingCode = ref(false)
const slideOpen = ref(false)
const secondsLeft = ref(0)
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
  if (!brand.value?.captchaEnabled || slide.value || fetchingCode.value) return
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
    await session.loadBranding(controller.signal,initialCode)
    tenantId.value = brand.value?.matched || initialCode ? brand.value?.tenantId ?? '' : ''
    if (!external.value) await challenge()
    if (session.epoch > 0) void loadLanguages(controller.signal,tenantId.value,false,tenantCode.value || undefined).catch(() => {})
  } catch (e) {
    if (!controller.signal.aborted && !isRequestCancelled(e)) errorState.value = { apiError: e instanceof ApiError ? e : undefined }
  }
  finally { loading.value = false }
}
async function selectTenant() {
  clearFieldError('tenantId')
  if (!choose.value || !tenantCode.value) return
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
      tenantId.value=''
      errorState.value={apiError:e instanceof ApiError?e:undefined}
    }
  } finally { loading.value=false }
}
watch([tenantCode,()=>choose.value ? tenantId.value : brand.value?.tenantId,()=>!!brand.value],async (_,__,cleanup)=>{
  providers.value={}
  method.value=''
  directory.value=false
  if (!brand.value || (choose.value && (!tenantId.value || !tenantCode.value))) return
  const pending=new AbortController()
  cleanup(()=>pending.abort())
  try {
    const data=await request<ProviderOptions>('/auth/providers',{query:{tenantCode:tenantCode.value || undefined},signal:pending.signal})
    if (!pending.signal.aborted && data) providers.value=data
  } catch { /* Password sign-in remains available when discovery is offline. */ }
})
watch([directory,method,tenantCode],()=>{
  slideOpen.value=false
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
async function login(pass?: CaptchaPass) {
  if (slideOpen.value && !pass) return
  slideOpen.value = false
  if (busy.value || loading.value || !brand.value || (!directory.value && fetchingCode.value)) return
  if (directory.value && !providerId.value) return
  updateCountdown()
  if (!directory.value && brand.value.captchaEnabled && !external.value && !slide.value && !captcha.value) {
    if (!fetchingCode.value) await challenge()
    captchaInput.value?.focus?.()
    return
  }
  clearFieldErrors()
  errorState.value = null
  if (choose.value && !tenantId.value) fieldErrorKeys.tenantId = 'space.selectTenant'
  if (!username.value.trim()) fieldErrorKeys.username = 'identity.login.enterUsername'
  if (!password.value) fieldErrorKeys.password = 'identity.login.enterPassword'
  if (!directory.value && external.value && !response.value) fieldErrorKeys.captcha = 'wave.challenge'
  else if (!directory.value && !external.value && !slide.value && brand.value.captchaEnabled && (!captcha.value || !response.value.trim())) fieldErrorKeys.captcha = 'identity.login.captchaRequired'
  if (hasAnyError.value) {
    const target = fieldErrorKeys.tenantId ? tenantIdInput : fieldErrorKeys.username ? usernameInput :
      fieldErrorKeys.password ? passwordInput : captchaInput
    target.value?.focus?.()
    return
  }
  if (!directory.value && slide.value && !pass) {
    slideOpen.value = true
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
  <div class="login-screen" :data-theme="appearance.theme" :data-mode="appearance.mode">
    <div class="login-scenery" aria-hidden="true">
      <img v-if="background && failedBackground !== background" :key="background" :src="background" alt=""
        referrerpolicy="no-referrer" @error="failedBackground = background" />
      <svg v-else class="login-hills" viewBox="0 0 1440 180" preserveAspectRatio="none" aria-hidden="true">
        <!-- 每条轮廓连续绘制两个等宽周期，平移一个视口后首尾重合。 -->
        <path fill="var(--hill-1)" d="M0 103 c210 -50 420 45 720 0 s510 50 720 0 420 45 720 0 510 50 720 0 V180 H0 Z" />
        <path fill="var(--hill-2)" d="M0 124 c240 -36 560 34 820 0 s380 36 620 0 560 34 820 0 380 36 620 0 V180 H0 Z" />
        <path fill="var(--hill-3)" d="M0 144 c230 -28 600 24 900 0 s310 28 540 0 600 24 900 0 310 28 540 0 V180 H0 Z" />
        <path fill="var(--hill-acc)" d="M0 148 c210 -25 700 40 1020 0 s210 25 420 0 700 40 1020 0 210 25 420 0 V180 H0 Z" />
      </svg>
    </div>
    <header class="login-topbar">
        <h1 class="login-hero"><BrandLogo v-bind="session.brand" /></h1>
        <div class="login-utilities">
          <AppearanceControls />
          <AdaptiveSelect style="width:110px" :disabled="busy" :model-value="localeState.code" :aria-label="t('common.language')" @change="selectLanguage($event,tenantId,controller.signal,tenantCode || undefined)">
            <el-option v-for="item in activeLanguages" :key="item.code" :label="item.name" :value="item.code" />
          </AdaptiveSelect>
        </div>
      </header>

    <main class="login-side">
      <div class="login-stage">
        <header class="login-welcome">
          <BrandLogo compact v-bind="session.brand" />
          <h2>{{ t('identity.login.welcome') }}</h2>
          <p class="login-subtitle">{{ brand?.viceTitle?.trim() || t('identity.login.continue', { title:session.brand.title }) }}</p>
        </header>
        <form class="login-form" novalidate @submit.prevent="login()">
          <div class="login-fields">
            <div v-if="choose" class="login-field">
              <label for="login-tenant">{{ t('space.tenant') }}</label>
              <AdaptiveSelect id="login-tenant" v-model="tenantId" ref="tenantIdInput" size="large" filterable
                :disabled="busy || loading || fetchingCode" :placeholder="t('space.selectTenant')" :aria-label="t('space.tenant')"
                @change="selectTenant">
                <el-option v-for="item in brand?.tenants" :key="item.id" :value="item.id" :label="item.name + ' · ' + item.code" />
              </AdaptiveSelect>
              <Transition name="form-feedback">
                <p v-if="fieldErrors.tenantId" class="field-error" role="alert">{{ fieldErrors.tenantId }}</p>
              </Transition>
            </div>
            <section v-if="oauth.length" class="other-login" :aria-label="t('authx.other')">
              <div class="external-buttons">
                <el-button v-for="p in oauth" :key="p.id" :disabled="busy" @click="start(p.id!)">
                  <AuthProviderIcon :type="p.providerType" />{{ p.name || t('authx.'+p.providerType) }}
                </el-button>
              </div>
              <div class="other-title">{{ t('identity.login.orPassword') }}</div>
            </section>
            <div v-if="ldap.length" class="login-method" role="group" :aria-label="t('authx.mode')">
              <el-button text :icon="Lock" :aria-pressed="!directory" :disabled="busy || fetchingCode" @click="selectDirectory(false)">{{ t('authx.password') }}</el-button>
              <el-button text :aria-pressed="directory" :disabled="busy || fetchingCode" @click="selectDirectory(true)">
                <AuthProviderIcon type="LDAP" />{{ t('authx.directory') }}
              </el-button>
            </div>
            <AdaptiveSelect v-if="directory && ldap.length > 1" v-model="method" :disabled="busy" :aria-label="t('authx.select')" :placeholder="t('authx.select')" @change="password = ''">
              <el-option v-for="p in ldap" :key="p.id" :value="p.id!" :label="p.name || p.code!" />
            </AdaptiveSelect>
            <div class="login-field" :class="{ 'has-error': fieldErrors.username }">
              <label for="login-username">{{ t('identity.login.username') }}</label>
              <ClearableInput
                id="login-username"
                ref="usernameInput"
                v-model="username"
                name="username"
                type="text"
                size="large"
                :prefix-icon="User"
                :placeholder="t('identity.login.enterUsername')"
                maxlength="64"
                autocomplete="username"
                required
                aria-required="true"
                :aria-invalid="fieldErrors.username ? 'true' : 'false'"
                :aria-describedby="fieldErrors.username ? 'login-username-error' : undefined"
                :disabled="busy"
                :aria-label="t('identity.login.username')"
                @input="clearFieldError('username')"
              />
              <Transition name="form-feedback">
                <p v-if="fieldErrors.username" id="login-username-error" class="field-error" role="alert">
                  {{ fieldErrors.username }}
                </p>
              </Transition>
            </div>

            <div
              class="login-field"
              :class="{ 'has-error': fieldErrors.password }"
            >
              <div class="login-label-row">
                <label for="login-password">{{ t('identity.login.password') }}</label>
              </div>
              <el-input
                id="login-password"
                ref="passwordInput"
                v-model="password"
                name="password"
                :type="passwordVisible ? 'text' : 'password'"
                size="large"
                :prefix-icon="Lock"
                :placeholder="t('identity.login.enterTenantPassword')"
                autocomplete="current-password"
                required
                aria-required="true"
                :aria-invalid="fieldErrors.password ? 'true' : 'false'"
                :aria-describedby="fieldErrors.password ? 'login-password-error' : undefined"
                :disabled="busy"
                @input="clearFieldError('password')"
              >
                <template #suffix>
                  <button
                    type="button"
                    class="password-toggle-btn"
                    :class="{ 'is-visible': passwordVisible }"
                    :aria-label="t(passwordVisible ? 'identity.login.hidePassword' : 'identity.login.showPassword')"
                    :title="t(passwordVisible ? 'identity.login.hidePassword' : 'identity.login.showPassword')"
                    :aria-pressed="passwordVisible"
                    :disabled="busy"
                    @mousedown.prevent
                    @click="passwordVisible = !passwordVisible"
                  >
                    <el-icon aria-hidden="true">
                      <Hide v-if="passwordVisible" />
                      <View v-else />
                    </el-icon>
                  </button>
                </template>
              </el-input>
              <Transition name="form-feedback">
                <p v-if="fieldErrors.password" id="login-password-error" class="field-error" role="alert">
                  {{ fieldErrors.password }}
                </p>
              </Transition>
            </div>

            <template v-if="!directory && external">
              <ExternalChallenge v-if="!loading" ref="widget" :site-key="brand?.siteKey" @change="response = $event; clearFieldError('captcha')" />
              <Transition name="form-feedback">
                <p v-if="fieldErrors.captcha" role="alert" class="field-error">{{ fieldErrors.captcha }}</p>
              </Transition>
            </template>
            <div v-else-if="!directory && !slide && brand?.captchaEnabled" class="login-field">
              <div class="login-label-row">
                <label for="login-captcha">{{ t('identity.login.captcha') }}</label>
                <small v-if="captcha" id="captcha-time" role="timer">{{ t('identity.login.captchaRemaining', { seconds: secondsLeft }) }}</small>
              </div>
              <div class="captcha-row">
                <el-input id="login-captcha" ref="captchaInput" v-model="response" :prefix-icon="Key" required
                  :disabled="busy || !captcha" :placeholder="t(brand.captchaMode === 'ARITHMETIC' ? 'identity.login.arithmetic' : 'identity.login.enterCaptcha')" autocomplete="off"
                  :aria-describedby="fieldErrors.captcha ? 'captcha-error' : captcha ? 'captcha-time' : undefined"
                  :aria-invalid="!!fieldErrors.captcha" @input="clearFieldError('captcha')"
                  />
                <el-button :icon="captcha ? undefined : RefreshRight" class="captcha-image-btn" :loading="fetchingCode" :disabled="busy || loading"
                  :aria-busy="fetchingCode" native-type="button"
                  :aria-label="t('identity.login.refreshCaptcha')" :title="t('identity.login.refreshCaptcha')" @click="challenge()">
                  <img v-if="captcha" :src="captcha.imageBase64" width="140" height="50" alt="" @error="captchaImageFailed" />
                  <template v-else>{{ t(fetchingCode ? 'common.loading' : 'common.retry') }}</template>
                </el-button>
              </div>
              <Transition name="form-feedback">
                <p v-if="fieldErrors.captcha" id="captcha-error" role="alert" class="field-error">{{ fieldErrors.captcha }}</p>
              </Transition>
            </div>
          </div>
          <el-button :icon="Key" v-if="enterprise && !directory" class="login-forgot" link :disabled="busy" @click="account=username; sent=false; mailFailure=undefined; forgot=true">{{ t('wave.forgot') }}</el-button>
          <Transition name="form-feedback">
            <el-alert v-if="error"  class="login-alert" :title="error" type="error" :closable="false" show-icon />
          </Transition>
          <el-button :icon="RefreshRight" v-if="!brand" class="login-submit" :loading="loading" @click="init">{{ t('common.retry') }}</el-button>
          <el-button :icon="Right" v-else type="primary" native-type="submit" class="login-submit" :loading="busy" :disabled="busy || loading || (directory ? !providerId : fetchingCode || slideOpen)">
            {{ t(busy ? 'identity.login.pending' : 'identity.login.submit') }}
          </el-button>
        </form>
        <SlideVerificationDialog v-if="slideOpen && slide && !directory" :tenant-code="tenantCode || undefined"
          @close="slideOpen = false" @verified="login" />
        <PageDialog v-if="forgot" append-to-body v-model="forgot" :title="t('wave.forgot')" width="min(430px,94vw)" :before-close="done => !sending && done()">
          <p v-if="sent" role="status">{{ t('wave.forgotDone') }}</p>
          <form v-else id="forgot" @submit.prevent="forgotPassword">
            <el-input v-model="account" required :aria-label="t('identity.login.username')" :placeholder="t('identity.login.username')" :disabled="sending" />
            <Transition name="form-feedback"><p v-if="mailFailure" role="alert">{{ displayError(mailFailure) }}</p></Transition>
          </form>
          <template #footer>
            <el-button :icon="Close" :disabled="sending" @click="forgot=false">{{ t('common.close') }}</el-button>
            <el-button :icon="Promotion" v-if="!sent" type="primary" form="forgot" native-type="submit" :loading="sending">{{ t('wave.sendLink') }}</el-button>
          </template>
        </PageDialog>
      </div>
    </main>
    <footer v-if="footerHint" class="login-footer">{{ footerHint }}</footer>
  </div>
</template>
<style scoped>
.external-buttons { container-type:inline-size; display:flex; flex-wrap:wrap; gap:8px; justify-content:center }
.external-buttons button { flex:1 1 26%; margin:0; min-width:0; max-width:100%; padding:8px 4px; border-radius:10px; min-height:38px; font-size:12px; white-space:normal; height:auto; line-height:1.3; overflow-wrap:anywhere }
.other-title { display:flex; align-items:center; gap:12px; font-size:12px; color:var(--lx-ink-secondary); margin-top:14px }
.other-title::before,.other-title::after { content:''; height:1px; background:var(--el-border-color); flex:1 }
.login-method { display:grid; grid-template-columns:1fr 1fr; padding:3px; border-radius:10px; background:var(--el-fill-color) }
.login-method button { margin:0; min-width:0; padding:6px; border-radius:8px; font-size:13px }
.login-method button[aria-pressed=true] { background:var(--el-bg-color); color:var(--lx-accent-text); box-shadow:0 1px 4px #0002 }
@container (max-width: 382px) {
  .external-buttons:has(> button:nth-child(4):last-child) button { flex-basis:calc(50% - 4px) }
}
.login-method :deep(button > span),.external-buttons :deep(button > span) { gap:4px }
#captcha-time { color:var(--lx-ink); font-variant-numeric:tabular-nums }
.login-label-row { flex-wrap:wrap; row-gap:2px }
</style>
