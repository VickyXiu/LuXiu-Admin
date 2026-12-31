import { mockTransport } from './mockTransport'
/** 测试 --> 验证前端按环境加载地址、选择请求目标及处理配置错误。 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { exportReport } from '../src/modules/reporting/api/reports.api'
import { collectPaginatedItems, loadApiConfiguration, readPaginationConfiguration, request } from '../src/utils/apiClient'
import { buildDefines } from '../src/config/apiConfigFiles'

it('计时参数来自部署配置，缺项、溢出和不合法的重连上限在构建时拒绝', () => {
  const config = { CONFIG_LOAD_TIMEOUT_MS:'750', NOTIFICATION_POLL_MS:'1234', PENDING_SNOOZE_MS:'5678',
    RECONNECT_INITIAL_MS:'120', HUB_RECONNECT_MAX_MS:'450', SSE_RECONNECT_MAX_MS:'890', METRICS_REFRESH_SECONDS:'37' }
  expect(buildDefines(config)).toMatchObject({ __LUXIU_NOTIFICATION_POLL_MS__:1234, __LUXIU_METRICS_REFRESH_SECONDS__:37 })
  expect(() => buildDefines({ ...config, NOTIFICATION_POLL_MS:undefined })).toThrow('NOTIFICATION_POLL_MS')
  expect(() => buildDefines({ ...config, METRICS_REFRESH_SECONDS:'3000000' })).toThrow('METRICS_REFRESH_SECONDS')
  expect(() => buildDefines({ ...config, HUB_RECONNECT_MAX_MS:'60' })).toThrow('RECONNECT_INITIAL_MS')
})

/** 为运行配置测试提供公共文件的标准分页设置。 */
function commonResponse(text = 'API_BASE_URL=/api') {
  return new Response(text + '\nPAGE_DEFAULT_SIZE=20\nPAGE_MAX_SIZE=100\nPAGE_SIZE_OPTIONS=10,20,50,100\nTENANT_SEARCH_SIZE=30\nWORKBENCH_RECENT_SIZE=5')
}

describe('前端 API 地址', () => {
  /** 恢复环境标记，隔离其他组件和路由测试。 */
  afterEach(() => vi.unstubAllEnvs())

  /** 验证加载挂起能被主动取消，之后重新请求可恢复正常。 */
  it('限时、取消后可以重新读取配置', async () => {
    const hanging = (_url: string, options: RequestInit) => new Promise<Response>((_resolve, reject) => {
      if (options.signal!.aborted) reject(options.signal!.reason)
      else options.signal!.addEventListener('abort', () => reject(options.signal!.reason), { once: true })
    })
    const fetch = vi.fn(hanging)
    vi.stubGlobal('fetch', mockTransport(fetch))
    await loadApiConfiguration(undefined, 5)
    await expect(request('/auth/me')).rejects.toMatchObject({ message: expect.stringContaining('超时') })
    const controller = new AbortController()
    const checking = loadApiConfiguration(controller.signal)
    controller.abort()
    await checking
    await expect(request('/auth/me')).rejects.toMatchObject({ message: expect.stringContaining('取消') })
    fetch.mockResolvedValueOnce(commonResponse()).mockResolvedValueOnce(new Response('')).mockResolvedValueOnce(Response.json({ data: {} }))
    await loadApiConfiguration()
    await expect(request('/auth/me')).resolves.toEqual({})
  })

  /** 已保存报表的筛选可以被显式清空，导出需要把空值传给后台。 */
  it('发送报表导出中被清除的筛选值', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(commonResponse()).mockResolvedValueOnce(new Response(''))
      .mockResolvedValueOnce(new Response('人数\n2', { headers: { 'Content-Type': 'text/csv' } }))
    vi.stubGlobal('fetch', mockTransport(fetch))
    await loadApiConfiguration()
    await exportReport('9223372036854775397', { department: '', status: 'ENABLED' })
    expect(fetch).toHaveBeenLastCalledWith('/api/v1/reports/9223372036854775397/export?filters[department]=&filters[status]=ENABLED', expect.anything())
  })

  /** 显式模式优先于 Vite 的构建类型。各环境都能通过公共配置调用同源 /api。 */
  it.each([
    ['development', true, '.env.dev'],
    ['dev', false, '.env.dev'],
    ['test', true, '.env.test'],
    ['test', false, '.env.test'],
    ['production', false, '.env.prod'],
    ['prod', true, '.env.prod'],
  ])('模式 %s、DEV=%s 时加载 %s 和公共配置', async (mode, dev, file) => {
    vi.stubEnv('MODE', mode)
    vi.stubEnv('DEV', dev)
    const fetch = vi.fn()
      .mockResolvedValueOnce(commonResponse('# 公共配置\nAPI_BASE_URL=/api'))
      .mockResolvedValueOnce(new Response('# 环境配置\nAPI_PROXY_TARGET=http://127.0.0.1:8180'))
      .mockResolvedValueOnce(Response.json({ data: {} }))
    vi.stubGlobal('fetch', mockTransport(fetch))

    await loadApiConfiguration()
    await request('/auth/me')

    expect(fetch).toHaveBeenCalledWith('/config/.env', { cache: 'no-cache', signal: expect.any(AbortSignal) })
    expect(fetch).toHaveBeenCalledWith('/config/' + file, { cache: 'no-cache', signal: expect.any(AbortSignal) })
    expect(fetch).toHaveBeenCalledWith('/api/v1/auth/me', expect.anything())
  })

  /** 环境文件可以显式覆盖同源默认地址，并继续使用完整的业务路由。 */
  it('正式环境显式指定 API 地址', async () => {
    vi.stubEnv('MODE', 'prod')
    vi.stubEnv('DEV', false)
    const fetch = vi.fn()
      .mockResolvedValueOnce(commonResponse())
      .mockResolvedValueOnce(new Response('API_BASE_URL="https://api.example.test/gateway/"'))
      .mockResolvedValueOnce(Response.json({ data: {} }))
    vi.stubGlobal('fetch', mockTransport(fetch))

    await loadApiConfiguration()
    await request('/auth/me')

    expect(fetch).toHaveBeenLastCalledWith('https://api.example.test/gateway/api/v1/auth/me', expect.anything())
  })

  /** 同一套合并规则应用于列表分页和第三方验证码脚本。 */
  it('允许环境文件覆盖公共分页容量', async () => {
    vi.stubEnv('MODE', 'test')
    const fetch = vi.fn()
      .mockResolvedValueOnce(commonResponse())
      .mockResolvedValueOnce(new Response([
        'PAGE_DEFAULT_SIZE=30',
        'PAGE_MAX_SIZE=120',
        'PAGE_SIZE_OPTIONS=15,30,120',
      ].join('\n')))
    vi.stubGlobal('fetch', mockTransport(fetch))

    await loadApiConfiguration()

    expect(readPaginationConfiguration()).toMatchObject({ defaultSize: 30, maxSize: 120, sizes: [15, 30, 120] })
  })

  it('按配置的 25 条上限完整读取开放应用的目标租户候选', async () => {
    const first = Array.from({ length: 25 }, (_, index) => ({ id: String(index + 1) }))
    const fetch = vi.fn()
      .mockResolvedValueOnce(commonResponse())
      .mockResolvedValueOnce(new Response('PAGE_MAX_SIZE=25\nPAGE_SIZE_OPTIONS=10,20,25'))
      .mockResolvedValueOnce(Response.json({ data: { items: first, total: 26 } }))
      .mockResolvedValueOnce(Response.json({ data: { items: [{ id: '26' }], total: 26 } }))
    vi.stubGlobal('fetch', mockTransport(fetch))
    await loadApiConfiguration()
    const tenants = await collectPaginatedItems<{id:string}>((page,pageSize) =>
      request('/tenants', { query:{ page,pageSize } }))
    expect(tenants).toEqual([...first, { id:'26' }])
    expect(fetch).toHaveBeenNthCalledWith(3, '/api/v1/tenants?page=1&pageSize=25', expect.anything())
    expect(fetch).toHaveBeenNthCalledWith(4, '/api/v1/tenants?page=2&pageSize=25', expect.anything())
  })

  /** 工作台展示条数高于单页上限时，续取到展示条数。 */
  it('通过多页补齐工作台的近期记录', async () => {
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(commonResponse())
      .mockResolvedValueOnce(new Response('PAGE_MAX_SIZE=2\nPAGE_DEFAULT_SIZE=2\nPAGE_SIZE_OPTIONS=1,2')))
    await loadApiConfiguration()
    const fetchPage = vi.fn()
      .mockResolvedValueOnce({ items: [1, 2], total: 6 })
      .mockResolvedValueOnce({ items: [3, 4], total: 6 })
      .mockResolvedValueOnce({ items: [5, 6], total: 6 })

    expect(await collectPaginatedItems(fetchPage, readPaginationConfiguration().workbenchRecentSize)).toEqual([1, 2, 3, 4, 5])
    expect(fetchPage.mock.calls).toEqual([[1, 2], [2, 2], [3, 2]])
  })

  /** 错误的发布配置在引导阶段拦截，避免发起后端不会接受的分页请求。 */
  it.each([
    ['默认容量不在选项中', 'PAGE_DEFAULT_SIZE=30'],
    ['选项超过配置的上限', 'PAGE_MAX_SIZE=50'],
  ])('%s时报告运行配置错误', async (_reason, override) => {
    const fetch = vi.fn()
      .mockResolvedValueOnce(commonResponse())
      .mockResolvedValueOnce(new Response(override))
    vi.stubGlobal('fetch', mockTransport(fetch))

    await loadApiConfiguration()

    await expect(request('/auth/me')).rejects.toMatchObject({
      code: 'API_CONFIGURATION_INVALID',
      message: expect.stringContaining('PAGE_DEFAULT_SIZE'),
    })
    expect(fetch).toHaveBeenCalledTimes(2)
  })

  /** 显式留空及不支持的相对地址都会阻止会话及写入请求。 */
  it.each(['', '/backend'])('正式地址无效时阻止业务请求 %j', async (address) => {
    vi.stubEnv('MODE', 'prod')
    vi.stubEnv('DEV', false)
    const fetch = vi.fn()
      .mockResolvedValueOnce(commonResponse())
      .mockResolvedValueOnce(new Response('API_BASE_URL=' + address))
    vi.stubGlobal('fetch', mockTransport(fetch))

    await loadApiConfiguration()

    await expect(request('/auth/login', { method: 'POST' })).rejects.toMatchObject({
      code: 'API_CONFIGURATION_INVALID',
      message: expect.stringContaining('config/.env.prod'),
    })
    expect(fetch).toHaveBeenCalledTimes(2)
  })

  /** 配置文件无法读取时，清除上一份配置并提示正确的文件位置。 */
  it.each([
    () => new Response(null, { status: 404 }),
    () => new Response('<!doctype html>', { headers: { 'Content-Type': 'text/html' } }),
  ])('正式配置未送达时阻止请求', async (missingResponse) => {
    vi.stubEnv('MODE', 'prod')
    vi.stubEnv('DEV', false)
    const fetch = vi.fn()
      .mockResolvedValueOnce(commonResponse())
      .mockResolvedValueOnce(new Response('API_BASE_URL=https://old.example.test'))
      .mockResolvedValueOnce(commonResponse())
      .mockResolvedValueOnce(missingResponse())
    vi.stubGlobal('fetch', mockTransport(fetch))

    await loadApiConfiguration()
    await loadApiConfiguration()

    await expect(request('/auth/me')).rejects.toMatchObject({ code: 'API_CONFIGURATION_INVALID' })
    expect(fetch).toHaveBeenCalledTimes(4)
  })
})
