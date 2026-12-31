<script setup lang="ts">
import { computed, onBeforeUnmount, onDeactivated, ref, watch } from 'vue'
import { Button as TButton } from 'tdesign-vue-next'
import { BrowseIcon } from 'tdesign-icons-vue-next'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { AuditAddress, OnlineUser } from '../../../types/v1.generated'
import { request } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { maskedSessionIp } from '../model/logPresentation'

const props = defineProps<{ client: Pick<OnlineUser, 'sid' | 'ip'> }>()
const session = useSessionStore()
const masked = computed(() => maskedSessionIp(props.client.ip))
const target = computed(() => masked.value && session.allowed('audit.ip') ? props.client.sid?.trim() : undefined)
const address = ref<string>()
const { busy, perform } = useRecordAction()

// 明文只属于当前展示的会话。切换会话、关闭、切企或撤权也应使未完成的确认和响应失效。
let revision = 0
function clear() {
  revision++
  address.value = undefined
}
watch([() => props.client, () => session.epoch, target, masked], clear, { flush: 'sync' })
onBeforeUnmount(clear)
onDeactivated(clear)

function reveal() {
  const sid = target.value
  if (!sid || address.value) return
  const current = revision
  void perform(async () => {
    if (current !== revision || target.value !== sid) return
    const result = await request<AuditAddress>('/ops/online-users/' + encodeURIComponent(sid) + '/reveal-ip', { method: 'POST' })
    if (current === revision && target.value === sid) address.value = result?.ip?.trim() || '—'
  }, t('wave.ipWarning'))
}
</script>

<template>
  <div class="flex min-w-0 flex-wrap items-center gap-1">
    <span dir="ltr" class="min-w-0 whitespace-normal wrap-anywhere tabular-nums" aria-live="polite">{{ address || masked || '—' }}</span>
    <t-button v-if="target && !address" theme="primary" variant="text" size="small" :loading="busy" @click="reveal">
      <template #icon><BrowseIcon /></template>{{ t('audit.revealIp') }}
    </t-button>
  </div>
</template>
