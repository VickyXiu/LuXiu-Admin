<script setup lang="ts">
import { ElSwitch, ElTag } from 'element-plus'
import { computed, ref } from 'vue'
import { dictionaryLabel, t } from '../modules/localization/messages'
import { useSessionStore } from '../modules/identity/stores/sessionStore'

const props = defineProps<{
  value?: boolean | number | null
  name?: string
  writable: boolean
  disabled?: boolean
  hint?: string
  text?: string
  dictionary?: string
  toggle: (next: boolean) => Promise<void>
}>()
const pending = ref(false)
const session = useSessionStore()
const known = computed(() => typeof props.value === 'boolean' || props.value === 1 || props.value === 2)
const enabled = computed(() => props.value === true || props.value === 1)
const label = computed(() => [t(enabled.value ? 'common.disable' : 'common.enable'), props.name].filter(Boolean).join(' '))
const status = computed(() => {
  if (props.text) return props.text
  if (typeof props.value === 'number') {
    const code = props.dictionary ?? 'common_status'
    const item = session.dicts[code]?.find(option => String(option.value) === String(props.value))
    if (item) return dictionaryLabel(code, item)
  }
  return t(enabled.value ? 'status.ENABLED' : 'status.DISABLED')
})

// 只由刷新后的行数据驱动开关，确认取消、请求失败或分页时都不写回旧行。
async function beforeChange() {
  if (pending.value || props.disabled || !props.writable || !known.value) return false
  pending.value = true
  try { await props.toggle(!enabled.value) }
  finally { pending.value = false }
  return false
}
</script>

<template>
  <el-switch v-if="writable && known" class="row-status-switch" :model-value="enabled"
    :aria-label="label" :title="hint || status" :disabled="disabled" :loading="pending"
    :before-change="beforeChange" @click.stop />
  <el-tag v-else-if="known" :type="enabled ? 'success' : 'info'">
    {{ status }}
  </el-tag>
  <span v-else>{{ text || '—' }}</span>
</template>

<style scoped>
.el-switch.row-status-switch { margin: 0; vertical-align: middle; max-width: 100%; }
@media (max-width: 860px) {
  .el-switch.row-status-switch { min-height: 36px; }
}
</style>
