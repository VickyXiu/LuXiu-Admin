import { computed, toValue, type MaybeRefOrGetter } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { queryClient, queryScope } from '../../../utils/queryClient'
import { collectPaginatedItems, request, type PageResponse, type Row } from '../../../utils/apiClient'
import { relationName } from '../../../utils/displayFormatters'
import type { LeaderOption, Tenant } from '../../../types/v1.generated'
import { localeState } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { flatten } from '../model/resources'

type DirectoryKind = 'tenant' | 'org' | 'user'
type Choice = { value:string; label:string; disabled?:boolean }

/** 开放接口授权和日志筛选共用目录权限，不能查询的关联由调用方保留原值。 */
export function useDirectoryChoices(kind:DirectoryKind, active:MaybeRefOrGetter<boolean>) {
  const session = useSessionStore()
  const canRead = computed(() => {
    if (kind === 'tenant') return session.isSuperAdmin && ['system.tenants.view','system.tenants.manage'].some(session.allowed)
    if (kind === 'org') return ['dept.view','dept.manage','user.view','user.manage','role.manage'].some(session.allowed)
    return ['dept.manage','user.view'].some(session.allowed)
  })
  const result = useQuery({
    queryKey: computed(() => ['directory-choices', queryScope.value, localeState.code, kind] as const),
    enabled: computed(() => canRead.value && toValue(active)),
    gcTime: 0,
    queryFn: async ({signal}):Promise<Choice[]> => {
      if (kind === 'tenant') {
        const rows = await collectPaginatedItems<Tenant>((page,pageSize) =>
          request<PageResponse<Tenant>>('/tenants',{signal,query:{page,pageSize}}), undefined, session.pagination.maxSize)
        return rows.flatMap(row => row.id && row.id !== '0' ? [{value:row.id, label:relationName(row.id,row.name) || '—'}] : [])
      }
      if (kind === 'org') {
        const rows = flatten(await request<Row[]>('/orgs/tree',{signal}))
        return rows.flatMap(row => row.id ? [{value:row.id, label:relationName(row.id,row.name) || '—', disabled:row.status !== 1}] : [])
      }
      const users = await request<LeaderOption[]>('/users/options',{signal})
      return users.flatMap(row => row.id ? [{
        value:row.id, label:[relationName(row.id,row.name,row.account), relationName(row.id,row.orgName)].filter(Boolean).join(' · ') || '—',
      }] : [])
    },
  }, queryClient)
  const options = computed(() => canRead.value && !result.isError.value ? result.data.value ?? [] : [])
  return { canRead, options, loading:result.isFetching, problem:result.error, reload:result.refetch }
}
