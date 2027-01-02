<script setup lang="ts">
import BooleanTag from '../../../components/BooleanTag.vue'
import { Button as TButton, Tag as TTag } from 'tdesign-vue-next'
import { LinkIcon as Link, RefreshIcon as Refresh } from 'tdesign-icons-vue-next'
import TableEmpty from '../../../components/TableEmpty.vue'
import { computed, ref } from 'vue'
import PageHeader from '../../../components/PageHeader.vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import FacetNavigation from '../../../components/FacetNavigation.vue'
import { onPageVisit, useSnapshot } from '../../collaboration/composables/useActivity'
import { t } from '../../configuration/composables/messageStore'
import type { TableDiff } from '../../../types/v1.generated'

const { data, error, loading, load } = useSnapshot<TableDiff[]>('/operations/schema/tables')
onPageVisit(() => load())
const selected = ref('')
const tables = computed(() => (data.value || []).map(row => ({
  id:row.tableName!, name:[row.tableName,row.entity].filter(Boolean).join(' · '),
  keywords: row.columns?.flatMap(column => column.columnComment ? [column.columnComment] : []),
})))
const active = computed(() => data.value?.find(row => row.tableName === selected.value) ?? data.value?.[0])
const { visible, pagination } = useLocalPagination(() => active.value?.columns, [() => active.value?.tableName])
</script>
<template>
  <PageHeader :title="t('operations.structure.title')">
    <template #actions><t-button theme="default" variant="outline" :loading="loading" @click="load()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button></template>
  </PageHeader>
  <ListQueryError :error="error" retryable @retry="load()" />
  <div v-if="active && !error" class="facet-layout">
    <FacetNavigation :nodes="tables" :title="t('devtools.codegen.table')" :placeholder="t('space.search')" :model-value="active.tableName!" @choose="selected = $event" />
    <div class="facet-content">
      <section class="panel">
        <header class="panel-body">
          <b>{{ active.tableName }} · {{ t('wave.entity') }} · {{ active.entity || '—' }}</b>
          <t-tag variant="light-outline" v-if="!active.exists" theme="danger">{{ t('wave.missingTable') }}</t-tag>
          <p>{{ t('wave.missing') }} · {{ active.missingColumns?.join(', ') || '—' }}</p>
          <p>{{ t('wave.extra') }} · {{ active.extraColumns?.join(', ') || '—' }}</p>
          <b>{{ t('wave.relation') }}</b>
          <p v-if="!active.relations?.length" class="muted">—</p>
          <p v-for="link in active.relations" :key="link.column!">
            {{ link.column }} →
            <t-button theme="primary" variant="text" :disabled="!tables.some(item => item.id === link.relatedTable)" @click="selected = link.relatedTable!"><template #icon><Link /></template>{{ link.relatedTable }}</t-button>
          </p>
        </header>
        <AdaptiveTable :data="visible" row-key="columnName">
          <RecordColumn col-key="columnName" :title="t('devtools.codegen.column')" min-width="160" />
          <RecordColumn col-key="dataType" :title="t('operations.cache.dataType')" />
          <RecordColumn :title="t('schemas.pk')" min-width="88"><template #default="{row}"><BooleanTag :value="row.isPrimaryKey" warning /></template></RecordColumn>
          <RecordColumn :title="t('schemas.nullable')" min-width="88"><template #default="{row}"><BooleanTag :value="row.isNullable" /></template></RecordColumn>
          <RecordColumn col-key="columnComment" :title="t('devtools.codegen.columnComment')" min-width="150" :ellipsis="false" />
        </AdaptiveTable>
        <ListPagination jumper v-bind="pagination" />
      </section>
    </div>
  </div>
  <TableEmpty v-else-if="!error" standalone class="panel" :text="t(loading ? 'common.loading' : 'common.noRecords')" />
</template>
<style scoped>header.panel-body { display:grid; grid-template-columns:minmax(0,1fr); justify-items:start; gap:8px; overflow-wrap:anywhere }</style>
