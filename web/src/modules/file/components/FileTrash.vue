<script setup lang="ts">
import { Close, Delete, RefreshLeft, Search } from '@element-plus/icons-vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { onMounted, ref, watch } from 'vue'
import { ElButton, ElCheckbox, ElInput, ElMessageBox, ElTableColumn } from 'element-plus'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable from '../../../components/AdaptiveTable'
import ListQueryError from '../../../components/ListQueryError.vue'
import ListPagination from '../../../components/ListPagination.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { useSessionStore } from '../../identity/stores/sessionStore'
import { request } from '../../../utils/apiClient'
import { dateTime, fileSize } from '../../../utils/displayFormatters'
import { t } from '../../localization/messages'
import type { FileObject } from '../../../types/v1.generated'

defineProps<{days?:number}>()
const emit = defineEmits<{close:[]; changed:[]}>()
const session = useSessionStore()
const restore = session.directlyAllowed('file.manage','file.restore')
const purge = session.directlyAllowed('file.manage','file.purge')
const selected = ref<string[]>([])
const keyword = ref('')
const { busy,perform } = useRecordAction()
const { rows,total,page,size,load,changeSize,error,retry,retryable,emptyText,loading } =
  usePaginatedQuery<FileObject>(null,()=>'/files/trash',()=>({keyword:keyword.value.trim()}))
onMounted(() => load())
watch(rows,()=>{selected.value=[]})
function toggle(id:string) {
  selected.value = selected.value.includes(id) ? selected.value.filter(key=>key!==id) : [...selected.value,id]
}
function change(action:'restore'|'purge',row?:FileObject) {
  const ids = row?.id ? [row.id] : [...selected.value]
  const erase = action === 'purge'
  if (!(erase ? purge : restore) || !ids.length || ids.length > 100) return
  const prompt = row ? t(erase?'files.confirmErase':'files.confirmRestore',{name:row.originalName})
    : t(erase?'wave.purgeFiles':'wave.restoreFiles',{count:ids.length})
  void perform(async()=>{
    if (erase) await ElMessageBox.confirm(t('wave.irreversible'),t('files.erase'),{type:'warning',confirmButtonClass: 'box-delete', confirmButtonText:t('files.erase')})
    const method = erase ? 'DELETE' : 'POST'
    try {
      await request('/files/' + (row ? row.id : 'trash') + '/' + action, {method,...(!row && {body:{ids}})})
      emit('changed')
    } finally { await load() }
  },prompt)
}
</script>
<template>
  <PageDialog :model-value="true" width="min(1040px,94vw)" :title="t('wave.trash')" :before-close="done=>!busy && done()" @close="emit('close')">
    <p class="muted">{{ t('wave.trashHint') }} {{ days ? t('wave.trashDays',{days}) : '' }}</p>
    <form class="toolbar" @submit.prevent="load(1)">
      <el-input v-model="keyword" clearable :placeholder="t('files.searchName')" />
      <el-button :icon="Search" native-type="submit" :loading="loading">{{ t('common.search') }}</el-button>
      <el-button :icon="RefreshLeft" v-if="restore" :disabled="busy || !selected.length" @click="change('restore')">{{ t('files.restoreFile') }} ({{selected.length}})</el-button>
      <el-button :icon="Delete" v-if="purge" type="danger" plain :disabled="busy || !selected.length" @click="change('purge')">{{ t('files.erase') }} ({{selected.length}})</el-button>
    </form>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable row-key="id" :data="rows" :empty-text="emptyText" data-card-below="780">
      <el-table-column :label="t('files.name')" min-width="180">
        <template #default="{row}">
          <el-checkbox v-if="row.id && (restore || purge)" :aria-label="row.originalName" :title="t('wave.selectFiles')" :model-value="selected.includes(row.id)"
            :disabled="busy || (selected.length>=100 && !selected.includes(row.id))" @change="toggle(row.id)" />
          {{ row.originalName }} · {{ fileSize(row.sizeBytes) }}
        </template>
      </el-table-column>
      <el-table-column v-for="key in ['trashedAt','purgeAt']" :key="key" :label="t('files.'+key)" min-width="158">
        <template #default="{row}">{{ dateTime(row[key]) }}</template>
      </el-table-column>
      <el-table-column v-if="restore || purge" fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')" width="90">
        <template #default="{row}">
          <TableActionIcon action="restore" :label="t('files.restoreFile')" v-if="row.id && restore" :disabled="busy" @click="change('restore',row)" />
          <TableActionIcon action="delete" :label="t('files.erase')" v-if="row.id && purge" :disabled="busy" @click="change('purge',row)" />
        </template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
    <template #footer><el-button :icon="Close" :disabled="busy" @click="emit('close')">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
