import { mockTransport } from './mockTransport'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { effectScope } from 'vue'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { normalizeMeta, publicMeta } from '../src/config/runtimeLimits'
import { usePaginatedQuery } from '../src/hooks/usePaginatedQuery'
import { activateBrowserLocale, activateLocale, browserLocale, initializeLocaleMeta, localeState } from '../src/modules/configuration/composables/localeStore'
import { loadApiConfiguration, readPaginationConfiguration } from '../src/utils/apiClient'

const config = [
  'API_BASE_URL=/api', 'PAGE_DEFAULT_SIZE=20', 'PAGE_MAX_SIZE=100', 'PAGE_SIZE_OPTIONS=10,20,50,100',
  'TENANT_SEARCH_SIZE=30', 'WORKBENCH_RECENT_SIZE=5',
].join('\n')
const reply = (data: unknown) => Response.json({ data })
const offline = async () => { throw new Error('offline') }
const fetcher = vi.fn<typeof fetch>()

beforeEach(async () => {
  vi.stubGlobal('fetch', mockTransport(fetcher))
  fetcher.mockImplementation(async () => new Response(config))
  await loadApiConfiguration()
  fetcher.mockReset().mockImplementation(offline)
})
afterEach(async () => {
  fetcher.mockImplementation(offline)
  await initializeLocaleMeta()
  await activateLocale('zh-CN')
  localStorage.removeItem('luxiu:locale')
  vi.unstubAllGlobals()
})

it('元数据单次公开请求，未保存偏好时使用服务端默认语言，离线语言包保留方向', async () => {
  fetcher.mockResolvedValueOnce(reply({
    defaultLocale: 'ar', defaultLocaleName: 'Arabic', defaultLocaleDirection: 'RTL',
    maxNoticeTitleLength: 22, paginationDefaultSize: 13, paginationMaxSize: 26,
  }))
  await Promise.all([initializeLocaleMeta(), initializeLocaleMeta(), activateBrowserLocale()])
  expect(fetcher).toHaveBeenNthCalledWith(1, '/api/i18n/meta', expect.objectContaining({ credentials: 'omit' }))
  expect(fetcher).toHaveBeenCalledTimes(2)
  expect(localeState).toMatchObject({ code: 'ar', direction: 'rtl' })
  expect(document.documentElement.dir).toBe('rtl')
  expect(publicMeta.value).toMatchObject({ defaultLocaleName: 'Arabic', maxNoticeTitleLength: 22 })
  expect(readPaginationConfiguration()).toMatchObject({ defaultSize: 13, maxSize: 26, sizes: [10, 13, 20, 26] })
  expect(readPaginationConfiguration({ defaultSize: 37, maxSize: 200 }).sizes).toEqual([10, 20, 37, 50, 100, 200])
  localStorage.setItem('luxiu:locale', 'en-US')
  await activateBrowserLocale()
  expect(localeState.code).toBe('en-US')
  await activateBrowserLocale(['ar'])
  expect(localeState.code).toBe('ar')
})

it('离线恢复部署值，非法或缺失的业务限制不在本地补值', async () => {
  fetcher.mockResolvedValueOnce(reply({ defaultLocale: 'en-US', paginationMaxSize: 6 }))
  await initializeLocaleMeta()
  expect(readPaginationConfiguration()).toMatchObject({ defaultSize: 6, sizes: [6] })
  await initializeLocaleMeta()
  expect(browserLocale()).toBe('zh-CN')
  expect(readPaginationConfiguration()).toMatchObject({ defaultSize: 20, maxSize: 100, sizes: [10, 20, 50, 100] })
  expect(normalizeMeta({ defaultLocale: 'bad_locale', maxInterfaceTextLength: -1, maxNoticeTitleLength: 7 }))
    .toMatchObject({ defaultLocale: 'zh-CN', maxInterfaceTextLength: undefined, maxNoticeTitleLength: 7,
      maxNoticeTranslationLength: undefined, maxDictionaryLabelLength: undefined })
})

it('迟到的元数据不覆盖已主动选择的语种', async () => {
  let finish!: (value: Response) => void
  fetcher.mockReturnValueOnce(new Promise(resolve => { finish = resolve }))
  const starting = Promise.all([initializeLocaleMeta(), activateBrowserLocale()])
  await activateLocale('en-US', true)
  finish(reply({ defaultLocale: 'ar', defaultLocaleDirection: 'RTL' }))
  await starting
  expect(localeState.code).toBe('en-US')
  expect(localeState.direction).toBe('ltr')
})

it('首屏不提交默认容量，元数据更新不重放请求，手动修改和恢复页签均受上限约束', async () => {
  setActivePinia(createPinia())
  const scope = effectScope()
  const submitted = { keyword: 'search' }
  const urls: URL[] = []
  fetcher.mockImplementation(async url => {
    urls.push(new URL(String(url), 'https://example.test'))
    return reply({ items: [], total: 0, page: 1 })
  })
  try {
    const list = scope.run(() => usePaginatedQuery(() => '/users', () => submitted))!
    await list.load()
    submitted.keyword = 'new'
    publicMeta.value = normalizeMeta({ paginationDefaultSize: 9, paginationMaxSize: 32 })
    await flushPromises()
    await list.changeSize(200)
    expect(urls.map(url => [url.searchParams.get('keyword'), url.searchParams.get('pageSize')]))
      .toEqual([['search', null], ['new', '32']])
    const saved = { page: 1, size: 90, filters: {} }
    scope.run(() => usePaginatedQuery(() => '/users', undefined, saved))
    expect(saved.size).toBe(32)
    publicMeta.value = normalizeMeta({ paginationDefaultSize: 15, paginationMaxSize: 34 })
    expect(list.size.value).toBe(32)
    expect(urls).toHaveLength(2)
  } finally { scope.stop() }
})
