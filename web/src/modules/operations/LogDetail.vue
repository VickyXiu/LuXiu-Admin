<script setup lang="ts">
import ClientDetails from './ClientDetails.vue'
import { View } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import { computed, ref } from 'vue'
import { ElButton } from 'element-plus'
import { request } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { useRecordAction } from '../../hooks/useRecordAction'
import type { AuditLog, AuditAddress } from '../../types/v1.generated'
import { t } from '../localization/messages'
import { actionLabel, changes, logLabel, logParts, requestTarget, resourceLabel, sourceLabel, changeLabel, changeValue, readable } from './logPresentation'

const props = defineProps<{ log: AuditLog; base: string; allowIp: boolean }>()
defineEmits<{ close:[] }>()
const fields = computed(() => changes(props.log.changesJson))
const address = ref<string>()
const { busy, perform } = useRecordAction()
function reveal() {
  if (!props.allowIp || address.value || !props.log.id) return
  void perform(async () => {
    const result = await request<AuditAddress>(props.base + '/logs/' + encodeURIComponent(props.log.id!) + '/ip', { method:'POST' })
    address.value = result.ip || '—'
  }, t('wave.ipWarning'))
}
</script>
<template>
  <PageDialog :model-value="true" append-to-body :title="t(log.logType === 'RUNTIME' ? 'audit.runtimeDetail' : 'common.detail')" align-center width="min(780px,94vw)" @close="$emit('close')">
    <div class="detail">
      <strong>{{ dateTime(log.createdAt) }} · {{ sourceLabel(log.source) }} · <span class="log-level">{{ logLabel(log.level || log.logType) }}</span></strong>
      <p>{{ logParts(requestTarget(log.httpMethod, log.requestPath), log.statusCode, log.durationMs == null ? '' : log.durationMs + ' ms') }}</p>
      <p>{{ t('audit.traceId') }} · <code>{{ log.traceId?.trim() || '—' }}</code></p>
      <p v-for="(value,key) in {
        'audit.instanceId':log.instanceId, 'space.tenant':log.tenantName,
        'audit.actor':log.operatorAccount, 'wave.exception':log.exceptionType
      }" :key="key">{{ t(key) }} · {{ readable(value) }}</p>
      <p>{{ t('wave.resource') }} · <span class="log-resource">{{ resourceLabel(log.resource) }}</span></p>
      <p>{{ t('audit.actionType') }} · <span class="log-action">{{ actionLabel(log.action, log.resource) }}</span></p>
      <p>{{ t('common.message') }} · <span class="log-message">{{ logLabel(log.detail) }}</span></p>
      <ClientDetails :client="log" />
      <p>{{ t('audit.ip') }} · {{ address || log.ip || '—' }}
        <el-button :icon="View" v-if="allowIp && !address" link type="primary" :loading="busy" @click="reveal">{{ t('audit.revealIp') }}</el-button>
      </p>
      <h3>{{ t('audit.changeDetails') }}</h3>
      <p v-if="!fields.length">—</p>
      <article v-for="(item,i) in fields" :key="i">
        <b>
          <span>{{ [changeLabel(item.entity, true), item.entityLabel].filter(Boolean).join(' ') }}</span>
          <span> · {{ changeLabel(item.field, false, item.entity) }}</span>
        </b>
        <p>{{ t('wave.before') }} · {{ changeValue(item.field, item.before, item.beforeLabel) }}</p>
        <p>{{ t('wave.after') }} · {{ changeValue(item.field, item.after, item.afterLabel) }}</p>
      </article>
    </div>
  </PageDialog>
</template>
<style scoped>
.detail { overflow-wrap:anywhere; white-space:pre-wrap }
.detail h3 { margin-block-start:16px }
article { padding:12px; border-top:1px solid var(--border) }
</style>
