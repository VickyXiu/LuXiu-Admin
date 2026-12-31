import createClient, { type Client, type Middleware } from 'openapi-fetch'
import { isCancelledError } from '@tanstack/vue-query'
import { resetQueries } from './queryClient'
import { shallowRef } from 'vue'
import type { paths } from '../types/v1.generated'
import { apiConfigFiles, resolveApiConfigFile } from '../config/apiConfigFiles'
import { mergePagination, publicMeta } from '../config/runtimeLimits'
import type { ApiErrorBody, PageResponse, Realm, Row } from '../types/apiTypes'
import { isChineseLocale, t, localeState } from '../modules/configuration/composables/messageStore'

export type { PageResponse, Realm, Row } from '../types/apiTypes'

declare global {
  const __LUXIU_CONFIG_LOAD_TIMEOUT_MS__: number
  const __LUXIU_NOTIFICATION_POLL_MS__: number
  const __LUXIU_PENDING_SNOOZE_MS__: number
  const __LUXIU_RECONNECT_INITIAL_MS__: number
  const __LUXIU_HUB_RECONNECT_MAX_MS__: number
  const __LUXIU_SSE_RECONNECT_MAX_MS__: number
  const __LUXIU_METRICS_REFRESH_SECONDS__: number
}

/** 固定失败时的网络状态，文案在读取错误时才按当前语言解析。 */
function failureKey(status: number) {
  switch (status) {
    case 0: return globalThis.navigator?.onLine === false ? 'client.offline' : 'client.unreachable'
    case 502:
    case 503: return 'client.unreachable'
    case 408:
    case 504: return 'client.responseTimeout'
    case 500: return 'client.serverError'
  }
}

/** 优先保留同语种业务译文。代理和内部错误不直接展示响应中的诊断信息。 */
export function resolveApiErrorMessage(body: ApiErrorBody, language?: string | null, fallbackKey?: string): string {
  const code = body.code
  const translated = code ? t('error.' + code, body.details ?? {}, '') : ''
  const fallback = t(fallbackKey ?? 'client.failed')
  if (fallbackKey && (!translated || code === 'INTERNAL_ERROR')) return fallback
  const message = typeof body.message === 'string' ? body.message.trim() : ''
  const safe = message && !/<[!/?a-z]|[\r\n]\s*at\s|\w+(?:Exception|Error):|ECONN|ETIMEDOUT|ENOTFOUND|EAI_AGAIN/i.test(message)
  const matches = language ? language.toLowerCase() === localeState.code.toLowerCase() : isChineseLocale()
  if (safe && matches) return message
  if (translated && !/\{[\w.-]+\}/.test(translated)) return translated
  return safe && !language && !/[\u3400-\u9fff]/.test(message) ? message : fallback
}

export class ApiError extends Error {
  readonly retryAfterSeconds?: number
  private readonly fallbackKey?: string

  /**
   * 封装请求失败时可供业务组件判别的状态和详情，并统一缺省错误提示。
   *
   * @param status HTTP 状态码，网络请求未建立时为 0
   * @param body 接口错误体，包含可供调用方展示的消息及可选错误码
   * @param retryAfter 仅在错误体未提供有效秒数时使用响应头
   */
  constructor(
    readonly status: number,
    readonly body: ApiErrorBody,
    retryAfter?: string | null,
    readonly language?: string | null,
  ) {
    super()
    if (body.code !== 'API_CONFIGURATION_INVALID') this.fallbackKey = failureKey(status)
    // Retry-After permits either delay-seconds or an HTTP date.
    const delay = retryAfter?.trim().endsWith(' GMT')
      ? Math.max(0, Math.ceil((Date.parse(retryAfter) - Date.now()) / 1000)) : retryAfter
    const candidates = status === 429 ? [body.details?.retryAfter, body.retryAfter, delay] : [body.details?.retryAfter]
    for (const raw of candidates) {
      const seconds = typeof raw === 'string' && /^\d+$/.test(raw.trim()) ? Number(raw) : raw
      if (typeof seconds === 'number' && seconds >= 0 && Number.isSafeInteger(seconds) &&
          Number.isSafeInteger(Date.now() + seconds * 1000)) {
        this.retryAfterSeconds = seconds
        break
      }
    }
  }
  override get message() {
    return resolveApiErrorMessage(this.body, this.language, this.fallbackKey)
  }
  /**
   * 暴露后端业务错误码，供登录页识别验证码、等待和锁定等分支。
   *
   * @returns 后端错误体中的 code 字段，未提供时为 undefined
   */
  get code() {
    return this.body.code
  }
}

/** 界面可能先收到业务错误，稍后才收到语言包。保留原始错误，渲染时按当前语种解析。 */
export function displayError(error: string | Error) {
  if (isRequestCancelled(error)) return ''
  return typeof error === 'string' ? error : error.message
}

export function isRequestCancelled(error: unknown) {
  return isCancelledError(error) || (error as { name?: string } | null)?.name === 'AbortError'
}

function transportError(error: unknown, signal?: AbortSignal) {
  const cause = signal?.aborted ? signal.reason : error
  if ((cause as { name?: string } | null)?.name === 'TimeoutError') return new ApiError(408, {})
  if (signal?.aborted || isRequestCancelled(cause)) return new DOMException('', 'AbortError')
  return new ApiError(0, {})
}

let apiConfiguration: {
  challengeScript?: string
  endpoint: string
  error: string
  pagination?: { defaultSize: number; maxSize: number; sizes: number[]; tenantSearchSize: number; workbenchRecentSize: number }
} = { endpoint: '', get error() { return t('client.unconfigured') } }

/** 从公开的 env 文件读取指定的运行配置项。 */
function parseEnvironmentValue(text: string, name: string) {
  const pattern = new RegExp(String.raw`^[ \t]*${name}[ \t]*=[ \t]*(?:"([^"\r\n]*)"|'([^'\r\n]*)'|([^#\r\n]*))`, 'm')
  const entry = text.match(pattern)
  return (entry?.[1] ?? entry?.[2] ?? entry?.[3])?.trim()
}

/** 启动时合并公共与当前环境的 API 地址，并限时读取。取消或超时会释放两份请求。 */
export async function loadApiConfiguration(signal?: AbortSignal, timeoutMs = __LUXIU_CONFIG_LOAD_TIMEOUT_MS__) {
  const commonFile = `config/${apiConfigFiles.common}`
  const environmentFile = `config/${resolveApiConfigFile(import.meta.env.MODE, mode => t('startup.mode', { mode }))}`
  apiConfiguration = {
    endpoint: '',
    error: t('client.endpoint', { common: commonFile, environment: environmentFile }),
  }
  const controller = new AbortController()
  const cancel = () => controller.abort(signal?.reason)
  signal?.addEventListener('abort', cancel, { once: true })
  if (signal?.aborted) cancel()
  const timer = setTimeout(() => controller.abort(new DOMException('', 'TimeoutError')), timeoutMs)
  try {
    const [common, current] = await Promise.all([
      fetch(import.meta.env.BASE_URL + commonFile, { cache: 'no-cache', signal: controller.signal }),
      fetch(import.meta.env.BASE_URL + environmentFile, { cache: 'no-cache', signal: controller.signal }),
    ])
    for (const response of [common, current]) {
      if (!response.ok || response.headers.get('Content-Type')?.includes('text/html')) {
        if (failureKey(response.status)) apiConfiguration.error = new ApiError(response.status, {}).message
        return
      }
    }

    const [commonText, currentText] = await Promise.all([common.text(), current.text()])
    const read = (name: string) => parseEnvironmentValue(currentText, name) ?? parseEnvironmentValue(commonText, name)
    const value = read('API_BASE_URL') ?? ''
    const defaultSize = Number(read('PAGE_DEFAULT_SIZE'))
    const maxSize = Number(read('PAGE_MAX_SIZE'))
    const tenantSearchSize = Number(read('TENANT_SEARCH_SIZE'))
    const workbenchRecentSize = Number(read('WORKBENCH_RECENT_SIZE'))
    const sizes = (read('PAGE_SIZE_OPTIONS') ?? '').split(',').map(Number)
    if (!Number.isSafeInteger(maxSize) || maxSize < 1 ||
        sizes.some((size) => !Number.isInteger(size) || size < 1 || size > maxSize) || !sizes.includes(defaultSize)) {
      apiConfiguration.error = t('client.pagination')
      return
    }
    if ([tenantSearchSize, workbenchRecentSize].some((size) => !Number.isSafeInteger(size) || size < 1)) {
      apiConfiguration.error = t('client.searchLimits')
      return
    }
    const settings = {
      challengeScript: read('TURNSTILE_SCRIPT_URL'),
      pagination: { defaultSize, maxSize, sizes: [...new Set(sizes)], tenantSearchSize, workbenchRecentSize },
    }
    if (value === '/api') {
      apiConfiguration = { endpoint: value, error: '', ...settings }
      return
    }

    if (!URL.canParse(value)) return
    const endpoint = new URL(value)
    if (['http:', 'https:'].includes(endpoint.protocol) && !endpoint.search && !endpoint.hash) {
      apiConfiguration = { endpoint: endpoint.href.replace(/\/+$/, '') + '/api', error: '', ...settings }
    }
  } catch (error) {
    const failure = transportError(error, controller.signal)
    apiConfiguration.error = isRequestCancelled(failure) ? t('client.cancelled') : failure.message
  } finally {
    clearTimeout(timer)
    signal?.removeEventListener('abort', cancel)
    if (apiConfiguration.error) controller.abort()
  }
}

/** 返回本次页面启动时已校验的 API 地址和配置提示。 */
/** Public brand asset paths follow the API host when the frontend and API are served separately. */
export function siteLogoUrl(path?: string | null) {
  if (path?.startsWith('/api/v1/site-settings/logo/') || path?.startsWith('/api/v1/site-settings/login-background/')) return (apiConfiguration.endpoint || '/api') + path.slice(4)
  return path && /^(?:https?:\/\/|\/(?![\\/]))/i.test(path) ? path : ''
}

export function readApiConfiguration() {
  return apiConfiguration
}

/** 独立分页只复用部署候选值。避免候选先被公共上限裁掉，再合入更大的报表上限。 */
export function readPaginationConfiguration(overrides?: { defaultSize?: number; maxSize?: number }) {
  const base = apiConfiguration.pagination
  if (!base) throw new Error(t('client.paginationMissing'))
  const preferred = overrides?.defaultSize ?? publicMeta.value.paginationDefaultSize
  const maximum = overrides?.maxSize ?? publicMeta.value.paginationMaxSize
  if (preferred == null && maximum == null) return base
  return { ...base, ...mergePagination(base, preferred, maximum) }
}

/**
 * 按当前服务单页上限读取接口目录或首页记录，直到读完或达到展示条数。
 * @param fetchPage 按页码和单页容量请求同一列表的函数
 * @param limit 首页等场景需要的展示条数，省略时读取全部记录
 * @param maxSize 全量读取的批大小上限，v1 使用当前会话的上限
 * @returns 按接口原有顺序收集的记录
 */
export async function collectPaginatedItems<T>(
  fetchPage: (page: number, pageSize: number) => Promise<PageResponse<T>>,
  limit?: number,
  maxSize = readPaginationConfiguration().maxSize,
): Promise<T[]> {
  if (limit === 0) return []
  const pageSize = limit === undefined ? maxSize : Math.min(limit, maxSize)
  const items: T[] = []
  for (let page = 1; ; page++) {
    const result = await fetchPage(page, pageSize)
    for (const item of result.items) items.push(item)
    if (limit !== undefined && items.length >= limit) return items.slice(0, limit)
    if (result.items.length === 0 || items.length >= result.total) return items
  }
}

interface Options {
  signal?: AbortSignal
  keepalive?: boolean
  method?: string
  anonymous?: boolean
  body?: unknown
  query?: Row
  /** 保留明确清空的筛选项，供支持覆盖默认筛选的导出接口读取。 */
  includeEmptyQuery?: boolean
  issue?: boolean
  blob?: boolean
  onDownloadName?: (name:string) => void
  onUploadProgress?: (loaded: number, total: number | null) => void
}

/**
 * 发送需要展示发送进度的表单，并转换成其他 API 请求使用的响应对象。
 *
 * @param address 已包含版本及查询参数的请求地址
 * @param method 当前 HTTP 写入方法
 * @param headers 通用客户端准备的请求头
 * @param body 交给浏览器设置边界的 multipart 表单
 * @param progress 对已发送及预计总字节数的回调
 * @param signal 页面或会话取消请求时停止上传
 * @returns 可使用通用错误及会话处理的 HTTP 响应
 */
function sendWithProgress(
  address: string,
  method: string,
  headers: Headers,
  body: FormData,
  progress: NonNullable<Options['onUploadProgress']>,
  signal: AbortSignal,
) {
  return new Promise<Response>((resolve, reject) => {
    const xhr = new XMLHttpRequest()
    xhr.open(method, address)
    xhr.withCredentials = false
    xhr.responseType = 'blob'
    headers.forEach((value, key) => xhr.setRequestHeader(key, value))
    xhr.upload.onprogress = (event) => progress(event.loaded, event.lengthComputable ? event.total : null)
    xhr.upload.onload = (event) => progress(event.loaded, event.lengthComputable ? event.total : event.loaded)
    xhr.onload = () => {
      if (!xhr.status) {
        reject(new TypeError())
        return
      }
      const received = new Headers()
      for (const key of ['Content-Language', 'Retry-After', 'RateLimit-Reset']) {
        const value = xhr.getResponseHeader(key)
        if (value) received.set(key, value)
      }
      resolve(
        new Response([204, 205, 304].includes(xhr.status) ? null : xhr.response, {
          status: xhr.status,
          statusText: xhr.statusText,
          headers: received,
        }),
      )
    }
    xhr.onerror = () => reject(new TypeError())
    xhr.onabort = () => reject(new DOMException('', 'AbortError'))
    xhr.ontimeout = () => reject(new DOMException('', 'TimeoutError'))
    const cancel = () => xhr.abort()
    xhr.onloadend = () => signal.removeEventListener('abort', cancel)
    xhr.send(body)
    signal.addEventListener('abort', cancel, { once: true })
  })
}

function responseError(response: Response, data: ApiErrorBody | null) {
  return new ApiError(response.status, data ?? {}, response.headers.get('Retry-After') ?? response.headers.get('RateLimit-Reset'), response.headers.get('Content-Language'))
}

interface Tokens { accessToken: string; refreshToken: string }
const tokenKey = 'luxiu:v1:tokens'
function readTokens(): Tokens {
  try {
    const saved = JSON.parse(sessionStorage.getItem(tokenKey) ?? 'null')
    if (typeof saved?.accessToken === 'string' && typeof saved.refreshToken === 'string') return saved
    return { accessToken: '', refreshToken: '' }
  } catch { return { accessToken: '', refreshToken: '' } }
}
const tokens = shallowRef(readTokens())
export const hasAccessToken = () => Boolean(tokens.value.accessToken)
export const getAccessToken = () => tokens.value.accessToken
export const getRefreshToken = () => tokens.value.refreshToken

// 同一会话内的轮换不取消在途请求。登录、切租户、改密或退出才更换请求上下文。
function saveTokens(pair: Tokens) {
  tokens.value = pair
  try {
    sessionStorage.removeItem(tokenKey)
    if (pair.accessToken) sessionStorage.setItem(tokenKey, JSON.stringify(pair))
  } catch { /* storage disabled */ }
}
let generation = new AbortController()
let renewing: Promise<void> | undefined
function resetRequests() {
  generation.abort()
  resetQueries()
  generation = new AbortController()
  renewing = undefined
}
export function setAccessToken(accessToken: string, refreshToken = '') {
  resetRequests()
  saveTokens({ accessToken, refreshToken: accessToken ? refreshToken : '' })
}

function expire() {
  setAccessToken('')
  window.dispatchEvent(new Event('luxiu:expired'))
}
function renew(context: AbortController) {
  if (renewing) return renewing
  // 续期属于整个会话。某个页面取消查询时，不能取消其他请求正在等待的续期。
  renewing = client.POST('/api/v1/auth/refresh', {
    ...service('/auth/refresh', {}, context), body: { refreshToken: tokens.value.refreshToken },
  }).then(({ data }) => {
    const ticket = !data?.code || data.code === 'OK' ? data?.data : undefined
    if (generation !== context) throw new DOMException('Context changed', 'AbortError')
    const { accessToken, refreshToken } = ticket ?? {}
    if (!accessToken?.trim() || !refreshToken?.trim()) throw new ApiError(401, { code: 'REFRESH_TOKEN_INVALID' })
    saveTokens({ accessToken, refreshToken })
  }).catch(error => {
    if (generation === context) expire()
    if (error instanceof ApiError || isRequestCancelled(error)) throw error
    throw transportError(error)
  }).finally(() => {
    if (generation === context) renewing = undefined
  })
  return renewing
}
const publicPath = (path: string) => ['/auth/providers', '/auth/ldap', '/auth/forgot', '/auth/recover', '/auth/confirm-email', '/auth/login', '/auth/login/select-tenant', '/auth/login/verify-totp', '/auth/refresh', '/auth/tenant-branding', '/auth/captcha', '/auth/captcha/verify'].includes(path)

// Shared middleware also applies to typed endpoints called directly with client.GET/POST.
const client = createClient<paths>({ credentials: 'omit', fetch: request => globalThis.fetch(request) })

function service(path: string, settings: Options, context: AbortController) {
  const { endpoint, error } = readApiConfiguration()
  if (error) throw new ApiError(0, { code: 'API_CONFIGURATION_INVALID', message: error })
  const health = path.startsWith('/health/')
  const authenticated = !health && !settings.anonymous && !publicPath(path)
  const signal = settings.signal ? AbortSignal.any([settings.signal, context.signal]) : context.signal
  const sent = tokens.value
  let replay: Request | undefined
  const middleware: Middleware = {
    onRequest({ request }) {
      if (signal.aborted) throw transportError(signal.reason, signal)
      request.headers.set('Accept-Language', localeState.code)
      if (settings.issue || (path.startsWith('/open-api/') && request.method !== 'GET')) {
        const key = crypto.randomUUID?.() ?? Array.from(crypto.getRandomValues(new Uint8Array(16)),
          byte => byte.toString(16).padStart(2, '0')).join('')
        request.headers.set('Idempotency-Key', key)
      }
      if (authenticated && sent.accessToken) {
        request.headers.set('Authorization', 'Bearer ' + sent.accessToken)
        // 双因素设置与验证使用单次凭证，401 后重新登录，不能自动重放。
        if (sent.refreshToken && path !== '/auth/logout' && !path.startsWith('/account/totp')) replay = request.clone()
      }
    },
    async onResponse({ response, options }) {
      signal.throwIfAborted()
      if (response.status === 401 && authenticated && sent.accessToken) {
        let used = sent
        if (replay) {
          if (sent === tokens.value) await renew(context)
          signal.throwIfAborted()
          used = tokens.value
          replay.headers.set('Authorization', 'Bearer ' + used.accessToken)
          response = await options.fetch(replay)
          signal.throwIfAborted()
        }
        if (response.status === 401 && used === tokens.value) expire()
      }
      if (!response.ok) {
        const problem = await response.json().catch(error => {
          if (error?.name === 'SyntaxError' || error?.name === 'TypeError') return null
          throw error
        })
        if (path === '/health/ready' && response.status === 503 && problem?.status && typeof problem.database === 'boolean') {
          return Response.json(problem)
        }
        throw responseError(response, problem)
      }
      return response
    },
    onError({ error }) { throw transportError(error, signal) },
  }
  const { body, onUploadProgress } = settings
  const upload = body instanceof FormData && onUploadProgress
    ? (request: Request) => {
        const headers = new Headers(request.headers)
        headers.delete('Content-Type')
        return sendWithProgress(request.url, request.method, headers, body, onUploadProgress, signal)
      } : undefined
  return {
    baseUrl: new URL(endpoint.replace(/\/api$/, '') || '/', location.href).href.replace(/\/$/, ''),
    middleware: [middleware], signal, keepalive: settings.keepalive,
    cache: health ? 'no-store' as const : undefined,
    ...(upload && { fetch: upload }),
  }
}

// Resource-driven views supply already resolved paths (including IDs), not OpenAPI templates.
type ResourceMethod = 'get' | 'post' | 'put' | 'delete' | 'patch'
type ResourceOperation = {
  parameters: { query?: Row }
  requestBody?: { content: { 'application/json': unknown } }
  responses: { 200: { content: { 'application/json': ApiErrorBody & { data?: unknown; status?: string } } } }
}
const resources = client as Client<Record<string, Record<ResourceMethod, ResourceOperation>>>

export async function request<T = Row>(path: string, options: Options = {}): Promise<T> {
  if (path === '/auth/logout') resetRequests()
  const config = service(path, options, generation)
  const method = (options.method ?? 'GET').toLowerCase() as ResourceMethod
  const health = path.startsWith('/health/')
  const url = health || path.startsWith('/api/i18n/') ? path : '/api/v1' + path
  const query = Object.fromEntries(Object.entries(options.query ?? {}).filter(([, value]) =>
    value != null && (options.includeEmptyQuery || value !== '')))
  try {
    const init = { ...config, params: { query }, body: options.body }
    if (options.blob) {
      const result = await resources.request(method, url, { ...init, parseAs: 'blob' })
      config.signal.throwIfAborted()
      if (options.onDownloadName) {
        const disposition = result.response.headers.get('Content-Disposition') ?? ''
        const utf8 = /filename\*=UTF-8''([^;]+)/i.exec(disposition)?.[1]
        let name = /filename="?([^";]+)/i.exec(disposition)?.[1]
        if (utf8) {
          try { name = decodeURIComponent(utf8) } catch { /* Use the plain file name. */ }
        }
        if (name) options.onDownloadName(name.replace(/[\\/:*?"<>|\p{Cc}]/gu,'_'))
      }
      return result.data as T
    }
    const { data, response } = await resources.request(method, url, init)
    config.signal.throwIfAborted()
    if (health && data?.status) return data as T
    if (health || (data?.code && data.code !== 'OK') || (!data && response.status !== 204)) throw responseError(response, data ?? null)
    return data?.data as T
  } catch (error) {
    if (error instanceof ApiError) throw error
    throw transportError(error, config.signal)
  }
}

export function requestPublicLocale<T>(path: string, signal?: AbortSignal) {
  return request<T>('/api/i18n/' + encodeURIComponent(path), { anonymous: true, signal })
}

/**
 * 临时创建浏览器对象 URL 并触发下载，随后释放该 URL。
 *
 * @param blob 接口成功返回的二进制内容
 * @param file 浏览器保存时采用的文件名
 */
export function saveBlob(blob: Blob, file: string) {
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = file
  anchor.click()
  URL.revokeObjectURL(url)
}
