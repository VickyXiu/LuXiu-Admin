import { useQuery, keepPreviousData } from '@tanstack/vue-query'
import { queryClient, queryScope } from '../utils/queryClient'
import { localeState } from '../modules/localization/messages'
import { t } from '../modules/localization/locale'
import { computed, getCurrentInstance, inject, ref, shallowRef, toRef, watch } from 'vue'
import { fitPageSize, mergePagination, positiveLimit } from '../config/runtimeLimits'
import { pageStateKey } from './workspaceState'
import { useSessionStore, type ListSearchState } from '../modules/identity/stores/sessionStore'
import { displayError, ApiError, isRequestCancelled, readPaginationConfiguration, request, type PageResponse, type Realm, type Row } from '../utils/apiClient'

/**
 * 维护列表数据、分页和请求状态。路径与筛选条件在每次查询时重新读取，适用于共用列表组件的在线、归档和详情子表。
 *
 * @param realm 接口所在的平台或租户身份域
 * @param path 返回本次列表请求的相对路径
 * @param filters 返回当前筛选条件
 * @param saved 需要在返回列表时保留的分页值
 * @param pagination 按接口指定容量参数名及单次处理上限，始终遵循服务端公共上限
 * @returns 供页面绑定的行、页码、总数、加载和错误状态，以及翻页、刷新方法
 */
export function usePaginatedQuery<T = Row>(
  realm: Realm | null,
  path: () => string,
  filters: () => Row = () => ({}),
  saved?: ListSearchState,
  pagination: { sizeKey?: 'pageSize' | 'size'; maxSize?: number; readTree?: (signal: AbortSignal) => Promise<T[]> } = {},
) {
  const session = realm ? undefined : useSessionStore()
  const limits = computed(() => {
    const base = session?.pagination ?? readPaginationConfiguration()
    return pagination.maxSize && base.maxSize > pagination.maxSize
      ? mergePagination(base, base.defaultSize, pagination.maxSize) : base
  })
  const size = saved ? toRef(saved, 'size') : ref(limits.value.defaultSize)
  const page = saved ? toRef(saved, 'page') : ref(1)
  size.value = fitPageSize(size.value, limits.value)
  // v1 未选容量时由服务端按租户参数分页。响应容量仅用于展示，不作为下次请求的用户选择。
  let requestedSize = positiveLimit(saved?.requestedSize)
  const submitted = shallowRef<{ path: string; query: Row }>()
  const queryKey = computed(() => ['page', queryScope.value, localeState.code, realm, submitted.value] as const)
  const result = useQuery<PageResponse<T>, Error, PageResponse<T>, typeof queryKey.value>({
    queryKey,
    enabled: false,
    gcTime: 0,
    placeholderData(previous, source) {
      const key = source?.queryKey
      if (!key || key[1] !== queryScope.value || key[2] !== localeState.code || key[4]?.path !== submitted.value?.path) return
      return keepPreviousData(previous)
    },
    queryFn: async ({ signal, queryKey }): Promise<PageResponse<T>> => {
      const search = queryKey[4]!
      if (pagination.readTree) {
        const items = await pagination.readTree(signal)
        return { items, total: items.length, page: 1, pageSize: size.value }
      }
      return request<PageResponse<T>>(search.path, { query: search.query, signal })
    },
  }, queryClient)
  const loading = result.isFetching
  const problem = result.error
  const rows = computed(() => problem.value ? [] : result.data.value?.items ?? [])
  const total = computed(() => problem.value ? 0 : result.data.value?.total ?? 0)
  const error = computed(() => problem.value && !isRequestCancelled(problem.value) ? displayError(problem.value) : '')
  const retryable = computed(() => Boolean(error.value) && (!(problem.value instanceof ApiError) || ![401,403,404].includes(problem.value.status)))
  const emptyText = computed(() => {
    if (error.value) return t('common.readFailed')
    if (loading.value) return t('common.loading')
    return t('common.noRecords')
  })
  let lastRequest: { path: string; filters: Row } | undefined
  // 元数据可晚于首屏。仅容量变化时按已提交的条件重查，避免把未提交的筛选带入查询。
  if (realm) watch(limits, (next, previous) => {
    const updated = size.value === previous.defaultSize ? next.defaultSize : fitPageSize(size.value, next)
    if (updated === size.value) return
    size.value = updated
    if (lastRequest) void loadPage(page.value, lastRequest)
  }, { flush: 'sync' })
  async function load(next = page.value) {
    lastRequest = { path: path(), filters: { ...filters() } }
    return loadPage(next, lastRequest)
  }
  /**
   * 执行已提交的筛选，只接受最近一次请求。删除末页记录后自动读取有效页。
   * @param next 请求页码
   * @param search 本次提交时的接口和筛选快照
   */
  async function loadPage(next: number, search: { path: string; filters: Row }) {
    if (realm) size.value = fitPageSize(size.value, limits.value)
    else {
      if (requestedSize && requestedSize > limits.value.maxSize) {
        requestedSize = undefined
        if (saved) delete saved.requestedSize
      }
      size.value = requestedSize ?? limits.value.defaultSize
    }
    page.value = next
    const query: Row = { ...search.filters, page: next }
    if (realm || requestedSize !== undefined) query[pagination.sizeKey ?? 'pageSize'] = realm ? size.value : requestedSize
    submitted.value = { path: search.path, query }
    const { data, isSuccess } = await result.refetch({ cancelRefetch: false })
    if (!isSuccess || !data || pagination.readTree || submitted.value.query !== query || result.isFetching.value) return
    if (!realm) size.value = positiveLimit(data.pageSize) ?? requestedSize ?? limits.value.defaultSize
    const lastPage = Math.max(1, Math.ceil(data.total / size.value))
    if (next > lastPage) await loadPage(lastPage, search)
  }
  /** 重试刚刚失败的读取。编辑区中尚未提交的筛选值留待下一次查询。 */
  function retry() {
    return lastRequest ? loadPage(page.value, lastRequest) : load()
  }
  /**
   * 更新每页条数并回到第一页，避免新增页容量后停留在已经不存在的页码。
   *
   * @param next 用户选定的每页记录数
   */
  function changeSize(next: number) {
    size.value = fitPageSize(next, limits.value)
    if (!realm) {
      requestedSize = size.value
      if (saved) saved.requestedSize = requestedSize
    }
    return load(1)
  }
  return { rows, size, limits, page, total, loading, error, retryable, emptyText, load, retry, changeSize }
}

/**
 * 字段由列表显式声明，只在当前登录域的内存中保存筛选和分页。
 * @param realm 当前列表的登录域
 * @param path 唯一的列表接口路径
 * @param defaults 可在返回列表时恢复的普通字段及各自默认值
 * @param preset 从仪表盘等入口带入的起始筛选
 */
export function useRememberedListQuery<F extends Row, T = Row>(realm: Realm, path: string, defaults: F, preset?: Partial<F>) {
  const session = useSessionStore()
  const owner = getCurrentInstance() ? inject(pageStateKey, null) : null
  const lists = owner?.searches ?? session.listSearch[realm]
  lists[path] ??= { filters: { ...defaults }, page: 1, size: readPaginationConfiguration().defaultSize }
  const saved = lists[path]
  if (preset && Object.entries(preset).some(([key, value]) => saved.filters[key] !== value)) {
    Object.assign(saved.filters, defaults, preset)
    saved.page = 1
  }
  return { ...usePaginatedQuery<T>(realm, () => path, () => saved.filters, saved), filters: saved.filters as F }
}
