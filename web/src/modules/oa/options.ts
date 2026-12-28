import { computed, toValue, type MaybeRefOrGetter } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { collectPaginatedItems, request, type PageResponse } from '../../utils/apiClient'
import { queryClient, queryScope } from '../../utils/queryClient'
import type { OaOption } from '../../types/v1.generated'
import { localeState } from '../localization/messages'
import { validId } from './formModel'

export function readableOaName(id: string | null | undefined, ...candidates: (string | null | undefined)[]) {
  return candidates.map(text => text?.trim()).find(text => text && text !== id && !/^\d{15,}$/.test(text))
}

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
    select: items => items.flatMap(item => validId(item.id)
      ? [{
          value: item.id,
          label: [item.name, item.code].filter(Boolean).join(' · '),
          name: readableOaName(item.id, item.name, item.code),
        }] : []),
  }, queryClient)
}
