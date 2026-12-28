<script setup lang="ts">
import AuditActor from './AuditActor.vue'
import type { Row } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { t } from '../localization/messages'
defineProps<{ row: Row }>()
</script>
<template>
  <section class="panel form-card">
    <h3>{{ t('space.changes') }}</h3>
    <dl class="detail-grid">
      <dt>{{ t('audit.createdBy') }}</dt><dd><AuditActor :name="row.createdByName || row.createdBy" :type="row.createdByType" /></dd>
      <dt>{{ t('common.createdAt') }}</dt><dd>{{ dateTime(row.createdAt) }}</dd>
      <dt>{{ t('audit.updatedBy') }}</dt><dd><AuditActor :name="row.updatedByName || row.updatedBy" :type="row.updatedByType" /></dd>
      <dt>{{ t('audit.updatedAt') }}</dt><dd>{{ dateTime(row.updatedAt) }}</dd>
      <dt>{{ t('common.version') }}</dt><dd>{{ row.version ?? '—' }}</dd>
    </dl>
  </section>
</template>
