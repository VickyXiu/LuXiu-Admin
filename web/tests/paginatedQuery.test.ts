import { effectScope } from 'vue'
import { resetQueries } from '../src/utils/queryClient'
/** 测试 --> 列表在错误、无匹配及删除尾页时提供一致的分页反馈。 */
import { mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import ListQueryError from '../src/components/ListQueryError.vue'
import { useRememberedListQuery, usePaginatedQuery } from '../src/hooks/usePaginatedQuery'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { ApiError, loadApiConfiguration, request } from '../src/utils/apiClient'

vi.mock('../src/utils/apiClient', async (original) => ({
  ...(await original<typeof import('../src/utils/apiClient')>()),
  request: vi.fn(),
}))

/** 构建具有指定总行数和页码的常规列表响应。 */
function records(total: number, page: number, items: unknown[] = []) {
  return { items, total, page, pageSize: 20 }
}

beforeEach(async () => {
  vi.mocked(request).mockReset()
  setActivePinia(createPinia())
  vi.stubGlobal('fetch', vi.fn(async () =>
    new Response('API_BASE_URL=/api\nPAGE_DEFAULT_SIZE=20\nPAGE_MAX_SIZE=100\nPAGE_SIZE_OPTIONS=10,20,50,100\nTENANT_SEARCH_SIZE=30\nWORKBENCH_RECENT_SIZE=5'),
  ))
  await loadApiConfiguration()
})

describe('通用分页列表', () => {
  let scope:ReturnType<typeof effectScope>
  beforeEach(()=>{ scope=effectScope() })
  afterEach(()=>{ scope.stop() })
  it('v1 首次加载和翻页遵循租户分页，主动改选后才保存并提交容量', async () => {
    const saved = { filters: {}, page: 1, size: 20 }
    const open = () => scope.run(()=>usePaginatedQuery(() => '/users', undefined, saved))!
    vi.mocked(request).mockResolvedValue({ ...records(35, 1), pageSize: 13 })
    const list = open()
    await list.load()
    expect(request).toHaveBeenLastCalledWith('/users', { signal: expect.any(AbortSignal), query: { page: 1 } })
    expect(list.size.value).toBe(13)
    await list.load(3)
    expect(request).toHaveBeenLastCalledWith('/users', { signal: expect.any(AbortSignal), query: { page: 3 } })
    expect(list.page.value).toBe(3)
    vi.mocked(request).mockResolvedValue(records(35, 1))
    await list.changeSize(20)
    expect(request).toHaveBeenLastCalledWith('/users', { signal: expect.any(AbortSignal), query: { page: 1, pageSize: 20 } })
    await open().load(2)
    expect(request).toHaveBeenLastCalledWith('/users', { signal: expect.any(AbortSignal), query: { page: 2, pageSize: 20 } })
  })

  it('普通分页遵循当前用户上限，默认值改变不覆盖既有选择，上限降低后放弃非法容量', async () => {
    const session = useSessionStore()
    const employee = { defaultPageSize: 13, maxPageSize: 41 } as NonNullable<typeof session.current>
    session.current = employee
    const list = scope.run(()=>usePaginatedQuery(() => '/roles'))!
    expect(list.size.value).toBe(13)
    expect(list.limits.value.sizes).toEqual([10, 13, 20, 41])
    vi.mocked(request).mockResolvedValue(records(68, 1))
    await list.changeSize(20)
    session.current = { ...employee, defaultPageSize: 18 }
    await list.load()
    expect(request).toHaveBeenLastCalledWith('/roles', { signal: expect.any(AbortSignal), query:{page:1, pageSize:20} })
    session.current = { ...employee, maxPageSize: 17 }
    vi.mocked(request).mockResolvedValueOnce({ ...records(68, 1), pageSize:13 })
    await list.load()
    expect(request).toHaveBeenLastCalledWith('/roles', { signal: expect.any(AbortSignal), query:{page:1} })
    expect(list.size.value).toBe(13)
  })

  /** 筛选前后列表为空时使用同一提示。读取失败可重试相同的已提交筛选。 */
  it('统一空数据和无匹配文案，读取失败保留重试筛选', async () => {
    const filterState = { source: 'ONLINE', keyword: '' }
    vi.mocked(request)
      .mockResolvedValueOnce(records(0, 1))
      .mockRejectedValueOnce(new ApiError(503, { message: '暂时无法读取' }))
      .mockResolvedValueOnce(records(0, 1))
    const result = scope.run(()=>usePaginatedQuery(() => '/logs', () => filterState))!
    await result.load(1)
    expect(result.emptyText.value).toBe('暂无数据')
    filterState.keyword = '研发'
    await result.load(1)
    expect(result.error.value).toBe('无法连接服务器，请稍后重试')
    filterState.keyword = '草稿'
    await result.retry()
    expect(request).toHaveBeenLastCalledWith('/logs', { signal: expect.any(AbortSignal),
      query: { source: 'ONLINE', keyword: '研发', page: 1 },
    })
    expect(result.emptyText.value).toBe('暂无数据')
  })

  /** 删除最后一条记录时回到有效页，无需用户重新查询。 */
  it('尾页无效后回到最后一页', async () => {
    vi.mocked(request).mockResolvedValueOnce(records(20, 2)).mockResolvedValueOnce(records(20, 1, [{ id: 'old' }]))
    const result = scope.run(()=>usePaginatedQuery(() => '/roles'))!
    await result.load(2)
    expect(result.page.value).toBe(1)
    expect(result.rows.value).toEqual([{ id: 'old' }])
  })

  /** 关闭详情后保留普通筛选和页码，清除登录状态后下一位操作者使用默认值。 */
  it('返回列表恢复筛选和分页，并按会话清除', async () => {
    vi.mocked(request).mockResolvedValue({...records(60, 2),pageSize:10})
    const session = useSessionStore()
    session.current = {userId:'3', tenant:{id:'1'}} as Identity
    const open = () => scope.run(()=>useRememberedListQuery('/users', {keyword:'',status:''}))!
    const first = open()
    first.filters.keyword = 'alice'
    await first.changeSize(10)
    await first.load(2)
    const restored = open()
    expect(restored.filters.keyword).toBe('alice')
    expect(restored.page.value).toBe(2)
    expect(restored.size.value).toBe(10)
    session.clear()
    session.current = {userId:'4', tenant:{id:'2'}} as Identity
    const reset = open()
    expect(reset.filters.keyword).toBe('')
    expect(reset.page.value).toBe(1)
    expect(reset.size.value).toBe(20)
  })
})

/** 列表错误显示重试动作，普通表单的错误可复用同一显示组件。 */
it('展示列表读取失败并可重试', async () => {
  const view = mount(ListQueryError, {
    props: { error: '请求失败', retryable: true },
  })
  await view.get('button').trigger('click')
  expect(view.emitted('retry')).toHaveLength(1)
  await view.setProps({ retryable: false })
  expect(view.find('button').exists()).toBe(false)
  view.unmount()
})

it('deduplicates a pending page, cancels superseded reads and isolates previous data on reset', async () => {
  const scope = effectScope()
  const read = vi.mocked(request)
  const table = scope.run(() => usePaginatedQuery(() => '/sessions'))!
  try {
    read.mockResolvedValueOnce(records(65,1,[{id:'a'}]))
    await table.load()
    read.mockImplementationOnce(() => new Promise(() => {}))
    const pending = [table.load(2), table.load(2)]
    expect(read).toHaveBeenCalledTimes(2)
    expect(table.rows.value[0]?.id).toBe('a')
    const signal = read.mock.calls[1][1]?.signal
    read.mockResolvedValueOnce(records(65,3,[{id:'c'}]))
    await table.load(3)
    await Promise.all(pending)
    expect(signal?.aborted).toBe(true)
    expect(table.rows.value[0]?.id).toBe('c')
    resetQueries()
    await Promise.resolve()
    expect(table.rows.value).toEqual([])
  } finally { scope.stop() }
})
