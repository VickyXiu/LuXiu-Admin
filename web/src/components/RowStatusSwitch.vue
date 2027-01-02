<script setup lang="ts">
import { Switch as TSwitch, Tag as TTag } from 'tdesign-vue-next'
import { computed, ref } from 'vue'
import { t } from '../modules/configuration/composables/messageStore'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'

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
    if (item) return item.label?.trim() || '—'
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
  <t-switch v-if="writable && known" class="row-status-switch max-w-full align-middle" :model-value="enabled"
    :aria-label="label" :title="hint || status" :disabled="disabled" :loading="pending"
    :before-change="beforeChange" role="switch" :aria-checked="enabled" :aria-disabled="!!disabled || pending"
    :tabindex="disabled ? -1 : 0" @keydown.enter.space.prevent.stop="beforeChange" @click.stop />
  <t-tag variant="light-outline" v-else-if="known" :theme="enabled ? 'success' : 'default'">
    {{ status }}
  </t-tag>
  <span v-else>{{ text || '—' }}</span>
</template>
