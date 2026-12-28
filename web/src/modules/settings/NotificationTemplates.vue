<script setup lang="ts">
import { Check, Close, Plus, RefreshRight, Search, View } from '@element-plus/icons-vue'
import { computed, nextTick, ref, watch } from 'vue'
import { ElCollapseTransition, ElButton, ElInput, ElMessage, ElOption, ElSwitch, ElTableColumn, ElTag, ElLoadingDirective as vLoading } from 'element-plus'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ListPagination from '../../components/ListPagination.vue'
import RowStatusSwitch from '../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { PageDialog } from '../../components/PageOverlays'
import { usePageGuard } from '../../hooks/workspaceState'
import { confirmFormClose } from '../../hooks/useUnsavedForm'
import { useRecordAction } from '../../hooks/useRecordAction'
import { request } from '../../utils/apiClient'
import { sanitizeHtml } from '../../utils/sanitizeHtml'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import { useSessionStore } from '../identity/stores/sessionStore'
import { activeLanguages } from '../localization/activeLanguages'
import { localeState, t } from '../localization/messages'
import type { NotificationTemplateView, NotificationTemplateInput, RenderedNotification } from '../../types/v1.generated'

const session = useSessionStore()
const manage = computed(() => session.allowed('settings.manage'))
const path = '/notification-templates'
const { data, load, error, loading } = useSnapshot<NotificationTemplateView[]>(path)
const { busy, perform, toggleStatus } = useRecordAction()
const filters = ref({language:localeState.code,channel:'',businessType:''})
const types = ref<string[]>([])
const channels = ref<string[]>([])
const business = (code:string) => t('business.'+code,{},code)
const channel = (code:string) => session.dicts.notify_channel?.find(item=>item.value===code)?.label
  ?? t('notificationRules.'+code,{},code)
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
const title = ref<InstanceType<typeof ElInput>>()
const body = ref<InstanceType<typeof ElInput>>()
const identity = (row:NotificationTemplateView) => ({businessType:row.businessType,channel:row.channel,language:row.language})
let initial = ''
const dirty = () => !!draft.value && JSON.stringify(draft.value) !== initial
usePageGuard(dirty,()=>busy.value)
watch(()=>[draft.value?.titleTemplate,draft.value?.bodyTemplate],()=>{ preview.value = undefined })
function templateInput(row: NotificationTemplateView) {
  const {titleTemplate,bodyTemplate,enabled,remark} = row
  return {...identity(row),titleTemplate,bodyTemplate,enabled,remark,version:row.customized ? row.version : 0}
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
  const control = focused === 'titleTemplate' ? title.value?.input : body.value?.textarea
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
    ElMessage.success(t('common.saved'))
    await search()
  })
}
const { visible, pagination } = useLocalPagination(() => data.value, [
  () => filters.value.language, () => filters.value.channel, () => filters.value.businessType,
])
</script>
<template>
  <section class="panel">
    <form class="toolbar" @submit.prevent="search">
      <AdaptiveSelect v-model="filters.language" :aria-label="t('common.language')">
        <el-option v-for="lang in activeLanguages" :key="lang.code" :value="lang.code" :label="lang.name+' ('+lang.code+')'" />
      </AdaptiveSelect>
      <AdaptiveSelect v-model="filters.channel" clearable :aria-label="t('templates.channel')" :placeholder="t('templates.channel')">
        <el-option value="" :label="t('bundle.all')" />
        <el-option v-for="code in channels" :key="code" :value="code" :label="channel(code)" />
      </AdaptiveSelect>
      <AdaptiveSelect v-model="filters.businessType" clearable :aria-label="t('settings.bizType')" :placeholder="t('settings.bizType')">
        <el-option v-for="code in types" :key="code" :value="code" :label="business(code)" />
      </AdaptiveSelect>
      <div class="inline-actions filter-actions">
        <el-button :icon="Search" native-type="submit" type="primary" :loading="loading">{{ t('common.search') }}</el-button>
        <el-button :icon="RefreshRight" @click="filters={language:localeState.code,channel:'',businessType:''}; search()">{{ t('common.reset') }}</el-button>
      </div>
    </form>
    <ListQueryError :error="error" retryable @retry="search" />
    <AdaptiveTable v-loading="loading" :data="visible" data-card-below="780">
      <el-table-column :label="t('settings.bizType')" min-width="145"><template #default="{row}">{{ business(row.businessType) }}</template></el-table-column>
      <el-table-column :label="t('templates.channel')" width="112"><template #default="{row}">{{ channel(row.channel) }}</template></el-table-column>
      <el-table-column :label="t('common.language')" prop="language" width="124" />
      <el-table-column :label="t('templates.subject')" prop="titleTemplate" min-width="208" />
      <el-table-column :label="t('common.source')" width="134">
        <template #default="{row}"><el-tag :type="row.customized?'primary':'info'">{{ t(row.customized?'bundle.custom':'bundle.builtin') }}</el-tag></template>
      </el-table-column>
      <el-table-column :label="t('common.status')" width="110">
        <template #default="{row}">
          <RowStatusSwitch :value="row.enabled" :name="business(row.businessType)" :writable="manage"
            :disabled="busy || loading" :toggle="next => toggle(row, next)" />
        </template>
      </el-table-column>
      <el-table-column fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')" width="90">
        <template #default="{row}">
          <TableActionIcon :action="manage?'edit':'detail'" :label="t(manage?'common.edit':'common.view')" :disabled="busy" @click="open(row)" />
        </template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <PageDialog v-if="draft && selected" :model-value="true" :title="t('templates.title')" width="min(660px,94vw)" :before-close="close">
    <div class="template-fields">
      <strong>{{ business(draft.businessType!) }} · {{ channel(draft.channel!) }} · {{ draft.language }}</strong>
      <label>{{ t('templates.subject') }}
        <el-input ref="title" v-model="draft.titleTemplate" :readonly="!manage || busy" maxlength="200" @focus="focused='titleTemplate'" />
      </label>
      <label>{{ t('templates.body') }}
        <el-input ref="body" v-model="draft.bodyTemplate" type="textarea" :rows="5" :readonly="!manage || busy" maxlength="2000" @focus="focused='bodyTemplate'" />
      </label>
      <div class="variables">
        <span>{{ t('templates.vars') }}</span>
        <el-button :icon="Plus" v-for="item in selected.variables" :key="item.name!" :disabled="!manage || busy" @mousedown.prevent @click="insert(item.name!)"><code>{{ item.name }}</code> · {{ item.description }}</el-button>
      </div>
      <label>{{ t('platform.remark') }}<el-input v-model="draft.remark" :readonly="!manage || busy" maxlength="255" /></label>
      <div class="switch-field">
        <span>{{ t('common.enable') }}</span>
        <el-switch v-model="draft.enabled" :aria-label="t('common.enable')" :disabled="!manage || busy" />
      </div>
      <el-collapse-transition>
        <article v-if="preview" aria-live="polite">
          <strong>{{ preview.title }}</strong>
          <div v-if="draft.channel === 'EMAIL'" class="email-preview" v-html="sanitizeHtml(preview.body ?? '')" />
          <p v-else>{{ preview.body }}</p>
        </article>
      </el-collapse-transition>
    </div>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="close">{{ t(manage ? 'common.cancel' : 'common.close') }}</el-button>
      <el-button :icon="View" :disabled="busy || !valid" @click="renderSample">{{ t('templates.preview') }}</el-button>
      <el-button :icon="Check" v-if="manage" type="primary" :disabled="!valid || !dirty()" :loading="busy" @click="save">{{ t('common.save') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.template-fields { display:grid; grid-template-columns:minmax(0,1fr); gap:12px; overflow-wrap:anywhere }
.switch-field { display:flex; align-items:center; gap:8px }
.variables { display:flex; flex-wrap:wrap; align-items:center; gap:6px; font-size:12px }
.variables .el-button { padding:4px 7px; font-size:12px; text-align:start }
article { padding:12px; background:var(--sub); border-radius:8px; white-space:pre-wrap }
.email-preview { margin-block-start:8px; white-space:normal; overflow-wrap:anywhere; overflow-x:auto }
</style>
