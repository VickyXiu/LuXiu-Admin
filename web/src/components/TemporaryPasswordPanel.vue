<script setup lang="ts">
import { useClipboard } from '@vueuse/core'
import { CheckIcon as Check, FileCopyIcon as CopyDocument } from 'tdesign-icons-vue-next'
import { t } from '../modules/configuration/composables/localeStore'
import { PageDialog } from './PageOverlays'
/** 组件 --> 仅在签发响应后展示临时口令，关闭时由宿主清理。 */
import { Alert as TAlert, Button as TButton, MessagePlugin } from 'tdesign-vue-next'
import { dateTime } from '../utils/displayFormatters'
import type { Row } from '../utils/apiClient'
import { usePageGuard } from '../hooks/workspaceState'

const props = defineProps<{ credential: Row | null; issuing?: boolean; platform?: boolean }>()
const delivering = () => !!props.credential || !!props.issuing
usePageGuard(() => false, delivering, delivering)
defineEmits<{ close: [] }>()
const { copy:copyText } = useClipboard({ legacy:true })
/**
 * 把刚签发的一次性口令复制到本机剪贴板。浏览器拒绝剪贴板访问时提示选中文本手动复制。
 *
 * @param value 一次性口令明文，来自本次签发响应
 */
async function copy(value: string) {
  try {
    await copyText(value)
    MessagePlugin.success(t('common.copied'))
  } catch {
    MessagePlugin.warning(t('credentials.copyManually'))
  }
}
</script>
<template>
  <PageDialog :model-value="!!credential" :title="t('credentials.deliver')" width="520px" destroy-on-close @close="$emit('close')">
    <template v-if="credential">
      <dl class="detail-grid">
        <template v-if="!platform">
          <dt>{{ t('identity.login.tenantCode') }}</dt>
          <dd>{{ credential.tenant?.code || credential.tenantCode || '—' }}</dd>
        </template>
        <dt>{{ t('identity.login.username') }}</dt>
        <dd>{{ credential.adminUsername || credential.username || credential.user?.username }}</dd>
        <dt>{{ t('credentials.expires') }}</dt>
        <dd>{{ dateTime(credential.expiresAt ?? credential.temporaryExpiresAt) }}</dd>
      </dl>
      <div v-if="credential.temporaryPassword" class="secret-line">
        <code>{{ credential.temporaryPassword }}</code>
        <t-button theme="default" variant="outline" @click="copy(credential.temporaryPassword)"><template #icon><CopyDocument /></template>{{ t('common.copy') }}</t-button>
      </div>
      <t-alert
        v-if="credential.temporaryPassword"
        :title="t('credentials.once')"
        theme="warning"
      />
      <t-alert v-else-if="credential.delivery === 'EMAIL_FAILED'" theme="error" :title="t('wave.failedDelivery')" />
      <p v-else>{{ t('credentials.email') }}</p>
    </template>
    <template #footer><t-button theme="primary" @click="$emit('close')"><template #icon><Check /></template>{{ t('common.done') }}</t-button></template>
  </PageDialog>
</template>
