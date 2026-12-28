<script setup lang="ts">
import TableEmpty from '../../components/TableEmpty.vue'
import RowStatusSwitch from '../../components/RowStatusSwitch.vue'
import RowDefaultRadio from '../../components/RowDefaultRadio.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import FileTrash from '../file/components/FileTrash.vue'
import FileDetails from '../file/components/FileDetails.vue'
import FileAccess from '../file/components/FileAccess.vue'
import UploadPolicy from '../file/components/UploadPolicy.vue'
import { useUploadPolicy, validateUpload } from '../file/uploadPolicy'
import { translationLabel, translationOptions, useTranslationTargets } from './translationTargets'
import SettingsOptions from './SettingsOptions.vue'
import BundlePanel from './BundlePanel.vue'
import FilterToolbar from '../../components/FilterToolbar.vue'
import BundleEditor from './BundleEditor.vue'
import { PageDialog } from '../../components/PageOverlays'
import { computed, inject, reactive, ref, shallowRef } from 'vue'
import { routeLocationKey } from 'vue-router'
import { ElAlert, ElButton, ElLoadingDirective as vLoading, ElMessageBox, ElOption, ElTableColumn } from 'element-plus'
import {
  Check, Close, Collection, Delete, Plus, Refresh, RefreshRight, Search, Setting,
  Tickets, Upload,
} from '@element-plus/icons-vue'
import { useSessionStore } from '../identity/stores/sessionStore'
import { isChineseLocale, t } from '../localization/messages'
import { activeLanguages, refreshLanguageOptions, type Language } from '../localization/activeLanguages'
import { collectPaginatedItems, displayError, request, type Row } from '../../utils/apiClient'
import { dateTime, fileSize } from '../../utils/displayFormatters'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { useTableTools } from '../../hooks/useTableTools'
import { useRecordAction } from '../../hooks/useRecordAction'
import { onPageVisit } from '../collaboration/activity'
import RecordExport from '../../components/RecordExport.vue'
import TableRightToolbar from '../../components/TableRightToolbar.vue'
import RowActions from '../../components/RowActions'
import AdaptiveTable from '../../components/AdaptiveTable'
import type { StorageProbe } from '../../types/v1.generated'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import ClearableInput from '../../components/ClearableInput.vue'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import DynamicFormDialog from '../../components/DynamicFormDialog.vue'
import { resources, labelKey, initialForm, options, formFields, inputBody, parameterValueLabel, type Resource } from './settings'
import { useRequestError } from '../../hooks/useRequestError'

const showRequestError = useRequestError()

const props = defineProps<{ resource: Resource }>()
const resource = props.resource
const config = resources[resource]
const path = '/' + resource
const session = useSessionStore()
const files = resource === 'files'
const storage = resource === 'storage-configs'
const languages = resource === 'languages'
const texts = resource === 'lang-texts'
const policy = useUploadPolicy()
const details = ref<{id:string;transfer:boolean}>()
const trash = ref(false)
const fileAction = (code:string) => session.directlyAllowed('file.manage','file.'+code)
const canWrite = computed(() => files ? fileAction('upload') : session.allowed(languages || texts ? 'languages.manage' : 'settings.manage'))
const cols = config.columns.split(' ')
const columnKey = (key:string) => {
  if (texts && key === 'entityName') return 'translation.type'
  if (texts && key === 'langCode') return 'translation.language'
  if (key === 'isDefault') return languages ? 'localization.default' : 'dictionary.default'
  return labelKey(key)
}
const tools = useTableTools(null, path, Object.fromEntries(cols.slice(1).map(key => [key, columnKey(key)])))
const columns = computed(() => [cols[0], ...tools.visibleIds])
const filters = reactive<Row>({})
if (resource === 'parameters' && inject(routeLocationKey, null)?.query.groupCode === 'region') filters.groupCode = 'region'
const { rows, page, size, total, loading, load, changeSize, error, retryable, retry, emptyText } =
  usePaginatedQuery(null, () => path, () => filters)
const catalog = shallowRef<(Language & { active?: boolean })[]>([])
const enabled = computed(() => catalog.value.filter(item => item.active !== false))
const bundleTab = ref(texts)
const panel = ref<InstanceType<typeof BundlePanel>>()
const loadingCatalog = ref(false)
const catalogError = ref('')
const choices = computed(() => catalog.value.length ? catalog.value : activeLanguages.value)
const filterOptions = (key: string) => options(key, choices.value, session.dicts)
const storageLabel = (code: string) => session.dicts.storage_provider?.find(item => item.value === code)?.label ?? code
const bundle = ref<Pick<Language, 'code' | 'name'>>()
const { busy: pending, confirmUpdate, toggleStatus } = useRecordAction()
const saving = ref(false)
const edit = ref<{ row?: Row }>()
const form = ref<Row>({})
const file = shallowRef<File>()
const failure = shallowRef<Error>()
const probe = shallowRef<StorageProbe & { provider: string }>()
const translations = texts ? useTranslationTargets(form) : undefined
const fields = computed(() => {
  const base = formFields(resource, form.value, edit.value?.row, choices.value, session.dicts)
  return translations ? translations.fields(base) : base
})
const title = computed(() => files ? t('files.add') :
  t(edit.value?.row ? 'common.edit' : 'common.add') + ' · ' + t(config.title))
function reset() {
  for (const key in filters) delete filters[key]
  void load(1)
}
async function selectTab(next: boolean) {
  if (next === bundleTab.value || edit.value || saving.value || pending.value) return
  if (bundleTab.value && panel.value && !await panel.value.canLeave()) return
  bundleTab.value = next
  if (!next) void load()
  else if (!enabled.value.length) void loadCatalog()
}
async function openBundle(row: Row) {
  if (loadingCatalog.value) return
  await loadCatalog()
  if (!catalogError.value) bundle.value = { code: row.code, name: row.name }
}
async function loadCatalog() {
  if (loadingCatalog.value) return
  loadingCatalog.value = true
  catalogError.value = ''
  try {
    const items = await collectPaginatedItems<Language>((page, pageSize) =>
      request('/languages', { query: { page, pageSize } }), undefined, session.pagination.maxSize)
    if (!panel.value?.editing() && !bundle.value) catalog.value = items
  } catch (error) {
    catalogError.value = displayError(error as Error)
    if (!bundleTab.value || enabled.value.length) showRequestError(error)
  } finally { loadingCatalog.value = false }
}
function refresh() {
  if (!bundleTab.value) void load()
  if (texts || bundle.value) void loadCatalog()
}
onPageVisit(refresh)

const fixedWidths: Record<string, number> = {
  valueType: 70, isTenantOverridable: 98, isSecret: 74, builtIn: 56, source: 85, isOverridden: 84,
  hasCredentials: 90, isDefault: languages ? (isChineseLocale() ? 96 : 152) : 82,
  status: 94, active: 118, direction: 86, publishedVersion: 88, createdAt: 158,
}
const flexibleWidths: Record<string, number> = {
  entityName: 128, entityId: 166, fieldName: 126, langCode: 136,
  name: 130, code: 188, groupCode: 90, description: 174, defaultValue: 252, effectiveValue: 252, builtInValue: 224,
  endpoint: 161, bucket: 120, content: 188, originalName: 210, orgId: 166, ownerUserId: 166, bizId: 166, contentType: 140,
}
function display(key: string, row: Row) {
  const value = row[key]
  if (key === 'groupCode' && value === 'watermark') return t('space.watermark')
  if (key === 'groupCode' && value === 'region') return t('regions.group')
  if (key === 'groupCode' && value === 'oa') return t('menu.oa')
  if (key === 'visibility') return value ? t('wave.' + value,{},value) : '—'
  if (key === 'source') return value ? t('wave.source' + value, {}, value) : '—'
  if (key === 'builtInValue' && row.isSecret) return value ? t('parameters.configured') : '—'
  if (key === 'publishedVersion') return String(value ?? '—')
  if (key === 'sizeBytes') return fileSize(value)
  if (key === 'createdAt') return dateTime(value)
  if (key === 'provider') return storageLabel(value)
  if (key === 'direction') return t(value === 'RTL' ? 'localization.rtl' : 'localization.ltr')
  if (key === 'active') return filterOptions(key)?.find(item => item.value === value)?.label ?? t(value ? 'status.ENABLED' : 'status.DISABLED')
  if (key === 'hasCredentials') return t(value ? 'parameters.configured' : 'parameters.unconfigured')
  if (key === 'valueType') return t('settings.' + value)
  if (key === 'entityName') return translationLabel(value)
  if (key === 'langCode') return filterOptions(key)?.find(item => item.value === value)?.label ?? value
  if (row.isSecret && ['defaultValue','effectiveValue'].includes(key))
    return t((row.hasSecretValue ?? !!value) ? 'parameters.configured' : 'parameters.unconfigured')
  if (resource === 'parameters' && ['defaultValue','builtInValue','effectiveValue'].includes(key))
    return parameterValueLabel(row, value, session.dicts)
  if (typeof value === 'boolean') return t(value ? 'common.yes' : 'common.no')
  if (key === 'basePath' && !value && row.provider === 'LOCAL') return t('storage.root')
  return value || '—'
}
async function start(row?: Row) {
  if (!canWrite.value || pending.value) return
  if (files) void policy.load()
  if (row && resource === 'parameters') {
    pending.value = true
    try {
      const detail = await request<Row>(itemPath(row))
      if (detail?.id !== row.id) throw new Error(t('client.failed'))
      row = detail
    }
    catch (error) { showRequestError(error); return }
    finally { pending.value = false }
  }
  failure.value = undefined
  const draft = initialForm(resource, row, session.dicts)
  if (translations && row) {
    const epoch = session.epoch
    pending.value = true
    try { await translations.prepare(draft) }
    finally { pending.value = false }
    if (epoch !== session.epoch) return
  }
  form.value = draft
  edit.value = { row }
}
function close() {
  edit.value = undefined
  file.value = undefined
  form.value = {}
  failure.value = undefined
}
function selectFile(event: Event) {
  file.value = (event.target as HTMLInputElement).files?.[0]
  form.value.fileName = file.value?.name
  const issue = file.value && policy.limits.value && validateUpload(file.value,policy.limits.value)
  failure.value = issue ? new Error(issue) : undefined
}
async function changed(code?: string) {
  if (resource === 'parameters' && (code?.startsWith('watermark.') || ['site.title','pagination.defaultSize','auth.logout_mode','auth.session_admin'].includes(code ?? ''))) {
    const epoch = session.epoch
    try { await session.refreshDefaults() }
    catch (e) { showRequestError(e) }
    if (session.epoch !== epoch) return
  }
  await load()
  if (languages || texts) {
    try {
      if (languages) {
        catalog.value = []
        await refreshLanguageOptions()
      }
      await session.reloadTranslations()
    } catch (e) { showRequestError(e) }
  }
}
const itemPath = (row: Row) => path + '/' + encodeURIComponent(row.id)
async function save() {
  if (!edit.value || saving.value || !canWrite.value) return
  const row = edit.value.row
  saving.value = true
  failure.value = undefined
  try {
    const body = inputBody(resource, form.value, row)
    if (files) {
      if (!file.value) throw new Error(t('files.chooseRequired'))
      await policy.upload(file.value, body)
    } else {
      await request(row ? itemPath(row) : path, { method: row ? 'PUT' : 'POST', body })
    }
    close()
    await changed(row?.code ?? body.code)
  } catch (e) {
    failure.value = e as Error
    if ((e as {status?:number})?.status === 409) await load()
  }
  finally { saving.value = false }
}
const protectedRow = (row: Row) => row.builtIn || (languages && row.isDefault) || (storage && row.isDefault)
async function toggle(row: Row, enabled: boolean) {
  if (!canWrite.value || row.isDefault || !row.id || (!languages && !storage)) return
  const draft = initialForm(resource, row, session.dicts)
  if (languages) draft.active = enabled
  else draft.status = enabled ? 1 : 2
  const body = inputBody(resource, draft, row)
  await toggleStatus(row.name, enabled,
    () => request(itemPath(row), { method:'PUT', body }), () => changed(row.code))
}
function canSetDefault(row: Row) {
  return !!row.id && canWrite.value && !pending.value && !saving.value && !loading.value &&
    (languages ? row.active === true : storage && row.status === 1)
}
async function setDefault(row: Row) {
  if (!canSetDefault(row) || row.isDefault) return
  const confirmation = storage ? t('storage.confirmDefault', { name:row.name })
    : t('storage.setDefault') + ' · ' + row.name
  const update = () => storage
    ? request(itemPath(row) + '/default', { method:'PUT' })
    : request(itemPath(row), { method:'PUT', body:inputBody(resource, { ...row, isDefault:true }, row) })
  await confirmUpdate(confirmation, update, () => changed(row.code))
}
async function action(row: Row, kind: 'probe' | 'delete') {
  if (pending.value || !(files ? kind==='delete' && fileAction('delete') : canWrite.value)) return
  const url = itemPath(row)
  pending.value = true
  try {
    if (files) {
      await ElMessageBox.confirm(t('files.confirmTrash',{name:row.originalName}) + ' ' + t('wave.trashHint'), t('files.trash'),{type:'warning'})
      await request(url,{method:'DELETE'})
      await changed()
    } else if (kind === 'probe') {
      const result = await request<StorageProbe>(url + '/test', { method: 'POST' })
      probe.value = { ...result, provider: result.provider ?? row.provider }
    } else {
      if (kind === 'delete' && protectedRow(row)) return
      const name = row.name || row.originalName || [translationLabel(row.entityName), row.entityId, row.fieldName, row.langCode].join(' · ')
      await ElMessageBox.confirm(t('common.confirmDelete', { name }),
        t('form.confirm'), { type: 'warning', confirmButtonText: t('form.confirm'), cancelButtonText: t('common.cancel') })
      await request(url, { method:'DELETE' })
      await changed(row.code)
    }
  } catch (e) {
    showRequestError(e)
    if ((e as {status?:number})?.status === 409) await load()
  }
  finally { pending.value = false }
}
</script>

<template>
  <header class="page-heading">
    <h1>{{ t(config.title) }}</h1>
    <div v-if="texts" class="page-section-tabs section-switcher" role="tablist" :aria-label="t(config.title)">
      <el-button text :icon="first ? Collection : Tickets" v-for="first in [true,false]" :key="String(first)" role="tab"
        :aria-selected="bundleTab === first" @click="selectTab(first)">{{ t(first ? 'wave.bundle' : 'bundle.business') }}</el-button>
    </div>
    <div v-if="bundleTab" class="heading-actions">
      <el-button :icon="Refresh" :loading="loadingCatalog || panel?.loading" :disabled="panel?.editing()" @click="refresh">{{ t('common.refresh') }}</el-button>
    </div>
    <div v-else class="heading-actions">
      <el-button v-if="canWrite && !texts" type="primary" :icon="files ? Upload : Plus" :disabled="pending || saving" @click="start()">
        {{ t(files ? 'files.add' : 'common.add') }}
      </el-button>
      <el-button :icon="Delete" v-if="files && (session.allowed('file.view') || fileAction('purge') || fileAction('restore'))" @click="trash=true; policy.load()">{{ t('wave.trash') }}</el-button>
      <el-button :icon="Setting" v-if="resource === 'parameters' && session.allowed('settings.manage')" @click="$router.push('/open-api/settings')">{{ t('openapi.settings.title') }}</el-button>
      <SettingsOptions v-if="resource === 'parameters'" :enterprise="!session.tenant?.isPlatform" :editable="canWrite" @saved="load()" />
      <RecordExport v-if="resource === 'parameters'"
        :path="'/exports/' + resource" :name="resource" :filters="filters" :disabled="loading" />
      <TableRightToolbar :tools="tools" :loading="loading" @refresh="refresh" />
    </div>
  </header>
  <template v-if="bundleTab">
    <BundlePanel v-if="enabled.length" ref="panel" :languages="catalog" />
    <ListQueryError v-else-if="catalogError" :error="catalogError" retryable @retry="loadCatalog" />
    <TableEmpty v-else standalone class="panel" :text="t(loadingCatalog ? 'common.loading' : 'bundle.empty')" />
  </template>
  <template v-else>
  <FilterToolbar :expanded="tools.showFilters" @search="load(1)">
    <template v-for="key in config.filters.split(' ')" :key="key">
      <AdaptiveSelect v-if="key === 'entityName'" v-model="filters.entityName" clearable filterable allow-create
        :placeholder="t('translation.type')" :title="t('translation.filter')" :aria-label="t('translation.type')">
        <el-option v-for="item in translationOptions()" :key="item.value" v-bind="item" />
      </AdaptiveSelect>
      <AdaptiveSelect v-else-if="filterOptions(key)" v-model="filters[key]" clearable :placeholder="t(columnKey(key))" :aria-label="t(columnKey(key))">
        <el-option v-for="item in filterOptions(key)" :key="String(item.value)" v-bind="item" />
      </AdaptiveSelect>
      <ClearableInput v-else v-model="filters[key]" :placeholder="t(labelKey(key))" :aria-label="t(labelKey(key))" />
    </template>
    <div class="inline-actions filter-actions">
      <el-button :icon="Search" type="primary" native-type="submit">{{ t('common.search') }}</el-button>
      <el-button :icon="RefreshRight" @click="reset">{{ t('common.reset') }}</el-button>
    </div>
    <template v-if="texts && canWrite" #actions>
      <el-button type="primary" :icon="Plus" :disabled="pending || saving" @click="start()">{{ t('common.add') }}</el-button>
    </template>
  </FilterToolbar>
  <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
  <section class="panel">
    <AdaptiveTable v-loading="loading" :data="rows" row-key="id" :empty-text="emptyText" data-card-below="780">
      <el-table-column v-for="key in columns" :key="key" :prop="key" :label="t(columnKey(key))"
        :show-overflow-tooltip="!['active','status','isDefault'].includes(key)" :align="key === 'isDefault' ? 'center' : undefined"
        :width="fixedWidths[key]" :min-width="flexibleWidths[key] ?? 86"
        :class-name="['code','endpoint','basePath','sha256','bizId','entityId'].includes(key) ? 'mono' : ''">
        <template #default="{ row }">
          <RowStatusSwitch v-if="(languages && key === 'active') || (storage && key === 'status')"
            :value="row[key]" :name="row.name" :writable="canWrite" :text="languages ? display(key,row) : undefined"
            :disabled="!row.id || row.isDefault || pending || saving || loading" :toggle="next => toggle(row, next)" />
          <RowDefaultRadio v-else-if="key === 'isDefault'" :name="row.name" :selected="row.isDefault === true"
            :disabled="!canSetDefault(row)" @select="setDefault(row)" />
          <span v-else-if="key === 'entityName'" class="table-badge" :title="row.entityName" :data-tone="row.entityName">{{ translationLabel(row.entityName) }}</span>
          <span v-else-if="typeof row[key] === 'boolean' || key === 'valueType'" class="table-badge"
            :data-tone="row[key] === true ? 'yes' : undefined">{{ display(key, row) }}</span>
          <span v-else class="setting-value">{{ display(key, row) }}</span>
        </template>
      </el-table-column>
      <el-table-column v-if="files || canWrite" fixed="right" class-name="operation-column" :label="t('common.actions')" :show-overflow-tooltip="false"
        :width="files || storage || languages || resource === 'parameters' ? 120 : 90">
        <template #default="{ row }">
          <FileAccess v-if="files && row.id" v-slot="access" :path="itemPath(row)" :name="row.originalName" :can-preview="row.canPreview">
            <RowActions>
              <template v-if="fileAction('view') || fileAction('download')">
                <TableActionIcon action="preview" :label="t('common.preview')" v-if="row.canPreview" :disabled="access.busy" @click="access.preview" />
                <TableActionIcon action="download" :label="t('common.download')" :disabled="access.busy" :hint="row.canPreview ? undefined : t('wave.downloadInstead')" @click="access.download" />
              </template>
              <TableActionIcon action="detail" :label="t('common.detail')" @click="details={id:row.id,transfer:false}" />
              <TableActionIcon action="transfer" :label="t('files.transfer')" v-if="fileAction('transfer')" @click="details={id:row.id,transfer:true}" />
              <TableActionIcon action="delete" :label="t('files.trash')" v-if="fileAction('delete')" :disabled="pending" @click="action(row,'delete')" />
            </RowActions>
          </FileAccess>
          <RowActions v-else-if="!files">
            <TableActionIcon action="edit" :label="t('common.edit')" v-if="canWrite" :disabled="pending" @click="start(row)" />
            <TableActionIcon action="bundle" :label="t('wave.bundle')" v-if="languages && canWrite" :disabled="loadingCatalog" @click="openBundle(row)" />
            <TableActionIcon action="test" :label="t('storage.test')" v-if="storage && canWrite" :disabled="pending" @click="action(row,'probe')" />
            <TableActionIcon action="delete" :label="t('common.delete')" v-if="canWrite" :disabled="pending || protectedRow(row)" @click="action(row,'delete')" />
          </RowActions>
        </template>
      </el-table-column>
    </AdaptiveTable>
  </section>
  <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
  <PageDialog v-if="probe" :model-value="true" :title="t('storage.test')" width="min(480px,94vw)" @close="probe = undefined">
    <el-alert :closable="false" :type="probe.reachable ? 'success' : 'warning'"
      :title="storageLabel(probe.provider) + ' · ' + t(probe.reachable ? 'status.SUCCESS' : 'status.FAILURE')"
      :description="probe.detail || t(probe.reachable ? 'storage.reachable' : 'error.STORAGE_UNAVAILABLE')" />
    <p>{{ dateTime(probe.checkedAt) }} · {{ t('wave.latency',{ms:probe.latencyMs ?? '—'}) }}</p>
    <p style="overflow-wrap:anywhere">{{ [probe.endpoint,probe.region,probe.bucket,probe.basePath].filter(Boolean).join(' · ') || t('storage.root') }}</p>
    <p v-if="probe.provider !== 'LOCAL'">{{ t('storage.pathStyle') }} · {{ t(probe.pathStyle ? 'common.enable' : 'common.disable') }} · {{ t('wave.remoteProbe') }}</p>
    <template #footer><el-button :icon="Close" @click="probe = undefined">{{ t('common.close') }}</el-button></template>
  </PageDialog>
  <FileTrash v-if="trash" :days="policy.limits.value?.recycleDays" @changed="load()" @close="trash=false" />
  <FileDetails v-if="details" v-bind="details" @changed="load()" @close="details=undefined" />
  <BundleEditor v-if="bundle" :languages="catalog" :code="bundle.code" :language-name="bundle.name" @close="bundle=undefined" @changed="load()" />
  <DynamicFormDialog v-if="edit" v-model="form" open :title="title" :fields="fields" :columns="files || texts ? 1 : 2"
    :pending="saving" :error="failure" :confirm-icon="files ? Upload : Check" :confirm-label="t(files ? 'common.upload' : 'common.save')" @close="close" @submit="save">
    <template #before-fields>
      <UploadPolicy v-if="files" :policy="policy" />
      <label v-if="files" class="field-label">{{ t('files.local') }}
        <input type="file" :disabled="saving || !policy.limits.value" @change="selectFile" />
      </label>
    </template>
    <template v-if="translations" #after-fields>
      <ListQueryError v-if="translations.failure.value" :error="translations.failure.value" retryable @retry="translations.reload" />
      <el-alert v-else-if="translations.notice.value" :title="translations.notice.value" type="info" :closable="false" />
    </template>
  </DynamicFormDialog>
  </template>
</template>

<style scoped>
input[type=file] { max-inline-size: 100%; }
.table-badge[data-tone="SysMenu"] { background: var(--tint); color: var(--accent); }
.table-badge[data-tone="SysErrorCode"] { background: color-mix(in srgb, var(--warning) 10%, var(--panel)); color: var(--ink); }
.table-badge[data-tone="SysDictData"] { background: color-mix(in srgb, var(--good) 10%, var(--panel)); color: var(--ink); }
</style>
