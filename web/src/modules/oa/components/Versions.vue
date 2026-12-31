<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Button as TButton } from 'tdesign-vue-next'
import { CloseIcon as Close } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListQueryError from '../../../components/ListQueryError.vue'
import ListPagination from '../../../components/ListPagination.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { dateTime } from '../../../utils/displayFormatters'
import type { OaDefinition, OaVersion } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'

const props = defineProps<{ definition:OaDefinition }>()
defineEmits<{close:[];view:[number:number]}>()
const { rows, total, size, page, load, emptyText, changeSize, error, retry, retryable } =
  usePaginatedQuery<OaVersion>(() => '/oa/definitions/'+props.definition.id+'/versions')
void load()
</script>
<template>
  <PageDialog :model-value="true" width="min(904px,95vw)" :title="(readableOaName(definition.id,definition.name) || '—')+' · '+t('oa.versionHistory')" @close="$emit('close')">
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :data="rows" row-key="id" :empty-text="emptyText" data-card-below="680" class="max-w-full min-w-0" max-height="52dvh">
      <RecordColumn :title="t('oa.processVersion')" col-key="versionNo" width="104" />
      <RecordColumn :title="t('oa.name')" col-key="name" :ellipsis="false">
        <template #default="{row}">{{ readableOaName(row.id,row.name) || '—' }}</template>
      </RecordColumn>
      <RecordColumn :title="t('oa.formVersion')" col-key="formVersion" width="100" />
      <RecordColumn :title="t('insights.publishedBy')" col-key="createdByName" width="136">
        <template #default="{row}">{{ readableOaName(row.createdBy,row.createdByName) || '—' }}</template>
      </RecordColumn>
      <RecordColumn :title="t('insights.publishedAt')" width="180" :ellipsis="false">
        <template #default="{row}">{{ dateTime(row.createdAt) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('common.actions')" fixed="right" width="84" class-name="operation-column" :ellipsis="false">
        <template #default="{row}">
          <TableActionIcon action="detail" :label="t('oa.previewVersion')" @click="$emit('view',row.versionNo)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
    <template #footer>
      <t-button theme="default" variant="outline" @click="$emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
    </template>
  </PageDialog>
</template>
