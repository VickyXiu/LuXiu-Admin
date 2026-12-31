import { mockTransport } from './mockTransport'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { effectScope } from 'vue'
import { mount } from '@vue/test-utils'
import { MessagePlugin } from 'tdesign-vue-next'
import { useRequestError } from '../src/hooks/useRequestError'
import { useSnapshot } from '../src/modules/collaboration/composables/useActivity'
import { localeState } from '../src/modules/configuration/composables/messageStore'
import { ApiError, displayError, loadApiConfiguration, setAccessToken, request, requestPublicLocale } from '../src/utils/apiClient'

const fetchMock = vi.fn<typeof fetch>()
const unavailable = '无法连接服务器，请稍后重试'
const timeout = '服务器响应超时，请稍后重试'
const internal = '服务器内部错误，请联系管理员'

beforeEach(async () => {
  vi.stubGlobal('fetch', mockTransport(fetchMock))
  fetchMock.mockReset().mockResolvedValueOnce(new Response(
    'API_BASE_URL=/api\nPAGE_DEFAULT_SIZE=20\nPAGE_MAX_SIZE=100\nPAGE_SIZE_OPTIONS=20,100\nTENANT_SEARCH_SIZE=30\nWORKBENCH_RECENT_SIZE=5',
  )).mockResolvedValueOnce(new Response(''))
  await loadApiConfiguration()
})

afterEach(() => {
  localeState.code = 'zh-CN'
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

it.each([
  [502, null, unavailable],
  [503, '<html>Bad Gateway</html>', unavailable],
  [504, 'upstream timed out', timeout],
  [408, null, timeout],
  [500, null, internal],
  [500, '{"message":"database exception at host"}', internal],
  [500, '{"code":"INTERNAL_ERROR","message":"stack trace"}', internal],
] as const)('HTTP %s 在公共请求、下载与语言资源请求中不透出诊断内容 %s', async (status, body, message) => {
  fetchMock.mockImplementation(async () => new Response(body, { status }))
  await expect(request('/records')).rejects.toMatchObject({ status, message })
  await expect(request('/export', { blob: true })).rejects.toMatchObject({ status, message })
  await expect(requestPublicLocale('meta')).rejects.toMatchObject({ status, message })
})

it('离线以失败当时的浏览器状态为准，语言切换不改变归因', async () => {
  const online = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
  fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))
  const error = await request('/records').catch(e => e)
  online.mockReturnValue(true)
  expect(displayError(error)).toBe('网络连接异常，请检查网络')
  await expect(requestPublicLocale('meta')).rejects.toThrow(unavailable)
  localeState.code = 'en-US'
  expect(error.message).toBe('You are offline. Check your network connection.')
  localeState.code = 'zh-CN'
  expect(displayError(error)).toBe('网络连接异常，请检查网络')
})

it('已识别的业务码保留同语种自定义译文，技术文本回退到本地译文', async () => {
  const error = new ApiError(500, { code: 'INVALID_ARGUMENT', message: '请检查输入' }, null, 'zh-CN')
  expect(error.message).toBe('请检查输入')
  localeState.code = 'en-US'
  expect(error.message).toBe('One or more fields are invalid. Check your input.')
  expect(new ApiError(400, { code: 'LOGIN_FAILED', message: '<html>proxy</html>' }, null, 'en-US').message)
    .toBe('The account or password is incorrect.')
})

it('旧语言响应迟到后按详情重译，切回原语言还原服务端译文，下一次请求带新语种', async () => {
  let deliver!: (value: Response) => void
  fetchMock.mockImplementationOnce(() => new Promise(resolve => { deliver = resolve }))
  const pending = request('/data').catch(error => error)
  await Promise.resolve()
  localeState.code = 'en-US'
  deliver(Response.json({ code: 'FILE_TOO_LARGE', details: { max: 128 }, message: '附件限制为 128 字节' },
    { status: 400, headers: { 'Content-Language': 'zh-CN' } }))
  const error = await pending
  expect(displayError(error)).toBe('The file exceeds the size limit of 128 bytes.')
  localeState.code = 'zh-CN'
  expect(displayError(error)).toBe('附件限制为 128 字节')
  localeState.code = 'en-US'
  expect(fetchMock).toHaveBeenCalledTimes(3)
  fetchMock.mockResolvedValueOnce(Response.json({ data: [] }))
  await request('/data')
  expect(fetchMock.mock.calls.slice(2).map(([, init]) => new Headers(init?.headers).get('Accept-Language')))
    .toEqual(['zh-CN', 'en-US'])
})

it('超时与主动取消分开，取消不展示错误', async () => {
  const signal = AbortSignal.abort(new DOMException('', 'TimeoutError'))
  await expect(request('/records', { signal })).rejects.toThrow(timeout)
  const cancelled = await request('/records', { signal: AbortSignal.abort('cancel') }).catch(e => e)
  expect(cancelled.name).toBe('AbortError')
  expect(displayError(cancelled)).toBe('')
  fetchMock.mockResolvedValueOnce(Object.assign(new Response(''), { blob: () => Promise.reject(new DOMException('', 'AbortError')) }))
  await expect(request('/export', { blob: true })).rejects.toMatchObject({ name: 'AbortError' })
})

it('共用操作提示忽略取消与卸载后的失败，挂载期间仍展示真实错误', async () => {
  const notify = vi.spyOn(MessagePlugin, 'error').mockResolvedValue({ close: vi.fn() })
  let show!: ReturnType<typeof useRequestError>
  const wrapper = mount({
    setup() {
      show = useRequestError()
      return () => null
    },
  })
  show('cancel')
  show(new DOMException('cancel', 'AbortError'))
  expect(notify).not.toHaveBeenCalled()
  show(new ApiError(502, {}))
  expect(notify).toHaveBeenCalledWith(unavailable)
  fetchMock.mockRejectedValueOnce(new TypeError('Failed to fetch'))
  const pending = request('/records').catch(show)
  wrapper.unmount()
  await pending
  expect(notify).toHaveBeenCalledTimes(1)
})

it('公共面板后续推送替换旧失败', async () => {
  fetchMock.mockResolvedValueOnce(new Response(null, { status: 502 }))
  const scope = effectScope()
  try {
    const panel = scope.run(() => useSnapshot('/notifications/unread-count'))!
    await panel.load()
    expect(panel.error.value).toBe(unavailable)
    expect(fetchMock).toHaveBeenCalledTimes(3)
    panel.replace({ unreadCount: 0 })
    expect(panel.error.value).toBe('')
  } finally {
    scope.stop()
  }
})

it('进度上传保留业务语种和等待秒数，超时与取消分别处理', async () => {
  let xhr: XMLHttpRequest
  vi.stubGlobal('XMLHttpRequest', class {
    upload = {}
    status = 429
    response = JSON.stringify({ code: 'LOGIN_FAILED', message: '稍后再试' })
    constructor() { xhr = this as unknown as XMLHttpRequest }
    getResponseHeader(key: string) { return key === 'Content-Language' ? 'zh-CN' : '30' }
    open() {}
    setRequestHeader() {}
    send() {}
    abort() { xhr.onabort?.(new ProgressEvent('abort')) }
  })
  function upload(signal?: AbortSignal) {
    return request('/upload', { method: 'POST', body: new FormData(), onUploadProgress: vi.fn(), signal })
  }
  const limited = upload()
  await Promise.resolve()
  xhr!.onload?.(new ProgressEvent('load'))
  await expect(limited).rejects.toMatchObject({ retryAfterSeconds: 30, language: 'zh-CN', message: '稍后再试' })
  const pending = upload()
  await Promise.resolve()
  xhr!.ontimeout?.(new ProgressEvent('timeout'))
  await expect(pending).rejects.toThrow(timeout)
  const controller = new AbortController()
  const aborted = upload(controller.signal)
  await Promise.resolve()
  controller.abort()
  await expect(aborted).rejects.toMatchObject({ name: 'AbortError' })
})

it('uses anonymous root probes and preserves readiness diagnostics on 503', async () => {
  const health = {status:'Degraded',database:true,redis:false}
  fetchMock.mockResolvedValueOnce(Response.json({status:'Alive'}))
    .mockResolvedValueOnce(Response.json(health,{status:503}))
    .mockResolvedValueOnce(new Response('Unavailable',{status:503}))
  await expect(request('/health/live')).resolves.toEqual({status:'Alive'})
  await expect(request('/health/ready')).resolves.toEqual(health)
  await expect(request('/health/ready')).rejects.toMatchObject({status:503})
  expect(fetchMock.mock.calls.slice(-3).map(([path]) => path)).toEqual(['/health/live','/health/ready','/health/ready'])
  for (const [,options] of fetchMock.mock.calls.slice(-3)) {
    expect(options?.credentials).toBe('omit')
    expect(new Headers(options?.headers).has('Authorization')).toBe(false)
  }
})

it('isolates idempotency keys per Open API write and leaves reads and unrelated changes alone',async () => {
  fetchMock.mockClear().mockImplementation(async () => Response.json({code:'OK',data:true}))
  await request('/open-api/apps')
  await request('/open-api/apps',{method:'POST',body:{}})
  await request('/open-api/settings/orgs.read',{method:'PUT',body:{}})
  await request('/open-api/apps/1',{method:'DELETE'})
  await request('/reports/1/query',{method:'POST'})
  const keys = fetchMock.mock.calls.map(([,init]) => new Headers(init?.headers).get('Idempotency-Key'))
  expect(keys[0]).toBeNull()
  expect(keys[4]).toBeNull()
  for (const key of keys.slice(1,4)) expect(key).toMatch(/^[\w.:-]{8,128}$/)
  expect(new Set(keys.slice(1,4)).size).toBe(3)
})

it('generates an Open API operation ID even when the browser lacks randomUUID',async () => {
  vi.stubGlobal('crypto',{getRandomValues:crypto.getRandomValues.bind(crypto)})
  fetchMock.mockClear().mockResolvedValueOnce(Response.json({code:'OK',data:true}))
  await request('/open-api/apps/1/keys',{method:'POST',body:{}})
  expect(new Headers(fetchMock.mock.calls[0][1]?.headers).get('Idempotency-Key')).toMatch(/^[0-9a-f]{32}$/)
})

it('uses native Request objects, replays multipart bodies once and preserves the operation key', async () => {
  const calls: Request[] = []
  vi.stubGlobal('fetch', async (req: Request) => {
    calls.push(req)
    if (req.url.endsWith('/auth/refresh')) return Response.json({ data: { accessToken:'new', refreshToken:'rotate' } })
    return calls.length === 1 ? Response.json({}, {status:401}) : new Response('download')
  })
  setAccessToken('old','refresh')
  try {
    const form = new FormData()
    form.set('label', 'upload')
    const blob = await request<Blob>('/files/upload', { method:'POST', body:form, issue:true, blob:true })
    expect(await blob.text()).toBe('download')
    expect(calls).toHaveLength(3)
    expect(calls[2].headers.get('Authorization')).toBe('Bearer new')
    expect(calls[2].headers.get('Idempotency-Key')).toBe(calls[0].headers.get('Idempotency-Key'))
    expect(await calls[2].text()).toEqual(await calls[0].text())
  } finally { setAccessToken('') }
})

it.each([
  ["attachment; filename=safe.pdf; filename*=UTF-8''%E7%A5%A8%E6%8D%AE%2F1.pdf", '票据_1.pdf'],
  ["attachment; filename=\"safe.pdf\"; filename*=UTF-8''%FF", 'safe.pdf'],
  ['inline', undefined],
])('keeps a safe filename for an evidence download with %s', async (header, expected) => {
  fetchMock.mockResolvedValueOnce(new Response('evidence', { headers:{ 'Content-Disposition':header } }))
  const name = vi.fn()
  const blob = await request<Blob>('/oa/instances/23/evidence/42', { blob:true, onDownloadName:name })
  expect(await blob.text()).toBe('evidence')
  if (expected) expect(name).toHaveBeenCalledWith(expected)
  else expect(name).not.toHaveBeenCalled()
})

it('converts an HTTP-date Retry-After on a 429 response into seconds', async () => {
  const now = Date.UTC(2026, 11, 23)
  const clock = vi.spyOn(Date, 'now').mockReturnValue(now)
  try {
    fetchMock.mockResolvedValueOnce(Response.json({}, {
      status: 429, headers: { 'Retry-After':new Date(now + 90_000).toUTCString() },
    }))
    await expect(request('/limited')).rejects.toMatchObject({status:429, retryAfterSeconds:90})
  } finally { clock.mockRestore() }
})
