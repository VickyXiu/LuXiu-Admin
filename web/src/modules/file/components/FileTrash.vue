<script setup lang="ts">
import { Button as TButton, Checkbox as TCheckbox, Input as TInput } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { vNativeField } from '../../../components/nativeField'
import { CloseIcon as Close, DeleteIcon as Delete, RollbackIcon as RefreshLeft, SearchIcon as Search } from 'tdesign-icons-vue-next'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { onMounted, ref, watch } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListQueryError from '../../../components/ListQueryError.vue'
import ListPagination from '../../../components/ListPagination.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { request } from '../../../utils/apiClient'
import { dateTime, fileSize } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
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
  usePaginatedQuery<FileObject>(()=>'/files/trash',()=>({keyword:keyword.value.trim()}))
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
    if (erase) await confirmAction(t('wave.irreversible'),t('files.erase'),t('files.erase'))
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
      <t-input v-native-field v-model="keyword" clearable :placeholder="t('files.searchName')" />
      <t-button theme="default" variant="outline" type="submit" :loading="loading"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
      <t-button theme="default" variant="outline" v-if="restore" :disabled="busy || !selected.length" @click="change('restore')"><template #icon><RefreshLeft /></template>{{ t('files.restoreFile') }} ({{selected.length}})</t-button>
      <t-button theme="danger" v-if="purge" variant="outline" :disabled="busy || !selected.length" @click="change('purge')"><template #icon><Delete /></template>{{ t('files.erase') }} ({{selected.length}})</t-button>
    </form>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable row-key="id" :data="rows" :loading="loading" :empty-text="emptyText" data-card-below="780">
      <RecordColumn :title="t('files.name')" min-width="180">
        <template #default="{row}">
          <span class="inline-flex max-w-full items-center gap-2 align-middle">
            <t-checkbox v-if="row.id && (restore || purge)" class="shrink-0" :aria-label="row.originalName" :title="t('wave.selectFiles')" :checked="selected.includes(row.id)"
              :disabled="loading || busy || (selected.length>=100 && !selected.includes(row.id))" @change="toggle(row.id)" />
            <span class="min-w-0 truncate">{{ row.originalName }} · {{ fileSize(row.sizeBytes) }}</span>
          </span>
        </template>
      </RecordColumn>
      <RecordColumn v-for="key in ['trashedAt','purgeAt']" :key="key" :title="t('files.'+key)" min-width="158">
        <template #default="{row}">{{ dateTime(row[key]) }}</template>
      </RecordColumn>
      <RecordColumn v-if="restore || purge" fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')" width="90">
        <template #default="{row}">
          <TableActionIcon action="restore" :label="t('files.restoreFile')" v-if="row.id && restore" :disabled="busy" @click="change('restore',row)" />
          <TableActionIcon action="delete" :label="t('files.erase')" v-if="row.id && purge" :disabled="busy" @click="change('purge',row)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
    <template #footer><t-button theme="default" variant="outline" :disabled="busy" @click="emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
