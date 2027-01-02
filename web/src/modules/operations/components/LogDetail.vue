<script setup lang="ts">
import TableEmpty from '../../../components/TableEmpty.vue'
import { Button as TButton } from 'tdesign-vue-next'
import ClientDetails from './ClientDetails.vue'
import { BrowseIcon as View } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import { computed, ref } from 'vue'
import { request } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { AuditLog, AuditAddress } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { actionLabel, changes, logLabel, logParts, requestTarget, resourceLabel, sourceLabel, changeLabel, changeValue, readable } from '../model/logPresentation'

const props = defineProps<{ log: AuditLog; base: string; allowIp: boolean }>()
defineEmits<{ close:[] }>()
const fields = computed(() => changes(props.log.changesJson).map((item, index) => ({...item, index})))
const { visible, pagination } = useLocalPagination(() => fields.value, [fields])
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
  <PageDialog :model-value="true" :title="t(log.logType === 'RUNTIME' ? 'audit.runtimeDetail' : 'common.detail')" align-center width="min(960px,94vw)" @close="$emit('close')">
    <div class="detail grid min-w-0 gap-1 wrap-anywhere md:grid-cols-2 md:gap-x-4"
      :class="{ 'audit-summary':fields.length }" :tabindex="fields.length ? 0 : undefined"
      role="region" :aria-label="t('common.detail')">
      <strong class="md:col-span-2">{{ dateTime(log.createdAt) }} · {{ sourceLabel(log.source) }} · <span class="log-level">{{ logLabel(log.level || log.logType) }}</span></strong>
      <p>{{ logParts(requestTarget(log.httpMethod, log.requestPath), log.statusCode, log.durationMs == null ? '' : log.durationMs + ' ms') }}</p>
      <p>{{ t('audit.traceId') }} · <code>{{ log.traceId?.trim() || '—' }}</code></p>
      <p v-for="(value,key) in {
        'audit.instanceId':log.instanceId, 'space.tenant':log.tenantName,
        'audit.actor':log.operatorAccount, 'wave.exception':log.exceptionType
      }" :key="key">{{ t(key) }} · {{ readable(value) }}</p>
      <p>{{ t('wave.resource') }} · <span class="log-resource">{{ resourceLabel(log.resource) }}</span></p>
      <p>{{ t('audit.actionType') }} · <span class="log-action">{{ actionLabel(log.action, log.resource) }}</span></p>
      <p>{{ t('common.message') }} · <span class="log-message">{{ logLabel(log.detail) }}</span></p>
      <ClientDetails class="md:col-span-2" :client="log" />
      <p>{{ t('audit.ip') }} · {{ address || log.ip || '—' }}
        <t-button theme="primary" variant="text" v-if="allowIp && !address" :loading="busy" @click="reveal"><template #icon><View /></template>{{ t('audit.revealIp') }}</t-button>
      </p>
    </div>
    <h3>{{ t('audit.changeDetails') }}</h3>
    <TableEmpty v-if="!fields.length" />
    <AdaptiveTable v-else class="audit-changes" :data="visible" row-key="index" size="small">
      <RecordColumn :title="t('wave.entity')" min-width="172">
        <template #default="{ row }">{{ [changeLabel(row.entity, true), row.entityLabel].filter(Boolean).join(' ') }}</template>
      </RecordColumn>
      <RecordColumn :title="t('wave.field')" min-width="144">
        <template #default="{ row }">{{ changeLabel(row.field, false, row.entity) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('wave.before')" min-width="184" :ellipsis="false">
        <template #default="{ row }">{{ changeValue(row.field, row.before, row.beforeLabel) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('wave.after')" min-width="184" :ellipsis="false">
        <template #default="{ row }">{{ changeValue(row.field, row.after, row.afterLabel) }}</template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination v-if="fields.length" v-bind="pagination" />
  </PageDialog>
</template>
