<script setup lang="ts">
import { Link, Refresh } from '@element-plus/icons-vue'
import TableEmpty from '../../components/TableEmpty.vue'
import { computed, ref } from 'vue'
import { ElButton, ElTag, ElTableColumn } from 'element-plus'
import PageHeader from '../../components/PageHeader.vue'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import FacetNavigation from '../../components/FacetNavigation.vue'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import { t } from '../localization/messages'
import type { TableDiff } from '../../types/v1.generated'

const { data, error, loading, load } = useSnapshot<TableDiff[]>('/ops/schema/tables')
onPageVisit(() => load())
const selected = ref('')
const tables = computed(() => (data.value || []).map(row => ({
  id:row.tableName!, name:[row.tableName,row.entity].filter(Boolean).join(' · '),
})))
const active = computed(() => data.value?.find(row => row.tableName === selected.value) ?? data.value?.[0])
const { visible, pagination } = useLocalPagination(() => active.value?.columns, [() => active.value?.tableName])
</script>
<template>
  <PageHeader :title="t('operations.structure.title')">
    <template #actions><el-button :icon="Refresh" :loading="loading" @click="load()">{{ t('common.refresh') }}</el-button></template>
  </PageHeader>
  <ListQueryError :error="error" retryable @retry="load()" />
  <div v-if="active && !error" class="facet-layout">
    <FacetNavigation :nodes="tables" :title="t('devtools.codegen.table')" :placeholder="t('space.search')" :model-value="active.tableName!" @choose="selected = $event" />
    <div class="facet-content">
      <section class="panel">
        <header class="panel-body">
          <b>{{ active.tableName }} · {{ t('wave.entity') }} · {{ active.entity || '—' }}</b>
          <el-tag v-if="!active.exists" type="danger">{{ t('wave.missingTable') }}</el-tag>
          <p>{{ t('wave.missing') }} · {{ active.missingColumns?.join(', ') || '—' }}</p>
          <p>{{ t('wave.extra') }} · {{ active.extraColumns?.join(', ') || '—' }}</p>
          <b>{{ t('wave.relation') }}</b>
          <TableEmpty v-if="!active.relations?.length" />
          <p v-for="link in active.relations" :key="link.column!">
            {{ link.column }} →
            <el-button :icon="Link" link type="primary" :disabled="!tables.some(item => item.id === link.relatedTable)" @click="selected = link.relatedTable!">{{ link.relatedTable }}</el-button>
          </p>
        </header>
        <AdaptiveTable :data="visible" row-key="columnName">
          <el-table-column prop="columnName" :label="t('devtools.codegen.column')" min-width="160" />
          <el-table-column prop="dataType" :label="t('operations.cache.dataType')" />
          <el-table-column :label="t('schemas.pk')"><template #default="{row}">{{ t(row.isPrimaryKey ? 'common.yes' : 'common.no') }}</template></el-table-column>
          <el-table-column :label="t('schemas.nullable')"><template #default="{row}">{{ t(row.isNullable ? 'common.yes' : 'common.no') }}</template></el-table-column>
          <el-table-column prop="columnComment" :label="t('devtools.codegen.columnComment')" min-width="150" />
        </AdaptiveTable>
        <ListPagination jumper v-bind="pagination" />
      </section>
    </div>
  </div>
  <TableEmpty v-else-if="!error" standalone class="panel" :text="t(loading ? 'common.loading' : 'common.noRecords')" />
</template>
<style scoped>header { display:grid; grid-template-columns:minmax(0,1fr); justify-items:start; gap:8px; overflow-wrap:anywhere }</style>
