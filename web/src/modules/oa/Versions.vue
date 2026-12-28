<script setup lang="ts">
import { ElButton, ElTableColumn } from 'element-plus'
import { Close } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveTable from '../../components/AdaptiveTable'
import ListQueryError from '../../components/ListQueryError.vue'
import ListPagination from '../../components/ListPagination.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { dateTime } from '../../utils/displayFormatters'
import type { OaDefinition, OaVersion } from '../../types/v1.generated'
import { t } from '../localization/messages'

const props = defineProps<{ definition:OaDefinition }>()
defineEmits<{close:[];view:[number:number]}>()
const { rows, total, size, page, load, emptyText, changeSize, error, retry, retryable } =
  usePaginatedQuery<OaVersion>(null, () => '/oa/definitions/'+props.definition.id+'/versions')
void load()
</script>
<template>
  <PageDialog :model-value="true" width="min(820px,95vw)" :title="definition.name+' · '+t('oa.versionHistory')" @close="$emit('close')">
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :data="rows" row-key="id" :empty-text="emptyText" data-card-below="680">
      <el-table-column :label="t('oa.processVersion')" prop="versionNo" />
      <el-table-column :label="t('oa.name')" prop="name" min-width="140" />
      <el-table-column :label="t('oa.formVersion')" prop="formVersion" />
      <el-table-column :label="t('insights.publishedBy')" prop="createdByName" />
      <el-table-column :label="t('insights.publishedAt')" min-width="158">
        <template #default="{row}">{{ dateTime(row.createdAt) }}</template>
      </el-table-column>
      <el-table-column :label="t('common.actions')" fixed="right" width="84" class-name="operation-column" :show-overflow-tooltip="false">
        <template #default="{row}">
          <TableActionIcon action="detail" :label="t('oa.previewVersion')" @click="$emit('view',row.versionNo)" />
        </template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
    <template #footer>
      <el-button :icon="Close" @click="$emit('close')">{{ t('common.close') }}</el-button>
    </template>
  </PageDialog>
</template>
