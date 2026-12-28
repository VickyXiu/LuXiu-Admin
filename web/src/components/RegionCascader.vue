<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ElCascader, type CascaderProps, type CascaderValue } from 'element-plus'
import { request } from '../utils/apiClient'
import type { Region } from '../types/v1.generated'
import { useRequestError } from '../hooks/useRequestError'
import { t } from '../modules/localization/messages'

const props = withDefaults(defineProps<{
  modelValue?:string | null; checkStrictly?:boolean; clearable?:boolean; disabled?:boolean
}>(), { clearable:true })
const emit = defineEmits<{ 'update:modelValue':[id:string | undefined] }>()
const path = ref<string[]>([])
const fail = useRequestError()
const config = computed<CascaderProps>(() => ({
  lazy:true, emitPath:true, checkStrictly:props.checkStrictly,
  async lazyLoad(node, resolve, reject) {
    try {
      const rows = await request<Region[]>('/regions',{query:{parentId:node.level ? node.value : '0',enabledOnly:true}})
      resolve(rows.map(row => ({value:row.id!,label:row.name!,leaf:!row.hasChildren})))
    } catch (error) { reject(); fail(error) }
  },
}))
watch(() => props.modelValue, async (id,_,cleanup) => {
  if (!id || id === '0') { path.value = []; return }
  if (path.value.at(-1) === id) return
  const controller = new AbortController()
  cleanup(() => controller.abort())
  path.value = []
  try {
    const row = await request<Region>('/regions/'+id,{signal:controller.signal})
    if (!controller.signal.aborted) path.value = (row.ancestors ?? []).map(item => item.id!)
  } catch (error) { if (!controller.signal.aborted) fail(error) }
},{immediate:true})
function select(value:CascaderValue | null | undefined) {
  path.value = Array.isArray(value) ? value.map(String) : []
  emit('update:modelValue',path.value.at(-1))
}
</script>
<template>
  <el-cascader :props="config" :model-value="path" :disabled="disabled" :clearable="clearable"
    :placeholder="t('regions.select')" :aria-label="t('regions.select')" @update:model-value="select">
    <template #empty>{{ t('common.noRecords') }}</template>
  </el-cascader>
</template>
