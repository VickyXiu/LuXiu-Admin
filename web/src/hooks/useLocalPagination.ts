import { computed, ref, watch, type WatchSource } from 'vue'
import { fitPageSize } from '../config/runtimeLimits'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'

/** 全量接口先筛选再分页。刷新时保留有效页，删除末页最后一项时回到上一页。 */
export function useLocalPagination<T>(source: () => T[] | null | undefined, filters: WatchSource[] = []) {
  const session = useSessionStore()
  const page = ref(1)
  const requestedSize = ref<number>()
  const size = computed(() => fitPageSize(requestedSize.value ?? session.pagination.defaultSize, session.pagination))
  const rows = computed(() => source() ?? [])
  const lastPage = computed(() => Math.max(1, Math.ceil(rows.value.length / size.value)))
  const visible = computed(() => rows.value.slice((page.value - 1) * size.value, page.value * size.value))

  watch([size, ...filters], () => { page.value = 1 })
  watch(lastPage, last => { page.value = Math.min(page.value, last) })

  function onChange(next: number) {
    page.value = Math.max(1, Math.min(next, lastPage.value))
  }
  function onSize(next: number) {
    requestedSize.value = next
  }
  const pagination = computed(() => ({
    total: rows.value.length, page: page.value, size: size.value, onChange, onSize,
  }))
  return { visible, pagination }
}
