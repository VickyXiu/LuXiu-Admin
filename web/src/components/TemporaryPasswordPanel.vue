<script setup lang="ts">
import { Check, CopyDocument } from '@element-plus/icons-vue'
import { t } from '../modules/localization/locale'
import { PageDialog as ElDialog } from './PageOverlays'
/** 组件 --> 仅在签发响应后展示临时口令，关闭时由宿主清理。 */
import { ElAlert, ElButton, ElMessage } from 'element-plus'
import { dateTime } from '../utils/displayFormatters'
import type { Row } from '../utils/apiClient'
import { usePageGuard } from '../hooks/workspaceState'

const props = defineProps<{ credential: Row | null; issuing?: boolean; platform?: boolean }>()
const delivering = () => !!props.credential || !!props.issuing
usePageGuard(() => false, delivering, delivering)
defineEmits<{ close: [] }>()
/**
 * 把刚签发的一次性口令复制到本机剪贴板。浏览器拒绝剪贴板访问时提示选中文本手动复制。
 *
 * @param value 一次性口令明文，来自本次签发响应
 */
async function copy(value: string) {
  try {
    await navigator.clipboard.writeText(value)
    ElMessage.success(t('common.copied'))
  } catch {
    ElMessage.warning(t('credentials.copyManually'))
  }
}
</script>
<template>
  <el-dialog :model-value="!!credential" :title="t('credentials.deliver')" width="520px" destroy-on-close @close="$emit('close')">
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
        <el-button :icon="CopyDocument" plain @click="copy(credential.temporaryPassword)">{{ t('common.copy') }}</el-button>
      </div>
      <el-alert
        v-if="credential.temporaryPassword"
        :title="t('credentials.once')"
        type="warning"
        :closable="false"
      />
      <el-alert v-else-if="credential.delivery === 'EMAIL_FAILED'" type="error" :title="t('wave.failedDelivery')" :closable="false" />
      <p v-else>{{ t('credentials.email') }}</p>
    </template>
    <template #footer><el-button :icon="Check" type="primary" @click="$emit('close')">{{ t('common.done') }}</el-button></template>
  </el-dialog>
</template>
