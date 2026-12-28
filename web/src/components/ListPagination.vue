<script setup lang="ts">
import ElSelect from './AdaptiveSelect'
import { ElOption, ElPagination } from 'element-plus'
/** 组件 --> 将分页控件同步到服务端查询条件。 */
import { computed, nextTick, ref } from 'vue'
import { getActivePinia } from 'pinia'
import { useSessionStore } from '../modules/identity/stores/sessionStore'
import { revealPageStart, useViewportRoom } from '../hooks/useViewportRoom'
import { t } from '../modules/localization/locale'
import { readPaginationConfiguration } from '../utils/apiClient'
import { fitPageSize, positiveLimit, type PaginationLimits } from '../config/runtimeLimits'

const props = defineProps<{
  total: number; page: number; size: number; compact?: boolean; jumper?: boolean; fixedSize?: boolean; disabled?: boolean
  pagination?: PaginationLimits
}>()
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
const narrow = ref(false)
useViewportRoom(() => box.value, (_, space) => { narrow.value = space.width < 535 })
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
    <el-select v-if="narrow && !compact && !fixedSize" :model-value="currentSize" :aria-label="t('table.capacity')" class="capacity"
      :disabled="disabled" @change="changeSize">
      <el-option v-for="number in sizes" :key="number" :value="number" :label="t('table.each',{number})" />
    </el-select>
    <el-pagination
      background
      :disabled="disabled"
      :pager-count="5"
      :current-page="page"
      :page-size="currentSize"
      :total="total"
      :page-sizes="sizes"
      :layout="compact ? 'prev, slot, next' : narrow || fixedSize ? 'prev, pager, next' : jumper ? 'sizes, prev, pager, next, jumper' : 'sizes, prev, pager, next'"
      @current-change="changePage"
      @size-change="changeSize"
    >
      <span v-if="compact" class="page-index">{{ page }} / {{ disabled && !total ? '…' : Math.max(1, Math.ceil(total / currentSize)) }}</span>
    </el-pagination>
  </div>
</template>
