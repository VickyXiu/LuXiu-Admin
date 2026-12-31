<script setup lang="ts">
import { Checkbox as TCheckbox, Input as TInput } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed } from 'vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import SysDict from '../../../components/SysDict.vue'
import { t } from '../../configuration/composables/messageStore'
import { reservedColumn, type Column } from '../composables/useCodePreview'
import type { ColumnMetadata } from '../../../types/v1.generated'

const props = defineProps<{ metadata:ColumnMetadata[]; columns:Column[]; busy:boolean; manage:boolean; saved?:boolean }>()
const byName = computed(() => Object.fromEntries(props.metadata.map(col => [col.columnName!,col])))
</script>
<template>
  <AdaptiveTable :data="columns" row-key="columnName" data-card-below="820">
    <RecordColumn :title="t('devtools.codegen.column')" min-width="174">
      <template #default="{ row }">
        <strong>{{ row.columnName }}</strong>
        <small>{{ byName[row.columnName]?.dataType }} {{ byName[row.columnName]?.isPrimaryKey ? t('schemas.pk') : '' }}
          {{ byName[row.columnName]?.isNullable ? t('schemas.nullable') : '' }} {{ byName[row.columnName]?.columnComment }}</small>
      </template>
    </RecordColumn>
    <RecordColumn :ellipsis="false" :title="t('schemas.property')" min-width="158">
      <template #default="{ row }"><t-input v-native-field v-model="row.propertyName" :maxlength="100" :aria-label="row.columnName + ' ' + t('schemas.property')" :disabled="!manage || busy || (saved && reservedColumn(row.columnName))" /></template>
    </RecordColumn>
    <RecordColumn v-for="key in ['controlType','queryType']" :ellipsis="false" :key="key" :title="t('schemas.' + key)" min-width="148">
      <template #default="{ row }">
        <SysDict v-model="row[key]" mode="select" :code="key === 'controlType' ? 'codegen_control_type' : 'codegen_query_type'"
          :disabled="!manage || busy" :aria-label="row.columnName + ' ' + t('schemas.' + key)" />
      </template>
    </RecordColumn>
    <RecordColumn v-for="key in ['inList','inForm']" :ellipsis="false" :key="key" :title="t('schemas.' + key)" width="94">
      <template #default="{ row }"><t-checkbox v-model="row[key]" :aria-label="row.columnName + ' ' + t('schemas.' + key)" :disabled="!manage || busy || (saved && key === 'inForm' && (reservedColumn(row.columnName) || byName[row.columnName]?.isPrimaryKey))" /></template>
    </RecordColumn>
  </AdaptiveTable>
</template>
<style scoped>small { display:block; color:var(--muted) }</style>
