<script setup lang="ts">
import { computed } from 'vue'
import { ElCheckbox, ElInput, ElTableColumn } from 'element-plus'
import AdaptiveTable from '../../../components/AdaptiveTable'
import SysDict from '../../../components/SysDict.vue'
import { t } from '../../localization/messages'
import { reservedColumn, type Column } from '../preview'
import type { ColumnMetadata } from '../../../types/v1.generated'

const props = defineProps<{ metadata:ColumnMetadata[]; columns:Column[]; busy:boolean; manage:boolean; saved?:boolean }>()
const byName = computed(() => Object.fromEntries(props.metadata.map(col => [col.columnName!,col])))
</script>
<template>
  <AdaptiveTable :data="columns" row-key="columnName" data-card-below="820">
    <el-table-column :label="t('devtools.codegen.column')" min-width="174">
      <template #default="{ row }">
        <strong>{{ row.columnName }}</strong>
        <small>{{ byName[row.columnName]?.dataType }} {{ byName[row.columnName]?.isPrimaryKey ? t('schemas.pk') : '' }}
          {{ byName[row.columnName]?.isNullable ? t('schemas.nullable') : '' }} {{ byName[row.columnName]?.columnComment }}</small>
      </template>
    </el-table-column>
    <el-table-column :label="t('schemas.property')" min-width="158">
      <template #default="{ row }"><el-input v-model="row.propertyName" maxlength="100" :aria-label="row.columnName + ' ' + t('schemas.property')" :disabled="!manage || busy || (saved && reservedColumn(row.columnName))" /></template>
    </el-table-column>
    <el-table-column v-for="key in ['controlType','queryType']" :key="key" :label="t('schemas.' + key)" min-width="148">
      <template #default="{ row }">
        <SysDict v-model="row[key]" mode="select" :code="key === 'controlType' ? 'codegen_control_type' : 'codegen_query_type'"
          :disabled="!manage || busy" :aria-label="row.columnName + ' ' + t('schemas.' + key)" />
      </template>
    </el-table-column>
    <el-table-column v-for="key in ['inList','inForm']" :key="key" :label="t('schemas.' + key)" width="94">
      <template #default="{ row }"><el-checkbox v-model="row[key]" :aria-label="row.columnName + ' ' + t('schemas.' + key)" :disabled="!manage || busy || (saved && key === 'inForm' && (reservedColumn(row.columnName) || byName[row.columnName]?.isPrimaryKey))" /></template>
    </el-table-column>
  </AdaptiveTable>
</template>
<style scoped>small { display:block; color:var(--muted) }</style>
