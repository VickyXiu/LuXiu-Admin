<script setup lang="ts">
import { ref, shallowRef, watch } from 'vue'
import { Cascader as TCascader, type CascaderValue, type TreeOptionData } from 'tdesign-vue-next'
import { request } from '../utils/apiClient'
import type { Region } from '../types/v1.generated'
import { useRequestError } from '../hooks/useRequestError'
import { t } from '../modules/configuration/composables/messageStore'
import { vNativeField } from './nativeField'

const props = withDefaults(defineProps<{
  modelValue?: string | null; checkStrictly?: boolean; clearable?: boolean; disabled?: boolean
}>(), { clearable: true })
const emit = defineEmits<{ 'update:modelValue': [id: string | undefined] }>()
const options = shallowRef<TreeOptionData[]>([])
const path = ref<string[]>([])
const fail = useRequestError()

async function children(parentId: string): Promise<TreeOptionData[]> {
  const rows = await request<Region[]>('/regions', { query: { parentId, enabledOnly: true } })
  return rows.map(row => ({ value: row.id, label: row.name?.trim() || '—', children: !!row.hasChildren }))
}

async function load(node: { value?: unknown }) {
  try { return await children(String(node.value)) }
  catch (error) { fail(error); return [] }
}

// 仅为已保存的路径预取祖先层，其他分支交给级联组件懒加载。
watch(() => props.modelValue, async (id, _, cleanup) => {
  if (id && path.value.at(-1) === id) return
  const controller = new AbortController()
  const { signal } = controller
  cleanup(() => controller.abort())
  path.value = []
  try {
    const [roots, row] = await Promise.all([
      options.value.length ? options.value : children('0'),
      id && id !== '0' ? request<Region>('/regions/' + id, { signal }) : undefined,
    ])
    if (signal.aborted) return
    const ids = (row?.ancestors ?? []).map(item => item.id!)
    let level = roots
    for (const parentId of ids.slice(0, -1)) {
      const current = level.find(item => item.value === parentId)
      if (!current) break
      level = Array.isArray(current.children) ? current.children : await children(parentId)
      if (signal.aborted) return
      current.children = level
    }
    options.value = [...roots]
    if (level.some(item => item.value === id)) path.value = ids
  } catch (error) { if (!signal.aborted) fail(error) }
}, { immediate: true })

function select(value: CascaderValue | null | undefined) {
  path.value = Array.isArray(value) ? value.map(String) : []
  emit('update:modelValue', path.value.at(-1))
}
</script>

<template>
  <t-cascader v-native-field :options="options" :load="load" lazy value-type="full"
    :popup-props="{ overlayClassName: 'region-options' }"
    :check-strictly="checkStrictly" :model-value="path" :disabled="disabled" :clearable="clearable"
    :placeholder="t('regions.select')" :aria-label="t('regions.select')" :empty="t('common.noRecords')"
    @change="(next, context) => { if (context.source !== 'invalid-value') select(next) }" />
</template>
