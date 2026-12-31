<script setup lang="ts">
import AuditActor from './AuditActor.vue'
import type { Row } from '../../../utils/apiClient'
import { dateTime, relationName } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
defineProps<{ row: Row }>()
function actorName(id?: string, name?: string) {
  const label = relationName(id, name)
  return label && !/^\d+$/.test(label) ? label : '—'
}
</script>
<template>
  <section class="panel form-card">
    <h3>{{ t('space.changes') }}</h3>
    <dl class="detail-grid">
      <dt>{{ t('audit.createdBy') }}</dt><dd><AuditActor :name="actorName(row.createdBy, row.createdByName)" :type="row.createdByType" /></dd>
      <dt>{{ t('common.createdAt') }}</dt><dd>{{ dateTime(row.createdAt) }}</dd>
      <dt>{{ t('audit.updatedBy') }}</dt><dd><AuditActor :name="actorName(row.updatedBy, row.updatedByName)" :type="row.updatedByType" /></dd>
      <dt>{{ t('audit.updatedAt') }}</dt><dd>{{ dateTime(row.updatedAt) }}</dd>
      <dt>{{ t('common.version') }}</dt><dd>{{ row.version ?? '—' }}</dd>
    </dl>
  </section>
</template>
