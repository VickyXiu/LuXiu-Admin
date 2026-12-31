import { useQuery } from '@tanstack/vue-query'
import { queryClient, queryScope } from '../../../utils/queryClient'
import { localeState } from '../../configuration/composables/messageStore'
import { computed, inject, onActivated, onDeactivated, onMounted, provide, ref, shallowRef, watch, type InjectionKey, type Ref } from 'vue'
import { displayError, request, type Row } from '../../../utils/apiClient'

function createActivity() {
  const pending = ref(0)
  const inbox = ref(0)
  const unreadCount = ref<number>()
  function read(count?: number) {
    unreadCount.value = count
    inbox.value++
  }
  function changed() { pending.value++; read() }
  return { pending, inbox, unreadCount, read, changed, pendingBadge: ref(0), inboxBadge: ref(0) }
}
const key: InjectionKey<ReturnType<typeof createActivity>> = Symbol('workspace-activity')
export function provideActivity() {
  const activity = createActivity()
  provide(key, activity)
  return activity
}
export const useActivity = () => inject(key, createActivity, true)

// A cached page gets a fresh snapshot on return, including when opened from an old notification.
export function onPageVisit(load: () => void, revision?: Ref<number>) {
  let returning = false
  if (revision) watch(revision, () => { if (!returning) load() })
  onMounted(load)
  onDeactivated(() => { returning = true })
  onActivated(() => {
    if (returning) load()
    returning = false
  })
}

export function useSnapshot<T>(path: string) {
  const filters = shallowRef<Row>()
  const queryKey = computed(() => ['snapshot', queryScope.value, localeState.code, path, filters.value] as const)
  const result = useQuery({
    queryKey, enabled: false, gcTime: 0,
    queryFn: ({ signal, queryKey }) => request<T>(path, { query: queryKey[4], signal }),
  }, queryClient)
  async function load(query?: Row) {
    filters.value = query && { ...query }
    const response = await result.refetch({ cancelRefetch: false })
    return response.isSuccess && !response.isFetching
  }
  function replace(value: T) {
    const key = queryKey.value
    void queryClient.cancelQueries({ queryKey: key, exact: true })
    queryClient.setQueryData(key, value)
  }
  const error = computed(() => result.error.value ? displayError(result.error.value) : '')
  return { data: result.data, error, loading: result.isFetching, load, replace }
}
