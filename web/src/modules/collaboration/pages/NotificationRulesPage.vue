<script setup lang="ts">
import { RollbackIcon } from 'tdesign-icons-vue-next'
import { settingSource, useOverrides } from '../../configuration/composables/useOverrides'
import { Button as TButton, Checkbox as TCheckbox, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import SettingsOptions from '../../configuration/components/SettingsOptions.vue'

import { computed, ref, shallowRef } from 'vue'
import { NotificationIcon as Bell, CloseIcon as Close, MailIcon as Message, RefreshIcon as Refresh } from 'tdesign-icons-vue-next'
import NotificationTemplates from '../components/NotificationTemplates.vue'
import PageHeader from '../../../components/PageHeader.vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import DynamicFormDialog from '../../../components/DynamicFormDialog.vue'
import { PageDialog } from '../../../components/PageOverlays'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request } from '../../../utils/apiClient'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { onPageVisit, useSnapshot } from '../composables/useActivity'
import { t } from '../../configuration/composables/messageStore'
import { ruleDraft, ruleFields, type Rule, type RuleDraft, type DeliveryTest } from '../model/notificationRules'

const templates = ref(false)
const templateList = ref<InstanceType<typeof NotificationTemplates>>()
const path = '/notification-rules'
const session = useSessionStore()
const manage = computed(() => session.allowed('settings.manage'))
const { data, loading, error, load } = useSnapshot<Rule[]>(path)
const { busy, perform, toggleStatus } = useRecordAction()
const { canReset, restore } = useOverrides(busy)
const editing = shallowRef<Rule>()
const draft = ref<RuleDraft>()
const failure = shallowRef<Error>()
const result = shallowRef<DeliveryTest>()
const { visible: deliveries, pagination: deliveryPagination } = useLocalPagination(() => result.value?.results, [result])
const fields = computed(() => draft.value && editing.value ? ruleFields(draft.value, editing.value.hasWebhookUrl === true, session.dicts.yes_no) : [])
const channels = { inboxEnabled:'INBOX', emailEnabled:'EMAIL', webhookEnabled:'WEBHOOK' } as const
const hour = (value: number) => String(value).padStart(2, '0') + ':00'
const business = (code?: string | null) => code ? t('business.' + code, {}, '—') : '—'
onPageVisit(() => { if (!templates.value) void load() })

async function toggle(rule: Rule, enabled: boolean) {
  if (!manage.value || !rule.businessType || rule.enabled == null) return
  const { businessType } = rule
  const body = { ...ruleDraft(rule), enabled, webhookUrl: undefined }
  await toggleStatus(business(businessType), enabled,
    () => request(path + '/' + encodeURIComponent(businessType), { method:'PUT', body }), load)
}
function edit(rule: Rule) {
  if (!manage.value || busy.value || !rule.businessType) return
  draft.value = ruleDraft(rule)
  editing.value = rule
}
function resetRule() {
  return restore<Rule>('notification-rules', editing.value, async result => {
    editing.value = result
    draft.value = ruleDraft(result)
    failure.value = undefined
    await load()
  })
}
function close() {
  editing.value = undefined
  draft.value = undefined
  failure.value = undefined
}
function save() {
  const rule = editing.value
  if (!manage.value || !draft.value || !rule?.businessType) return
  const { businessType } = rule
  const data = draft.value
  if (![data.enabled, data.inboxEnabled, data.emailEnabled, data.webhookEnabled, data.reminderEnabled].every(value => typeof value === 'boolean') ||
    ![data.workdayStartHour, data.workdayEndHour, data.reminderIntervalMinutes, data.dailyReminderLimit].every(Number.isInteger)
    || !data.timeZoneId?.trim()) {
    MessagePlugin.warning(t('parameters.selectValid'))
    return
  }
  const { clearSavedUrl, ...input } = data
  const body = { ...input, timeZoneId:data.timeZoneId.trim(), webhookUrl:clearSavedUrl ? null : input.webhookUrl?.trim() || undefined }
  void perform(async () => {
    failure.value = undefined
    try {
      await request(path + '/' + encodeURIComponent(businessType), { method:'PUT', body })
      close()
      MessagePlugin.success(t('common.saved'))
      await load()
    } catch (e) { failure.value = e as Error }
  })
}
function test(rule: Rule) {
  if (!manage.value || !rule.businessType) return
  const { businessType } = rule
  void perform(async () => {
    result.value = await request<DeliveryTest>(path + '/' + encodeURIComponent(businessType) + '/test', { method:'POST' })
  }, t('notificationRules.confirm', { name:business(businessType) }))
}
const { visible, pagination } = useLocalPagination(() => data.value)
</script>

<template>
  <PageHeader :title="t('notificationRules.title')">
    <template #tabs>
      <div class="page-section-tabs section-switcher" role="tablist" :aria-label="t('notificationRules.title')">
        <t-button theme="default" variant="text" v-for="tab in [false,true]" :key="String(tab)" role="tab" :aria-selected="templates === tab"
          :disabled="busy || templateList?.busy" @click="templates = tab"><template #icon><component :is="tab ? Message : Bell" /></template>{{ t(tab ? 'templates.title' : 'notificationRules.title') }}</t-button>
      </div>
    </template>
    <template #actions>
      <t-button theme="default" variant="outline" :loading="templates ? templateList?.loading : loading" :disabled="busy || templateList?.busy"
        @click="templates ? templateList?.refresh() : load()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    </template>
  </PageHeader>
  <NotificationTemplates v-if="templates" ref="templateList" />
  <template v-else>
  <div v-if="manage && !session.allowed('settings.view') && !session.isSystem" class="toolbar">
    <div class="inline-actions toolbar-actions"><SettingsOptions enterprise editable /></div>
  </div>
  <ListQueryError :error="error" retryable @retry="load()" />
  <section class="panel rule-list">
    <AdaptiveTable :loading="loading" :data="visible" row-key="businessType" data-card-below="780" :empty-text="t('common.noRecords')">
      <RecordColumn :title="t('settings.bizType')" min-width="155">
        <template #default="{ row }"><b>{{ business(row.businessType) }}</b><small v-if="!session.isSystem" class="block muted">{{ settingSource(row) }}</small></template>
      </RecordColumn>
      <RecordColumn :title="t('common.status')" min-width="108">
        <template #default="{ row }">
          <span v-if="row.enabled == null">—</span>
          <RowStatusSwitch v-else :value="row.enabled" :name="business(row.businessType)" :writable="manage"
            :disabled="busy || loading" :toggle="next => toggle(row as Rule, next)" />
        </template>
      </RecordColumn>
      <RecordColumn :title="t('notificationRules.channels')" min-width="205">
        <template #default="{ row }">
          <div class="channels flex flex-wrap gap-2">
            <template v-for="(label, key) in channels" :key="key">
              <t-tag variant="light-outline" theme="primary" v-if="row[key]">{{ t('notificationRules.' + label) }}</t-tag>
            </template>
            <span v-if="!row.inboxEnabled && !row.emailEnabled && !row.webhookEnabled">—</span>
          </div>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('notificationRules.window')" min-width="170">
        <template #default="{ row }">
          <template v-if="row.workdayStartHour != null && row.workdayEndHour != null">
            {{ hour(row.workdayStartHour) }} – {{ hour(row.workdayEndHour) }}
            <small class="muted block truncate">{{ row.timeZoneId }}</small>
          </template>
          <span v-else>—</span>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('notificationRules.reminderEnabled')" min-width="175">
        <template #default="{ row }">
          <span v-if="row.reminderEnabled === false">{{ t('status.DISABLED') }}</span>
          <span v-else-if="row.reminderEnabled && row.reminderIntervalMinutes != null && row.dailyReminderLimit != null">
            {{ t('notificationRules.frequency', { interval:row.reminderIntervalMinutes, limit:row.dailyReminderLimit }) }}
          </span>
          <span v-else>—</span>
        </template>
      </RecordColumn>
      <RecordColumn v-if="manage" fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')" width="90">
        <template #default="{ row }">
          <TableActionIcon action="edit" :label="t('common.edit')" :disabled="busy || loading" @click="edit(row as Rule)" />
          <TableActionIcon action="send" :label="t('notificationRules.test')" :disabled="busy || loading || row.enabled == null" @click="test(row as Rule)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <DynamicFormDialog v-if="editing && draft" :key="String(editing.isOverridden)" v-model="draft" open width="min(720px, calc(100dvw - 32px))" :title="business(editing.businessType)"
    :columns="2" :fields="fields" :pending="busy" :error="failure" :confirm-label="t('common.save')" @submit="save" @close="close">
    <template v-if="!session.isSystem" #before-fields>
      <div class="full-line inline-actions">
        {{ settingSource(editing) }}
        <t-button theme="default" variant="outline" :disabled="!canReset('notification-rules',editing)" @click="resetRule">
          <template #icon><RollbackIcon /></template>{{ t('workspace.reset') }}
        </t-button>
      </div>
    </template>
    <template #after-fields>
      <t-checkbox v-if="editing.hasWebhookUrl" class="clear-webhook"
        v-model="draft.clearSavedUrl" :disabled="busy || draft.webhookEnabled !== false || !!draft.webhookUrl?.trim()">{{ t('notificationRules.clearUrl') }}</t-checkbox>
    </template>
  </DynamicFormDialog>
  <PageDialog v-if="result" :model-value="true" :title="t('notificationRules.test') + ' · ' + business(result.businessType)"
    width="min(760px,94vw)" @close="result = undefined">
    <AdaptiveTable :data="deliveries" row-key="channel" size="small" data-card-below="520">
      <RecordColumn :title="t('wave.channel')" min-width="136">
        <template #default="{ row }">{{ t('notificationRules.' + row.channel, {}, '—') }}</template>
      </RecordColumn>
      <RecordColumn :title="t('messages.delivery')" min-width="156">
        <template #default="{ row }">
          <t-tag variant="light-outline" :theme="row.status === 'DISABLED' ? 'default' : row.status === 'SENT' ? 'success' : 'warning'">{{ row.status === 'DISABLED' ? t('status.DISABLED') : t('delivery.' + row.status, {}, '—') }}</t-tag>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('common.message')" min-width="208">
        <template #default="{ row }">{{ row.message && row.message !== row.status ? row.message : '—' }}</template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination v-bind="deliveryPagination" />
    <template #footer><t-button theme="default" variant="outline" @click="result = undefined"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
  </template>
</template>
<style scoped>
/* Confine the previous desktop table width until the resize observer switches to cards. */
@media (max-width: 780px) {
  .rule-list { min-inline-size:0; max-inline-size:100%; overflow-x:auto }
}
.clear-webhook { grid-column:1/-1; max-width:100%; height:auto; white-space:normal; overflow-wrap:anywhere }
.clear-webhook :deep(.t-checkbox__label) { min-width:0; white-space:normal }
small { display:block }
</style>
