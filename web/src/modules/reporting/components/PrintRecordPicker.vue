<script setup lang="ts">
import { computed, ref } from 'vue'
import { Button as TButton } from 'tdesign-vue-next'
import { BrowseIcon, CheckIcon, ClearIcon, SearchIcon } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ClearableInput from '../../../components/ClearableInput.vue'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { relationName } from '../../../utils/displayFormatters'
import type { PrintRecordOption } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'

const props = defineProps<{ templateId:string; versionId?:string; source:string; disabled?:boolean }>()
const selected = defineModel<string>()
const sourceLabels: Record<string,string> = {
  user:'organization.userDetail.title', org:'imports.departments', notice:'notice.detail.title', file:'settings.files', oa:'oa.printSource',
}
const title = computed(() => t(sourceLabels[props.source] ?? 'wave.binding'))
const open = ref(false)
const name = ref('')
const keyword = ref('')
const { rows, page, size, total, loading, load, changeSize, emptyText, error, retryable, retry } =
  usePaginatedQuery<PrintRecordOption>(() => '/print-templates/' + props.templateId + '/record-options',
    () => ({ ...(props.versionId && {versionId:props.versionId}), ...(keyword.value.trim() && {keyword:keyword.value.trim()}) }))

function browse() {
  if (props.disabled) return
  open.value = true
  keyword.value = ''
  void load(1)
}
function choose(value?:string, label?:string) {
  if (props.disabled || (value && (loading.value || !relationName(value,label)))) return
  selected.value = value
  name.value = relationName(value, label) ?? ''
  open.value = false
}
</script>
<template>
  <div class="print-record-picker grid min-w-0 grid-cols-1 items-center gap-x-3 gap-y-1 sm:grid-cols-[auto_minmax(0,1fr)_auto]">
    <span class="min-w-0 wrap-anywhere">{{ title }}</span>
    <strong class="min-w-0 wrap-anywhere font-semibold">{{ selected && name ? name : '—' }}</strong>
    <div class="flex min-w-0 flex-wrap items-center justify-end gap-2">
      <t-button variant="outline" theme="default" :disabled="disabled" @click="browse">
        <template #icon><BrowseIcon /></template>{{ t('form.pick') }}
      </t-button>
      <t-button variant="text" theme="default" :disabled="disabled || !selected" @click="choose()">
        <template #icon><ClearIcon /></template>{{ t('appearance.clear') }}
      </t-button>
    </div>
  </div>
  <PageDialog v-if="open" :model-value="true" width="min(640px, 96vw)" :title="title" @close="open = false">
    <form class="toolbar" @submit.prevent="load(1)">
      <ClearableInput v-model="keyword" :placeholder="t('space.search')" :aria-label="t('space.search')" />
      <t-button type="submit" theme="primary" :loading="loading"><template #icon><SearchIcon /></template>{{ t('common.search') }}</t-button>
    </form>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable row-key="value" :data="rows" :loading="loading" :empty-text="emptyText" data-card-below="480">
      <RecordColumn :title="t('common.name')" min-width="160">
        <template #default="{row}">{{ relationName(row.value, row.label) || '—' }}</template>
      </RecordColumn>
      <RecordColumn fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')" width="120">
        <template #default="{row}">
          <t-button theme="primary" variant="text" :disabled="disabled || loading || !row.value || !relationName(row.value, row.label)"
            @click="choose(row.value, row.label)"><template #icon><CheckIcon /></template>{{ t('form.confirm') }}</t-button>
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
  </PageDialog>
</template>
