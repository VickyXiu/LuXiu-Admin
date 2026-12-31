import { onScopeDispose, shallowRef } from 'vue'
import { useEventListener } from '@vueuse/core'
import { ApiError, request } from '../../../utils/apiClient'
import { relationName } from '../../../utils/displayFormatters'
import type {
  CallbackResult, LoginRequest, SelectTenantRequest, SignInResult, VerifyTotpRequest,
} from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import type { Identity } from './sessionStore'

const stepDuration = 120_000

type Credentials = Pick<LoginRequest, 'captchaId' | 'captchaCode' | 'challengeResponse'> & { account: string; password: string }
type Response = SignInResult | CallbackResult
type Signed = { accessToken: string; refreshToken: string; user: Identity }
export type LoginStep = { kind: 'tenant'; names: string[] } | { kind: 'totp' }
type Pending =
  | { kind: 'tenant'; token: string; ids: string[] }
  | { kind: 'totp'; token: string; expected?: string }

// 凭证和候选 ID 仅留在会话闭包中。组件及可序列化的 Pinia 状态只接收步骤和名称。
export function useSignIn(install: (ticket: Signed, expected?: string) => Promise<Identity>) {
  const loginStep = shallowRef<LoginStep>()
  const signInFailure = shallowRef('')
  let pending: Pending | undefined
  let expiresAt = 0
  let expiry: ReturnType<typeof setTimeout> | undefined
  let generation = 0

  function discard() {
    clearTimeout(expiry)
    pending = undefined
    expiresAt = 0
  }
  function cancelSignIn() {
    generation++
    discard()
    loginStep.value = undefined
    signInFailure.value = ''
  }
  onScopeDispose(cancelSignIn)
  function expire() {
    cancelSignIn()
    signInFailure.value = 'identity.login.restartVerification'
  }
  // 后台标签页的定时器可能被浏览器暂停，回到前台时重新核对截止时间。
  useEventListener(document, 'visibilitychange', () => {
    if (pending && Date.now() >= expiresAt) expire()
  })
  function waitFor(step: LoginStep, credential: Pending) {
    pending = credential
    loginStep.value = step
    expiresAt = Date.now() + stepDuration
    expiry = setTimeout(expire, stepDuration)
  }

  async function exchange(path: string, body: unknown, signal?: AbortSignal, expected?: string) {
    const attempt = generation
    const result = await request<Response>(path, { method: 'POST', body, signal, anonymous: true })
    if (signal?.aborted || attempt !== generation) throw new DOMException('Cancelled', 'AbortError')
    if (!result || ('bound' in result && result.bound)) throw new Error(t('authx.invalid'))
    if ('requiresTenantSelection' in result && result.requiresTenantSelection) {
      const choices = result.tenantChoices
      if (!result.selectionToken?.trim() || !choices?.length || choices.some(c => typeof c?.tenantId !== 'string' || !c.tenantId)) {
        throw new Error(t('client.failed'))
      }
      const names = choices.map(c => relationName(c.tenantId, c.name) || (c.tenantId === '0' ? t('identity.login.systemWorkspace') : '—'))
      waitFor({ kind: 'tenant', names }, { kind: 'tenant', token: result.selectionToken, ids: choices.map(c => c.tenantId) })
      return
    }
    if (result.requiresTwoFactor) {
      if (!result.twoFactorToken?.trim()) throw new Error(t('client.failed'))
      waitFor({ kind: 'totp' }, { kind: 'totp', token: result.twoFactorToken, expected })
      return
    }
    const { accessToken, refreshToken, user } = result
    if (!accessToken?.trim() || !refreshToken?.trim() || !user?.userId || !user.tenantId ||
        user.tenant?.id !== user.tenantId || (expected && expected !== user.tenantId)) throw new Error(t('client.failed'))
    const identity = await install({ accessToken, refreshToken, user: user as Identity }, expected)
    if (signal?.aborted || attempt !== generation) throw new DOMException('Cancelled', 'AbortError')
    cancelSignIn()
    return identity
  }

  function login({ account, password, captchaId, captchaCode, challengeResponse }: Credentials, signal?: AbortSignal) {
    cancelSignIn()
    return exchange('/auth/login', { account, password, captchaId, captchaCode, challengeResponse }, signal)
  }
  function externalLogin(path: string, body: unknown, signal?: AbortSignal) {
    cancelSignIn()
    return exchange(path, body, signal)
  }
  async function continueSignIn(value: number | string, signal?: AbortSignal) {
    const current = pending
    if (!current) return
    if (Date.now() >= expiresAt) return expire()
    // 服务端在校验前即消费凭证。发出请求前先取走，重复点击和失败均不能复用。
    discard()
    const attempt = generation
    try {
      if (current.kind === 'tenant' && typeof value === 'number' && current.ids[value]) {
        const body: SelectTenantRequest = { selectionToken: current.token, tenantId: current.ids[value] }
        return await exchange('/auth/login/select-tenant', body, signal, body.tenantId)
      }
      if (current.kind === 'totp' && typeof value === 'string' && /^[0-9]{6}$/.test(value)) {
        const body: VerifyTotpRequest = { twoFactorToken: current.token, code: value }
        return await exchange('/auth/login/verify-totp', body, signal, current.expected)
      }
      expire()
    } catch (error) {
      if (generation === attempt) {
        cancelSignIn()
        if (signal?.aborted) return
        signInFailure.value = current.kind === 'totp' && error instanceof ApiError && error.body.details?.reason === 'TOTP_INVALID'
          ? 'identity.login.invalidAuthenticatorCode' : 'identity.login.restartVerification'
      }
    }
  }
  return { loginStep, signInFailure, login, externalLogin, continueSignIn, cancelSignIn }
}
