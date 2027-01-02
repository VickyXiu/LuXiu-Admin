import { useElementBounding, type MaybeComputedElementRef } from '@vueuse/core'
import { shallowRef, watch } from 'vue'

/** 保留 TDesign 的拖拽结果，防止重建列时复原。容器宽度改变后重新采用响应式列宽。 */
export function useTableWidths(container: MaybeComputedElementRef) {
  const { width, update } = useElementBounding(container, { windowScroll: false })
  const resizedWidths = shallowRef<Record<string, number>>()
  watch(width, () => { resizedWidths.value = undefined })
  return { width, update, resizedWidths }
}
