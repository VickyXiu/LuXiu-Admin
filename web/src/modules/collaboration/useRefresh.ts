import { onMounted, onBeforeUnmount } from 'vue'

// Individual top bar reads are light and independent of the full workbench.
export function useRefresh(refresh: () => Promise<unknown>) {
  let timer: number
  const visible = () => { if (!document.hidden) void refresh() }
  onMounted(() => {
    void refresh()
    timer = window.setInterval(visible, __LUXIU_NOTIFICATION_POLL_MS__)
    document.addEventListener('visibilitychange', visible)
  })
  onBeforeUnmount(() => {
    window.clearInterval(timer)
    document.removeEventListener('visibilitychange', visible)
  })
}
