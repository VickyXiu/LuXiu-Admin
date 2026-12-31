<script setup lang="ts">
import { Pagination as TPagination } from 'tdesign-vue-next'
/** 组件 --> 将分页控件同步到服务端查询条件。 */
import { computed, nextTick, ref } from 'vue'
import { getActivePinia } from 'pinia'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'
import { useElementBounding } from '@vueuse/core'
import { revealPageStart } from '../hooks/revealPageStart'
import { t } from '../modules/configuration/composables/localeStore'
import { readPaginationConfiguration } from '../utils/apiClient'
import { fitPageSize, positiveLimit, type PaginationLimits } from '../config/runtimeLimits'

const props = withDefaults(defineProps<{
  total: number; page: number; size: number; compact?: boolean; jumper?: boolean; fixedSize?: boolean; disabled?: boolean
  pagination?: PaginationLimits
}>(), { jumper: true })
const emit = defineEmits<{ change: [page: number]; size: [size: number] }>()

function changePage(page: number) {
  if (props.disabled || page === props.page) return
  emit('change', page)
  // 翻页同步清空勾选。等待批量按钮和折行的工具栏恢复实际高度再定位。
  void nextTick(() => revealPageStart(box.value))
}
function changeSize(size: number) {
  if (props.disabled || props.fixedSize || props.compact || size === currentSize.value || !sizes.value.includes(size)) return
  emit('size', size)
  void nextTick(() => revealPageStart(box.value))
}

/** 报表有独立的分页规则。恢复旧容量时只补入仍在对应上限内的选项。 */
const box = ref<HTMLElement>()
const { width } = useElementBounding(box, { windowScroll: false })
const narrow = computed(() => width.value > 0 && width.value < 535)
const session = getActivePinia() ? useSessionStore() : undefined
const limits = computed(() => props.pagination ?? session?.pagination ?? readPaginationConfiguration())
// 部署选项只约束手动选择，服务端返回的实际容量决定总页数。
const currentSize = computed(() => props.pagination ? fitPageSize(props.size, limits.value) : positiveLimit(props.size) ?? limits.value.defaultSize)
const sizes = computed(() => {
  const configured = limits.value.sizes
  return configured.includes(currentSize.value) ? configured : [...configured, currentSize.value].sort((first, second) => first - second)
})
</script>
<template>
  <div ref="box" class="pager" :class="{ compact: compact || narrow }">
    <span>{{ t(total === 1 ? 'table.totalOne' : 'table.total', { total }) }}</span>
    <t-pagination
      :disabled="disabled" :current="page" :page-size="currentSize" :total="total"
      :theme="compact || narrow ? 'simple' : 'default'" :size="compact || narrow ? 'small' : 'medium'"
      :total-content="false" :max-page-btn="5" :folded-max-page-btn="3"
      :show-jumper="jumper" :show-page-size="!fixedSize && !compact"
      :select-props="{ autoWidth:false }"
      :page-size-options="sizes.map(number => ({ value:number, label:t('table.each', { number }) }))"
      @current-change="changePage" @page-size-change="changeSize"
    />
  </div>
</template>
