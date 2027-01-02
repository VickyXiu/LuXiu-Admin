<script setup lang="ts">
import BooleanTag from '../../../components/BooleanTag.vue'
import CodeSegments from '../../../components/CodeSegments.vue'
import { Alert as TAlert, Button as TButton, Option as TOption } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import TableEmpty from '../../../components/TableEmpty.vue'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import RowDefaultRadio from '../../../components/RowDefaultRadio.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import FileTrash from '../../file/components/FileTrash.vue'
import FileDetails from '../../file/components/FileDetails.vue'
import FileAccess from '../../file/components/FileAccess.vue'
import UploadPolicy from '../../file/components/UploadPolicy.vue'
import { useUploadPolicy, validateUpload } from '../../file/composables/useUploadPolicy'
import { translationLabel, translationOptions, useTranslationTargets } from '../composables/useTranslationTargets'
import SettingsOptions from '../components/SettingsOptions.vue'
import BundlePanel from '../components/BundlePanel.vue'
import FilterToolbar from '../../../components/FilterToolbar.vue'
import BundleEditor from '../components/BundleEditor.vue'
import { PageDialog } from '../../../components/PageOverlays'
import type { TransferOptions } from '../../../types/v1.generated'
import { computed, inject, reactive, ref, shallowRef } from 'vue'
import { routeLocationKey } from 'vue-router'
import { CheckIcon as Check, CloseIcon as Close, BookIcon as Collection, DeleteIcon as Delete, AddIcon as Plus, RefreshIcon as Refresh, RefreshIcon as RefreshRight, SearchIcon as Search, SettingIcon as Setting, TicketIcon as Tickets, UploadIcon as Upload } from 'tdesign-icons-vue-next'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { isChineseLocale, t } from '../composables/messageStore'
import { activeLanguages, refreshLanguageOptions, type Language } from '../composables/activeLanguagesStore'
import { collectPaginatedItems, displayError, request, type Row } from '../../../utils/apiClient'
import { dateTime, fileSize, relationName } from '../../../utils/displayFormatters'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { useTableTools } from '../../../hooks/useTableTools'
import { settingSource, useOverrides } from '../composables/useOverrides'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { onPageVisit } from '../../collaboration/composables/useActivity'
import RecordExport from '../../../components/RecordExport.vue'
import TableRightToolbar from '../../../components/TableRightToolbar.vue'
import RowActions from '../../../components/RowActions'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import type { StorageProbe } from '../../../types/v1.generated'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import ClearableInput from '../../../components/ClearableInput.vue'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import DynamicFormDialog from '../../../components/DynamicFormDialog.vue'
import { resources, labelKey, initialForm, options, formFields, inputBody, parameterGroupLabel, parameterValueLabel, type Resource } from '../model/settings'
import { useRequestError } from '../../../hooks/useRequestError'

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
  if (resource === 'parameters' && key === 'groupCode') return 'menus.group'
  if (texts && key === 'entityName') return 'translation.type'
  if (texts && key === 'langCode') return 'translation.language'
  if (key === 'isDefault') return languages ? 'localization.default' : 'dictionary.default'
  return labelKey(key)
}
const tools = useTableTools(path, Object.fromEntries(cols.slice(1).map(key => [key, columnKey(key)])),
  undefined, files ? ['sha256', 'contentType'] : [])
const columns = computed(() => [cols[0], ...tools.visibleIds])
const filters = reactive<Row>({})
if (resource === 'parameters' && inject(routeLocationKey, null)?.query.groupCode === 'region') filters.groupCode = 'region'
const { rows, page, size, total, loading, load, changeSize, error, retryable, retry, emptyText } =
  usePaginatedQuery(() => path, () => filters)
const catalog = shallowRef<(Language & { active?: boolean })[]>([])
const enabled = computed(() => catalog.value.filter(item => item.active !== false))
const bundleTab = ref(texts)
const panel = ref<InstanceType<typeof BundlePanel>>()
const loadingCatalog = ref(false)
const catalogError = ref('')
const choices = computed(() => catalog.value.length ? catalog.value : activeLanguages.value)
const fileTargets = shallowRef<TransferOptions>()
const owners = computed(() => (fileTargets.value?.users ?? []).map(item => ({
  value: item.id!, label: [item.name, item.username].filter(Boolean).join(' · ') || '—',
})))
const organizations = computed(() => (fileTargets.value?.orgs ?? []).map(item => ({ value: item.id!, label: item.name?.trim() || '—' })))
function filterOptions(key: string) {
  if (key === 'ownerUserId') return owners.value
  if (key === 'orgId') return organizations.value
  return options(key, choices.value, session.dicts)
}
async function loadFileTargets() {
  if (!files || !fileAction('transfer') || fileTargets.value) return
  const epoch = session.epoch
  try {
    const result = await request<TransferOptions>('/files/transfer-options')
    if (session.epoch === epoch) fileTargets.value = result
  } catch (error) { if (session.epoch === epoch) showRequestError(error) }
}
const storageLabel = (code: string) => session.dicts.storage_provider?.find(item => item.value === code)?.label ?? '—'
const bundle = ref<Pick<Language, 'code' | 'name'>>()
const { busy: pending, confirmUpdate, toggleStatus } = useRecordAction()
const { canReset, restore } = useOverrides(pending)
const resetResource = resource === 'parameters' || resource === 'languages' || resource === 'lang-texts' ? resource : undefined
const canEdit = (row?: Row) => canWrite.value && (resource !== 'parameters' || session.isSystem || !row ||
  row.isTenantOverridable === true || (!row.builtIn && row.tenantId === session.current?.tenantId && !row.isOverridden))
const targetName = (row: Row) => relationName(row.entityId, row.targetLabel) || '—'
const saving = ref(false)
const edit = ref<{ row?: Row }>()
const form = ref<Row>({})
const file = shallowRef<File>()
const filePicker = shallowRef<HTMLInputElement>()
const failure = shallowRef<Error>()
const probe = shallowRef<StorageProbe & { provider: string }>()
const translations = texts ? useTranslationTargets(form) : undefined
const fields = computed(() => {
  const base = formFields(resource, form.value, edit.value?.row, choices.value, session.dicts)
  if (resource === 'parameters' && !session.isSystem && edit.value?.row?.builtIn) {
    for (const field of base) if (field.key !== 'defaultValue') field.disabled = true
  }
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
  if (files) void loadFileTargets()
  if (texts || bundle.value) void loadCatalog()
}
onPageVisit(refresh)

const fixedWidths: Record<string, number> = {
  ...(resource === 'parameters' && { name:224, code:256 }),
  valueType: 70, isTenantOverridable: 98, isSecret: 74, builtIn: 56, source: 85, isOverridden: 84,
  hasCredentials: 90, isDefault: languages ? (isChineseLocale() ? 96 : 152) : 82,
  status: 94, active: 118, direction: 86, publishedVersion: 88, createdAt: 158,
}
const flexibleWidths: Record<string, number> = {
  entityName: 128, fieldName: 126, langCode: 136,
  name: fixedWidths.name ?? 130, code: fixedWidths.code ?? 188,
  groupCode: 108, description: 152, defaultValue: 132, effectiveValue: 252, builtInValue: 136,
  endpoint: 161, bucket: 120, content: 188, originalName: 210, orgId: 166, ownerUserId: 166, contentType: 140,
}
function display(key: string, row: Row) {
  const value = row[key]
  if (key === 'ownerUserId' || key === 'orgId') {
    const match = filterOptions(key)?.find(item => item.value === value)
    if (match) return match.label
    const me = session.current
    if (value && key === 'ownerUserId' && value === me?.userId) return me?.realName?.trim() || me?.account || '—'
    if (value && key === 'orgId' && value === me?.orgId) return me?.orgName?.trim() || '—'
    return '—'
  }
  if (key === 'groupCode') return parameterGroupLabel(value)
  if (key === 'visibility') return session.dicts.file_visibility?.find(option => option.value === value)?.label?.trim() || '—'
  if (key === 'source') {
    if (value === 'TENANT' && !row.isOverridden) return settingSource(row)
    return value ? t('wave.source' + value, {}, '—') : '—'
  }
  if (key === 'builtInValue' && row.isSecret) return value ? t('parameters.configured') : '—'
  if (key === 'publishedVersion') return String(value ?? '—')
  if (key === 'sizeBytes') return fileSize(value)
  if (key === 'createdAt') return dateTime(value)
  if (key === 'provider') return storageLabel(value)
  if (key === 'direction' || key === 'valueType') return filterOptions(key)?.find(item => item.value === value)?.label ?? '—'
  if (key === 'active') return filterOptions(key)?.find(item => item.value === value)?.label ?? t(value ? 'status.ENABLED' : 'status.DISABLED')
  if (key === 'hasCredentials') return value == null ? '—' : t(value ? 'parameters.configured' : 'parameters.unconfigured')
  if (key === 'entityName') return translationLabel(value)
  if (key === 'fieldName' && row.entityName === 'SysErrorCode') return t('error.' + value, {}, '—')
  if (key === 'langCode') return filterOptions(key)?.find(item => item.value === value)?.label ?? '—'
  if (row.isSecret && ['defaultValue','effectiveValue'].includes(key))
    return t((row.hasSecretValue ?? !!value) ? 'parameters.configured' : 'parameters.unconfigured')
  if (resource === 'parameters' && ['defaultValue','builtInValue','effectiveValue'].includes(key))
    return parameterValueLabel(row, value, session.dicts)
  if (typeof value === 'boolean') return t(value ? 'common.yes' : 'common.no')
  if (key === 'basePath' && !value && row.provider === 'LOCAL') return t('storage.root')
  return value || '—'
}
async function start(row?: Row) {
  if (!canEdit(row) || pending.value) return
  if (files) void policy.load()
  if (row && (resource === 'parameters' || texts)) {
    pending.value = true
    try {
      const detail = await request<Row>(itemPath(row))
      if (detail?.id !== row.id || !canEdit(detail)) throw new Error(t('client.failed'))
      row = detail
    }
    catch (error) { showRequestError(error); return }
    finally { pending.value = false }
  }
  failure.value = undefined
  const draft = initialForm(resource, row, session.dicts)
  if (translations && row) {
    draft.targetLabel = targetName(row)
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
        await refreshLanguageOptions(undefined, session.current?.tenantId)
      }
      await session.reloadTranslations()
    } catch (e) { showRequestError(e) }
  }
}
const itemPath = (row: Row) => path + '/' + encodeURIComponent(row.id)
async function save() {
  if (!edit.value || saving.value || !canEdit(edit.value.row)) return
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
const protectedRow = (row: Row) => row.builtIn || (!!resetResource && !session.isSystem && (row.tenantId !== session.current?.tenantId || row.isOverridden)) || (languages && row.isDefault) || (storage && row.isDefault)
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
      await confirmAction(t('files.confirmTrash',{name:row.originalName}) + ' ' + t('wave.trashHint'), t('files.trash'),t('files.trash'))
      await request(url,{method:'DELETE'})
      await changed()
    } else if (kind === 'probe') {
      const result = await request<StorageProbe>(url + '/test', { method: 'POST' })
      probe.value = { ...result, provider: result.provider ?? row.provider }
    } else {
      if (kind === 'delete' && protectedRow(row)) return
      const name = row.name || row.originalName || [translationLabel(row.entityName), row.content, row.langCode].filter(Boolean).join(' · ')
      await confirmAction(t('common.confirmDelete', { name }),
        t('form.confirm'), t('common.delete'))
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
      <t-button theme="default" variant="text" v-for="first in [true,false]" :key="String(first)" role="tab"
        :aria-selected="bundleTab === first" @click="selectTab(first)"><template #icon><component :is="first ? Collection : Tickets" /></template>{{ t(first ? 'wave.bundle' : 'bundle.business') }}</t-button>
    </div>
    <div v-if="bundleTab" class="heading-actions">
      <t-button theme="default" variant="outline" :loading="loadingCatalog || panel?.loading" :disabled="panel?.editing()" @click="refresh"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    </div>
    <div v-else class="heading-actions">
      <t-button theme="primary" v-if="canWrite && !texts" :disabled="pending || saving" @click="start()"><template #icon><component :is="files ? Upload : Plus" /></template>
        {{ t(files ? 'files.add' : 'common.add') }}
      </t-button>
      <t-button theme="default" variant="outline" v-if="files && (session.allowed('file.view') || fileAction('purge') || fileAction('restore'))" @click="trash=true; policy.load()"><template #icon><Delete /></template>{{ t('wave.trash') }}</t-button>
      <t-button theme="default" variant="outline" v-if="resource === 'parameters' && session.allowed('settings.manage')" @click="$router.push('/open-api/settings')"><template #icon><Setting /></template>{{ t('openapi.settings.title') }}</t-button>
      <SettingsOptions v-if="resource === 'parameters'" :enterprise="!session.isSystem" :editable="canWrite" @saved="load()" />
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
        <t-option v-for="item in translationOptions()" :key="item.value" v-bind="item" />
      </AdaptiveSelect>
      <AdaptiveSelect v-else-if="filterOptions(key)" v-model="filters[key]" clearable :filterable="files" :disabled="files && !filterOptions(key)?.length" :placeholder="t(columnKey(key))" :aria-label="t(columnKey(key))">
        <t-option v-for="item in filterOptions(key)" :key="String(item.value)" v-bind="item" />
      </AdaptiveSelect>
      <ClearableInput v-else v-model="filters[key]" :placeholder="t(labelKey(key))" :aria-label="t(labelKey(key))" />
    </template>
    <div class="inline-actions filter-actions">
      <t-button theme="primary" type="submit"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
      <t-button theme="default" variant="outline" @click="reset"><template #icon><RefreshRight /></template>{{ t('common.reset') }}</t-button>
    </div>
    <template v-if="texts && canWrite" #actions>
      <t-button theme="primary" :disabled="pending || saving" @click="start()"><template #icon><Plus /></template>{{ t('common.add') }}</t-button>
    </template>
  </FilterToolbar>
  <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
  <section class="panel">
    <AdaptiveTable :loading="loading" :data="rows" row-key="id" :empty-text="emptyText" data-card-below="780">
      <RecordColumn v-for="key in columns" :key="key" :col-key="key" :title="t(columnKey(key))"
        :ellipsis="!['active','status','isDefault'].includes(key) && !(resource === 'parameters' && ['name','code','defaultValue'].includes(key))" :align="key === 'isDefault' ? 'center' : undefined"
        :width="fixedWidths[key]" :min-width="flexibleWidths[key] ?? 86"
        :class-name="['code','endpoint','basePath','sha256'].includes(key) ? 'mono' : ''">
        <template #default="{ row }">
          <RowStatusSwitch v-if="(languages && key === 'active') || (storage && key === 'status')"
            :value="row[key]" :name="row.name" :writable="canWrite" :text="languages ? display(key,row) : undefined"
            :disabled="!row.id || row.isDefault || pending || saving || loading" :toggle="next => toggle(row, next)" />
          <RowDefaultRadio v-else-if="key === 'isDefault'" :name="row.name" :selected="row.isDefault === true"
            :disabled="!canSetDefault(row)" @select="setDefault(row)" />
          <template v-else-if="key === 'entityName'">
            <span class="table-badge" :data-tone="row.entityName">{{ translationLabel(row.entityName) }}</span>
            <small class="block muted" :title="targetName(row)">{{ targetName(row) }}</small>
          </template>
          <template v-else-if="!session.isSystem && ((languages && key === 'name') || (texts && key === 'content'))">
            {{ display(key, row) }}<small class="block muted">{{ settingSource(row) }}</small>
          </template>
          <BooleanTag v-else-if="typeof row[key] === 'boolean'" :value="row[key]">{{ display(key, row) }}</BooleanTag>
          <span v-else-if="key === 'valueType'" class="table-badge">{{ display(key, row) }}</span>
          <CodeSegments v-else-if="resource === 'parameters' && key === 'code'" class="setting-value" :value="row.code" />
          <span v-else class="setting-value" :class="{ 'whitespace-normal wrap-anywhere [word-break:normal]': resource === 'parameters' && (key === 'name' || key === 'defaultValue') }">{{ display(key, row) }}</span>
        </template>
      </RecordColumn>
      <RecordColumn v-if="files || canWrite" fixed="right" class-name="operation-column" :title="t('common.actions')" :ellipsis="false"
        :width="files || storage || languages || resource === 'parameters' ? 120 : 90">
        <template #default="{ row }">
          <FileAccess v-if="files && row.id" v-slot="access" :path="itemPath(row)" :name="row.originalName" :can-preview="row.canPreview">
            <RowActions>
              <template v-if="fileAction('view') || fileAction('download')">
                <TableActionIcon action="preview" :label="t('common.preview')" v-if="row.canPreview" :disabled="access.busy" @click="access.preview" />
                <TableActionIcon action="download" :label="t('common.download')" :disabled="access.busy" :hint="row.canPreview ? undefined : t('wave.downloadInstead')" @click="access.download" />
              </template>
              <TableActionIcon action="detail" :label="t('common.detail')" :disabled="!!details" @click="details={id:row.id,transfer:false}" />
              <TableActionIcon action="transfer" :label="t('files.transfer')" v-if="fileAction('transfer')" :disabled="!!details" @click="details={id:row.id,transfer:true}" />
              <TableActionIcon action="delete" :label="t('files.trash')" v-if="fileAction('delete')" :disabled="pending" @click="action(row,'delete')" />
            </RowActions>
          </FileAccess>
          <RowActions v-else-if="!files">
            <TableActionIcon action="edit" :label="t('common.edit')" v-if="canWrite" :disabled="pending || !canEdit(row)" @click="start(row)" />
            <TableActionIcon v-if="resetResource && !session.isSystem" action="restore" :label="t('workspace.reset')"
              :disabled="loading || !canReset(resetResource, row)" @click="restore(resetResource, row, () => changed(row.code))" />
            <TableActionIcon action="bundle" :label="t('wave.bundle')" v-if="languages && canWrite" :disabled="loadingCatalog" @click="openBundle(row)" />
            <TableActionIcon action="test" :label="t('storage.test')" v-if="storage && canWrite" :disabled="pending" @click="action(row,'probe')" />
            <TableActionIcon action="delete" :label="t('common.delete')" v-if="canWrite && !(texts && !session.isSystem && protectedRow(row))" :disabled="pending || protectedRow(row)" @click="action(row,'delete')" />
          </RowActions>
        </template>
      </RecordColumn>
    </AdaptiveTable>
  </section>
  <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
  <PageDialog v-if="probe" :model-value="true" :title="t('storage.test')" width="min(480px,94vw)" @close="probe = undefined">
    <div class="grid grid-cols-1 gap-3">
      <t-alert :theme="probe.reachable ? 'success' : 'warning'"
        :title="storageLabel(probe.provider) + ' · ' + t(probe.reachable ? 'status.SUCCESS' : 'status.FAILURE')"
        :message="probe.detail || t(probe.reachable ? 'storage.reachable' : 'error.STORAGE_UNAVAILABLE')" />
      <p>{{ dateTime(probe.checkedAt) }} · {{ t('wave.latency',{ms:probe.latencyMs ?? '—'}) }}</p>
      <p style="overflow-wrap:anywhere">{{ [probe.endpoint,probe.region,probe.bucket,probe.basePath].filter(Boolean).join(' · ') || t('storage.root') }}</p>
      <p v-if="probe.provider !== 'LOCAL'">{{ t('storage.pathStyle') }} · {{ t(probe.pathStyle ? 'common.enable' : 'common.disable') }} · {{ t('wave.remoteProbe') }}</p>
    </div>
    <template #footer><t-button theme="default" variant="outline" @click="probe = undefined"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
  <FileTrash v-if="trash" :days="policy.limits.value?.recycleDays" @changed="load()" @close="trash=false" />
  <FileDetails v-if="details" v-bind="details" @changed="load()" @close="details=undefined" />
  <BundleEditor v-if="bundle" :languages="catalog" :code="bundle.code" :language-name="bundle.name" @close="bundle=undefined" @changed="load()" />
  <DynamicFormDialog v-if="edit" v-model="form" open :title="title" :fields="fields" :columns="files || texts ? 1 : 2"
    :pending="saving" :error="failure" :confirm-disabled="files && !file" :confirm-icon="files ? Upload : Check" :confirm-label="t(files ? 'common.upload' : 'common.save')" @close="close" @submit="save">
    <template #before-fields>
      <p v-if="texts && edit.row" class="full-line muted">{{ t('translation.target') }} · {{ targetName(edit.row) }}</p>
      <UploadPolicy v-if="files" :policy="policy" />
      <div v-if="files" class="flex min-w-0 flex-wrap items-center gap-2">
        <input ref="filePicker" type="file" hidden :aria-label="t('files.local')" :disabled="saving || !policy.limits.value" @change="selectFile" />
        <t-button theme="default" variant="outline" :disabled="saving || !policy.limits.value" @click="filePicker?.click()">
          <template #icon><Upload /></template>{{ t('files.local') }}
        </t-button>
        <span v-if="file" class="min-w-0 truncate" :title="file.name">{{ file.name }}</span>
      </div>
    </template>
    <template v-if="translations" #after-fields>
      <ListQueryError v-if="translations.failure.value" :error="translations.failure.value" retryable @retry="translations.reload" />
      <t-alert v-else-if="translations.notice.value" :message="translations.notice.value" theme="info" />
    </template>
  </DynamicFormDialog>
  </template>
</template>

<style scoped>
.table-badge[data-tone="SysMenu"] { background: var(--tint); color: var(--accent); }
.table-badge[data-tone="SysErrorCode"] { background: color-mix(in srgb, var(--warning) 10%, var(--panel)); color: var(--ink); }
.table-badge[data-tone="SysDictData"] { background: color-mix(in srgb, var(--good) 10%, var(--panel)); color: var(--ink); }
</style>
