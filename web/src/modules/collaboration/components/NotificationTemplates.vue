<script setup lang="ts">
import { settingSource, useOverrides } from '../../configuration/composables/useOverrides'
import { Button as TButton, Input as TInput, Option as TOption, Switch as TSwitch, Tag as TTag, Textarea as TTextarea, MessagePlugin } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { CheckIcon as Check, CloseIcon as Close, AddIcon as Plus, RefreshIcon as RefreshRight, SearchIcon as Search, BrowseIcon as View } from 'tdesign-icons-vue-next'
import { computed, nextTick, ref, watch } from 'vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { PageDialog } from '../../../components/PageOverlays'
import { usePageGuard } from '../../../hooks/workspaceState'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request } from '../../../utils/apiClient'
import { sanitizeHtml } from '../../../utils/sanitizeHtml'
import { onPageVisit, useSnapshot } from '../composables/useActivity'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { activeLanguages } from '../../configuration/composables/activeLanguagesStore'
import { localeState, t } from '../../configuration/composables/messageStore'
import type { NotificationTemplateView, NotificationTemplateInput, RenderedNotification } from '../../../types/v1.generated'

const session = useSessionStore()
const manage = computed(() => session.allowed('settings.manage'))
const path = '/notification-templates'
const { data, load, error, loading } = useSnapshot<NotificationTemplateView[]>(path)
const { busy, perform, toggleStatus } = useRecordAction()
const { canReset, restore } = useOverrides(busy)
const filters = ref({language:localeState.code,channel:'',businessType:''})
const types = ref<string[]>([])
const channels = ref<string[]>([])
const business = (code:string) => t('business.'+code,{},'—')
const channel = (code:string) => session.dicts.notify_channel?.find(item=>item.value===code)?.label
  ?? t('notificationRules.'+code,{},'—')
async function search() {
  const {language,channel,businessType} = filters.value
  if (await load({language,channel:channel || undefined,businessType:businessType || undefined}) && !businessType && !channel) {
    types.value = [...new Set((data.value ?? []).map(row=>row.businessType!))]
    // 用模板目录限定可选渠道，避免把仅支持投递的机器人渠道列入模板。
    channels.value = [...new Set((data.value ?? []).flatMap(row=>row.channel ? [row.channel] : []))]
  }
}
onPageVisit(search)
defineExpose({ refresh:search, loading, busy })
const selected = ref<NotificationTemplateView>()
const draft = ref<Partial<NotificationTemplateInput>>()
const preview = ref<RenderedNotification>()
type Field = 'titleTemplate' | 'bodyTemplate'
let focused:Field = 'bodyTemplate'
const title = ref<InstanceType<typeof TInput>>()
const body = ref<InstanceType<typeof TTextarea>>()
const identity = (row:NotificationTemplateView) => ({businessType:row.businessType,channel:row.channel,language:row.language})
let initial = ''
const dirty = () => !!draft.value && JSON.stringify(draft.value) !== initial
usePageGuard(dirty,()=>busy.value)
watch(()=>[draft.value?.titleTemplate,draft.value?.bodyTemplate],()=>{ preview.value = undefined })
function templateInput(row: NotificationTemplateView) {
  const {titleTemplate,bodyTemplate,enabled,remark} = row
  return {...identity(row),titleTemplate,bodyTemplate,enabled,remark,version:row.version}
}
async function toggle(row: NotificationTemplateView, enabled: boolean) {
  if (!manage.value) return
  const name = [business(row.businessType!), channel(row.channel!), row.language].join(' · ')
  const body = { ...templateInput(row), enabled }
  await toggleStatus(name, enabled, () => request(path, { method:'PUT', body }), search)
}
function open(row:NotificationTemplateView) {
  selected.value = row
  draft.value = templateInput(row)
  initial = JSON.stringify(draft.value)
  focused = 'bodyTemplate'
  preview.value = undefined
}
async function close() {
  if (await confirmFormClose(dirty(),busy.value)) draft.value = undefined
}
async function insert(name:string) {
  if (!draft.value || !manage.value || busy.value) return
  const control = focused === 'titleTemplate' ? title.value?.$el.querySelector('input') : body.value?.$el.querySelector('textarea')
  const text = draft.value[focused] ?? ''
  const start = control?.selectionStart ?? text.length
  const token = '{{'+name+'}}'
  draft.value[focused] = text.slice(0,start)+token+text.slice(control?.selectionEnd ?? start)
  await nextTick()
  control?.focus()
  control?.setSelectionRange(start+token.length,start+token.length)
}
const valid = computed(()=>typeof draft.value?.enabled === 'boolean' && draft.value.titleTemplate?.trim() && draft.value.bodyTemplate?.trim())
function renderSample() {
  const row = draft.value
  if (!row || !valid.value) return
  void perform(async()=>{
    const {titleTemplate,bodyTemplate} = row
    preview.value = await request<RenderedNotification>(path+'/preview',{method:'POST',body:{...identity(row),titleTemplate,bodyTemplate,variables:{}}})
  })
}
function save() {
  if (!manage.value || !valid.value || !dirty()) return
  void perform(async()=>{
    await request(path,{method:'PUT',body:{...draft.value}})
    draft.value = undefined
    MessagePlugin.success(t('common.saved'))
    await search()
  })
}
const { visible, pagination } = useLocalPagination(() => data.value?.map(row => ({
  ...row, templateKey: JSON.stringify(identity(row)),
})), [
  () => filters.value.language, () => filters.value.channel, () => filters.value.businessType,
])
</script>
<template>
  <section class="panel">
    <form class="toolbar" @submit.prevent="search">
      <AdaptiveSelect v-model="filters.language" :aria-label="t('common.language')">
        <t-option v-for="lang in activeLanguages" :key="lang.code" :value="lang.code" :label="lang.name+' ('+lang.code+')'" />
      </AdaptiveSelect>
      <AdaptiveSelect v-model="filters.channel" clearable :aria-label="t('templates.channel')" :placeholder="t('templates.channel')">
        <t-option value="" :label="t('bundle.all')" />
        <t-option v-for="code in channels" :key="code" :value="code" :label="channel(code)" />
      </AdaptiveSelect>
      <AdaptiveSelect v-model="filters.businessType" clearable :aria-label="t('settings.bizType')" :placeholder="t('settings.bizType')">
        <t-option v-for="code in types" :key="code" :value="code" :label="business(code)" />
      </AdaptiveSelect>
      <div class="inline-actions filter-actions">
        <t-button theme="primary" type="submit" :loading="loading"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
        <t-button theme="default" variant="outline" @click="filters={language:localeState.code,channel:'',businessType:''}; search()"><template #icon><RefreshRight /></template>{{ t('common.reset') }}</t-button>
      </div>
    </form>
    <ListQueryError :error="error" retryable @retry="search" />
    <AdaptiveTable :loading="loading" :data="visible" row-key="templateKey" data-card-below="780">
      <RecordColumn :title="t('settings.bizType')" min-width="145"><template #default="{row}">{{ business(row.businessType) }}</template></RecordColumn>
      <RecordColumn :title="t('templates.channel')" width="112"><template #default="{row}">{{ channel(row.channel) }}</template></RecordColumn>
      <RecordColumn :title="t('common.language')" col-key="language" width="124" />
      <RecordColumn :title="t('templates.subject')" col-key="titleTemplate" min-width="208" />
      <RecordColumn :title="t('common.source')" width="160">
        <template #default="{row}"><t-tag variant="light-outline" :theme="row.customized?'primary':'default'">{{ session.isSystem && row.customized ? t('bundle.custom') : settingSource(row) }}</t-tag></template>
      </RecordColumn>
      <RecordColumn :title="t('common.status')" width="128">
        <template #default="{row}">
          <RowStatusSwitch :value="row.enabled" :name="business(row.businessType)" :writable="manage"
            :disabled="busy || loading" :toggle="next => toggle(row, next)" />
        </template>
      </RecordColumn>
      <RecordColumn fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')" width="90">
        <template #default="{row}">
          <TableActionIcon v-if="!session.isSystem" action="restore" :label="t('workspace.reset')"
            :disabled="loading || !canReset('notification-templates',row)" @click="restore('notification-templates',row,search)" />
          <TableActionIcon :action="manage?'edit':'detail'" :label="t(manage?'common.edit':'common.view')" :disabled="busy" @click="open(row)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <PageDialog v-if="draft && selected" :model-value="true" :title="t('templates.title')" width="min(660px,94vw)" :before-close="close">
    <div class="template-fields">
      <strong>{{ business(draft.businessType!) }} · {{ channel(draft.channel!) }} · {{ draft.language }}</strong>
      <label>{{ t('templates.subject') }}
        <t-input v-native-field ref="title" :model-value="draft.titleTemplate ?? undefined" @update:model-value="draft.titleTemplate = String($event)" :readonly="!manage || busy" :maxlength="200" @focus="focused='titleTemplate'" />
      </label>
      <label>{{ t('templates.body') }}
        <t-textarea v-native-field ref="body" :model-value="draft.bodyTemplate ?? undefined" @update:model-value="draft.bodyTemplate = String($event)" :rows="5" :readonly="!manage || busy" :maxlength="2000" @focus="focused='bodyTemplate'" />
      </label>
      <div class="variables flex flex-wrap items-center gap-2 text-xs">
        <span>{{ t('templates.vars') }}</span>
        <t-button theme="default" variant="outline" v-for="item in selected.variables" :key="item.name!" :disabled="!manage || busy" @mousedown.prevent @click="insert(item.name!)"><template #icon><Plus /></template><code>{{ item.name }}</code> · {{ item.description }}</t-button>
      </div>
      <label>{{ t('platform.remark') }}<t-input v-native-field :model-value="draft.remark ?? undefined" @update:model-value="draft.remark = String($event)" :readonly="!manage || busy" :maxlength="255" /></label>
      <div class="switch-field flex items-center gap-2">
        <span>{{ t('common.enable') }}</span>
        <t-switch role="switch" :aria-checked="!!draft.enabled" v-model="draft.enabled" :aria-label="t('common.enable')" :disabled="!manage || busy" />
      </div>
      <Transition name="form-feedback">
        <article v-if="preview" aria-live="polite">
          <strong>{{ preview.title }}</strong>
          <div v-if="draft.channel === 'EMAIL'" class="email-preview" v-html="sanitizeHtml(preview.body ?? '')" />
          <p v-else>{{ preview.body }}</p>
        </article>
      </Transition>
    </div>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="busy" @click="close"><template #icon><Close /></template>{{ t(manage ? 'common.cancel' : 'common.close') }}</t-button>
      <t-button theme="default" variant="outline" :disabled="busy || !valid" @click="renderSample"><template #icon><View /></template>{{ t('templates.preview') }}</t-button>
      <t-button theme="primary" v-if="manage" :disabled="!valid || !dirty()" :loading="busy" @click="save"><template #icon><Check /></template>{{ t('common.save') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.template-fields { display:grid; grid-template-columns:minmax(0,1fr); gap:12px; overflow-wrap:anywhere }
.template-fields label { display:grid; gap:8px; font-size:var(--td-font-size-body-small); font-weight:500; color:var(--text) }
.variables .t-button {
  height:auto; min-height:28px; max-width:100%; padding:4px 8px; font-size:var(--td-font-size-body-small);
  text-align:start; white-space:normal; overflow-wrap:anywhere;
}
.variables :deep(.t-button__text) { flex-wrap:wrap; white-space:normal }
.variables code { min-width:0; white-space:normal }
article p { margin-block-start:8px }
article { padding:12px; background:var(--sub); border-radius:8px; white-space:pre-wrap }
.email-preview { margin-block-start:8px; white-space:normal; overflow-wrap:anywhere; overflow-x:auto }
</style>
