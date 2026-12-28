<script setup lang="ts">
import TableEmpty from '../../components/TableEmpty.vue'
import RowStatusSwitch from '../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import SettingsOptions from './SettingsOptions.vue'

import { computed, ref, shallowRef } from 'vue'
import { ElButton, ElMessage, ElTableColumn, ElTag, ElLoadingDirective as vLoading } from 'element-plus'
import { Bell, Close, Message, Refresh } from '@element-plus/icons-vue'
import NotificationTemplates from './NotificationTemplates.vue'
import PageHeader from '../../components/PageHeader.vue'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ListPagination from '../../components/ListPagination.vue'
import DynamicFormDialog from '../../components/DynamicFormDialog.vue'
import { PageDialog } from '../../components/PageOverlays'
import ListQueryError from '../../components/ListQueryError.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import { request } from '../../utils/apiClient'
import { useSessionStore } from '../identity/stores/sessionStore'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import { t } from '../localization/messages'
import { ruleDraft, ruleFields, type Rule, type RuleInput, type DeliveryTest } from './notificationRules'

const templates = ref(false)
const templateList = ref<InstanceType<typeof NotificationTemplates>>()
const path = '/notification-rules'
const session = useSessionStore()
const manage = computed(() => session.allowed('settings.manage'))
const { data, loading, error, load } = useSnapshot<Rule[]>(path)
const { busy, perform, toggleStatus } = useRecordAction()
const editing = shallowRef<Rule>()
const draft = ref<RuleInput>()
const failure = shallowRef<Error>()
const result = shallowRef<DeliveryTest>()
const fields = computed(() => draft.value && editing.value ? ruleFields(draft.value, editing.value.hasWebhookUrl) : [])
const channels = { inboxEnabled:'INBOX', emailEnabled:'EMAIL', webhookEnabled:'WEBHOOK' } as const
const hour = (value: number) => String(value).padStart(2, '0') + ':00'
const business = (code: string) => t('business.' + code, {}, code)
onPageVisit(() => { if (!templates.value) void load() })

async function toggle(rule: Rule, enabled: boolean) {
  if (!manage.value) return
  const body = { ...ruleDraft(rule), enabled, webhookUrl: undefined }
  await toggleStatus(business(rule.businessType), enabled,
    () => request(path + '/' + encodeURIComponent(rule.businessType), { method:'PUT', body }), load)
}
function edit(rule: Rule) {
  if (!manage.value || busy.value) return
  draft.value = ruleDraft(rule)
  editing.value = rule
}
function close() {
  editing.value = undefined
  draft.value = undefined
  failure.value = undefined
}
function save() {
  const rule = editing.value
  if (!manage.value || !draft.value || !rule) return
  const data = draft.value
  if (![data.enabled, data.inboxEnabled, data.emailEnabled, data.webhookEnabled, data.reminderEnabled].every(value => typeof value === 'boolean') ||
    ![data.workdayStartHour, data.workdayEndHour, data.reminderIntervalMinutes, data.dailyReminderLimit].every(Number.isInteger)
    || !data.timeZoneId?.trim()) {
    ElMessage.warning(t('parameters.selectValid'))
    return
  }
  const body = { ...draft.value, timeZoneId:draft.value.timeZoneId.trim(), webhookUrl:draft.value.webhookUrl?.trim() || undefined }
  void perform(async () => {
    failure.value = undefined
    try {
      await request(path + '/' + encodeURIComponent(rule.businessType), { method:'PUT', body })
      close()
      ElMessage.success(t('common.saved'))
      await load()
    } catch (e) { failure.value = e as Error }
  })
}
function test(rule: Rule) {
  if (!manage.value) return
  void perform(async () => {
    result.value = await request<DeliveryTest>(path + '/' + encodeURIComponent(rule.businessType) + '/test', { method:'POST' })
  }, t('notificationRules.confirm', { name:business(rule.businessType) }))
}
const { visible, pagination } = useLocalPagination(() => data.value)
</script>

<template>
  <PageHeader :title="t('notificationRules.title')">
    <template #tabs>
      <div class="page-section-tabs section-switcher" role="tablist" :aria-label="t('notificationRules.title')">
        <el-button text :icon="tab ? Message : Bell" v-for="tab in [false,true]" :key="String(tab)" role="tab" :aria-selected="templates === tab"
          :disabled="busy || templateList?.busy" @click="templates = tab">{{ t(tab ? 'templates.title' : 'notificationRules.title') }}</el-button>
      </div>
    </template>
    <template #actions>
      <el-button :icon="Refresh" :loading="templates ? templateList?.loading : loading" :disabled="busy || templateList?.busy"
        @click="templates ? templateList?.refresh() : load()">{{ t('common.refresh') }}</el-button>
    </template>
  </PageHeader>
  <NotificationTemplates v-if="templates" ref="templateList" />
  <template v-else>
  <div v-if="manage && !session.allowed('settings.view') && !session.tenant?.isPlatform" class="toolbar">
    <div class="inline-actions toolbar-actions"><SettingsOptions enterprise editable /></div>
  </div>
  <ListQueryError :error="error" retryable @retry="load()" />
  <section class="panel">
    <AdaptiveTable v-loading="loading" :data="visible" row-key="businessType" data-card-below="780" :empty-text="t('common.noRecords')">
      <el-table-column :label="t('settings.bizType')" min-width="155">
        <template #default="{ row }"><b>{{ business(row.businessType) }}</b></template>
      </el-table-column>
      <el-table-column :label="t('common.status')" min-width="108">
        <template #default="{ row }">
          <RowStatusSwitch :value="row.enabled" :name="business(row.businessType)" :writable="manage"
            :disabled="busy || loading" :toggle="next => toggle(row as Rule, next)" />
        </template>
      </el-table-column>
      <el-table-column :label="t('notificationRules.channels')" min-width="205">
        <template #default="{ row }">
          <div class="channels">
            <template v-for="(label, key) in channels" :key="key">
              <el-tag v-if="row[key]" size="small">{{ t('notificationRules.' + label) }}</el-tag>
            </template>
            <span v-if="!row.inboxEnabled && !row.emailEnabled && !row.webhookEnabled">—</span>
          </div>
        </template>
      </el-table-column>
      <el-table-column :label="t('notificationRules.window')" min-width="170">
        <template #default="{ row }">
          {{ hour(row.workdayStartHour) }} – {{ hour(row.workdayEndHour) }}
          <small class="muted">{{ row.timeZoneId }}</small>
        </template>
      </el-table-column>
      <el-table-column :label="t('notificationRules.reminderEnabled')" min-width="175">
        <template #default="{ row }">
          {{ row.reminderEnabled ? t('notificationRules.frequency', { interval:row.reminderIntervalMinutes, limit:row.dailyReminderLimit }) : t('status.DISABLED') }}
        </template>
      </el-table-column>
      <el-table-column v-if="manage" fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')" width="90">
        <template #default="{ row }">
          <TableActionIcon action="edit" :label="t('common.edit')" :disabled="busy || loading" @click="edit(row as Rule)" />
          <TableActionIcon action="send" :label="t('notificationRules.test')" :disabled="busy || loading" @click="test(row as Rule)" />
        </template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <DynamicFormDialog v-if="editing && draft" v-model="draft" open :title="business(editing.businessType)"
    :columns="2" :fields="fields" :pending="busy" :error="failure" :confirm-label="t('common.save')" @submit="save" @close="close" />
  <PageDialog v-if="result" :model-value="true" :title="t('notificationRules.test') + ' · ' + business(result.businessType)"
    width="min(550px,94vw)" @close="result = undefined">
    <TableEmpty v-if="!result.results.length" />
    <article v-for="delivery in result.results" :key="delivery.channel">
      <b>{{ t('notificationRules.' + delivery.channel, {}, delivery.channel) }}</b>
      <el-tag :type="delivery.status === 'SENT' ? 'success' : 'warning'">{{ delivery.status === 'DISABLED' ? t('status.DISABLED') : t('delivery.' + delivery.status, {}, delivery.status) }}</el-tag>
      <p v-if="delivery.message && delivery.message !== delivery.status">{{ delivery.message }}</p>
    </article>
    <template #footer><el-button :icon="Close" @click="result = undefined">{{ t('common.close') }}</el-button></template>
  </PageDialog>
  </template>
</template>
<style scoped>
.channels { display:flex; gap:5px; flex-wrap:wrap }
small { display:block }
article { padding-block:10px; overflow-wrap:anywhere }
article + article { border-top:1px solid var(--border) }
article b { margin-inline-end:10px }
article p { margin-block:5px 0; color:var(--muted) }
</style>
