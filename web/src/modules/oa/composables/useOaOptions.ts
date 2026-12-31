import { computed, toValue, type MaybeRefOrGetter } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { collectPaginatedItems, request, type PageResponse } from '../../../utils/apiClient'
import { queryClient, queryScope } from '../../../utils/queryClient'
import type { OaDictionaryOption, OaOption } from '../../../types/v1.generated'
import { localeState } from '../../configuration/composables/messageStore'
import { validId } from '../model/formModel'
import { relationName as readableOaName } from '../../../utils/displayFormatters'
export { readableOaName }

// 流程查看权限本身不授予设计资源的查询权限。
export function canReadOaOptions(kind: string, allowed: (permission: string) => boolean) {
  if (allowed('oa.definition.manage')) return true
  if ((kind === 'APPROVER' || kind === 'PROCESS') && allowed('oa.monitor')) return true
  return ['USER', 'APPROVER', 'CC'].includes(kind) &&
    ['oa.start', 'oa.task.view', 'oa.delegate.manage'].some(code => allowed(code))
}

// 候选对象来自后端的授权列表，按租户和语言共享并发请求，不选取首项。
export function useOaOptions(kind: () => string, enabledOnly: MaybeRefOrGetter<boolean> = false) {
  return useQuery({
    queryKey: computed(() => ['oa-options', queryScope.value, localeState.code, kind(), toValue(enabledOnly)] as const),
    enabled: computed(() => !!kind()),
    gcTime: 0,
    staleTime: 30_000,
    queryFn: ({ queryKey, signal }) => collectPaginatedItems<OaOption>((page, pageSize) =>
      request<PageResponse<OaOption>>('/oa/definitions/options', { signal, query: { kind: queryKey[3], page, pageSize, ...(queryKey[4] && {status:1}) } })),
    select: items => items.flatMap(item => {
      if (!validId(item.id)) return []
      const name = readableOaName(item.id, item.name)
      return [{ value:item.id, label:name ?? '—', name }]
    }),
  }, queryClient)
}

/** 只用审批设计权限查询字典名称，避免额外请求系统字典管理接口。 */
export function useConditionDictionaries(enabled: () => boolean) {
  return useQuery({
    queryKey: computed(() => ['oa-condition-dictionaries', queryScope.value, localeState.code]),
    enabled: computed(enabled),
    gcTime: 0,
    staleTime: 30_000,
    queryFn: ({ signal }) => request<OaDictionaryOption[]>('/oa/definitions/dictionary-options', { signal }),
    select: entries => entries.flatMap(({ value, label }) => {
      const name = readableOaName(value, label)
      return value && name ? [{ value, label:name }] : []
    }),
  }, queryClient)
}
