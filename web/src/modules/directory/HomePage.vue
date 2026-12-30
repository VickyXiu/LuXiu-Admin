<script setup lang="ts">
import { Button as TButton, Progress as TProgress } from 'tdesign-vue-next'
import { ref, computed, useId } from 'vue'
import NoticeDetail from '../collaboration/NoticeDetail.vue'
import HistoryDialog from '../collaboration/HistoryDialog.vue'
import { NotificationIcon as Bell, CalendarIcon as Calendar, CheckCircleIcon as CircleCheck, ViewListIcon as List, MailIcon as Message, RefreshIcon as Refresh, CheckIcon as Check, SendIcon as Promotion, SealIcon as Stamp, TaskIcon as Tickets, UserIcon as User, BrowseIcon as View, ErrorCircleIcon as Warning } from 'tdesign-icons-vue-next'
import AccountAvatar from '../../components/AccountAvatar.vue'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { dateTime } from '../../utils/displayFormatters'
import { onPageVisit, useSnapshot, useActivity } from '../collaboration/activity'
import { safeTarget, groupPath, noticeInbox, noticeId, resolveNotificationAction, type Summary, type Business } from '../collaboration/model'
import ShortcutCard from '../collaboration/ShortcutCard.vue'
import ExpiryCard from '../collaboration/ExpiryCard.vue'
import WorkbenchCharts from '../collaboration/WorkbenchCharts.vue'
import OfflineIcon from '../menu/OfflineIcon.vue'
import { numberLabel, ratioLabel } from '../operations/monitorFormat'
import SysDict from '../../components/SysDict.vue'
import ListQueryError from '../../components/ListQueryError.vue'

const session = useSessionStore()
const { data, error, loading, load, replace } = useSnapshot<Summary>('/workbench/summary')
const activity = useActivity()
onPageVisit(load, activity.pending)
const deliveries = ref(false)
const reading = ref('')
const tasks = computed(() => data.value?.todos.items.map(item => {
  const icon = ['NOTICE_APPROVAL','OA_APPROVAL'].includes(item.businessType) ? Stamp : item.businessType === 'NOTICE_PUBLISH' ? Promotion
    : item.businessType === 'NOTICE_RECEIPT' ? Check : View
  const target = resolveNotificationAction(item)
  if (item.businessType === 'NOTICE_RECEIPT' && target?.kind !== 'notice-dialog' && noticeId(item.businessId)) {
    return { item, icon, target:{ kind:'notice-dialog', id:item.businessId } as const }
  }
  return { item, icon, target }
}))
const name = computed(() => data.value?.identity.realName || session.current?.realName || session.current?.account)
function greeting() {
  const hour = new Date().getHours()
  const period = hour < 11 ? 'morning' : hour < 14 ? 'noon' : hour < 18 ? 'afternoon' : 'evening'
  return name.value ? t('dashboard.' + period, { name: name.value }) : t('workbench.home.title')
}
const metrics = [
  ['tenants', 'wave.tenants', '/tenants', 'ri:building-2-line'],
  ['orgs', 'wave.orgs', '/orgs', 'ri:organization-chart'],
  ['users', 'wave.users', '/users', 'ri:team-line'],
  ['enabledUsers', 'wave.enabledUsers', '/users', 'ri:user-follow-line'],
  ['roles', 'wave.roles', '/roles', 'ri:shield-user-line'],
  ['positions', 'workbench.positions', '/positions', 'ri:briefcase-4-line'],
  ['onlineSessions', 'workbench.onlineSessions', '/online-users', 'ri:computer-line'],
] as const
const visibleMetrics = computed(() => metrics.flatMap(([key, label, path, icon]) => {
  const value = data.value?.statistics?.[key]
  // 拥有全量账号权限的企业管理员能看到会话数，但未必有运维页权限。
  const to = key === 'onlineSessions' && !session.allowed('ops.view') ? undefined : path
  return value == null ? [] : [{ key, label, to, icon, value }]
}))
function accountShare(enabled?: number | null, total?: number | null) {
  return enabled != null && total != null && total > 0 ? enabled / total : undefined
}
const enabledShare = computed(() => accountShare(data.value?.statistics?.enabledUsers, data.value?.statistics?.users))
const plan = computed(() => session.tenant?.isPlatform === false ? data.value?.tenantPackage : undefined)
const planShare = computed(() => accountShare(plan.value?.enabledUsers, plan.value?.totalUsers))
const reports = computed(() => (data.value?.quickReports ?? []).filter(report => report.id && /^[1-9]\d*$/.test(report.id)).slice(0, 6))
const groupIcons: Record<Business, string> = {
  NOTICE_APPROVAL: 'ri:survey-line', NOTICE_PUBLISH: 'ri:send-plane-line', NOTICE_RECEIPT: 'ri:checkbox-circle-line',
  TENANT_EXPIRY: 'ri:time-line', SYSTEM_ALERT: 'ri:alarm-warning-line',
  OA_APPROVAL: 'ri:task-line', OA_CC: 'ri:mail-unread-line', OA_RETURN: 'ri:arrow-go-back-line',
  OA_FINISHED: 'ri:checkbox-circle-line', OA_REMINDER: 'ri:time-line',
}
const unread = computed(() => activity.unreadCount.value ?? data.value?.unread?.unreadCount)
const canReadHistory = computed(() => ['platform.tenants.view','platform.tenants.manage','settings.view','settings.manage'].some(session.allowed))

const expiry = computed(() => session.tenant?.isPlatform && session.allowed('platform.tenants.view')
  ? data.value?.tenantExpiry : undefined)

const tabId = useId()
const identityLine = computed(() => {
  const tenant = data.value?.identity.tenantName || session.tenant?.name
  const org = data.value?.identity.orgName
  return [tenant, org === tenant ? undefined : org, session.current?.account].filter(Boolean).join(' · ')
})
type FocusTab = 'pending' | 'notices' | 'alerts'
const tabs = computed<FocusTab[]>(() => session.tenant?.isPlatform ? ['pending','alerts'] : ['pending','notices','alerts'])
const selected = ref<FocusTab>('pending')
function moveTab(event: KeyboardEvent) {
  if (event.key === 'Home') selected.value = 'pending'
  else if (event.key === 'End') selected.value = 'alerts'
  else if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
    const delta = event.key === 'ArrowLeft' ? -1 : 1
    const list = tabs.value
    selected.value = list[(list.indexOf(selected.value) + delta + list.length) % list.length]
  } else return
  event.preventDefault()
  document.getElementById(tabId + '-' + selected.value)?.focus()
}
</script>

<template>
  <div class="workbench grid min-w-0 gap-4 tabular-nums" :aria-busy="loading">
    <section class="panel identity-card rounded-lg bg-surface">
      <header>
        <div class="profile">
          <AccountAvatar :name="name" :url="session.current?.avatar" unified />
          <div>
            <h1>{{ greeting() }}</h1>
            <p>
              <span>{{ identityLine }}</span>
              <router-link to="/account"><User class="action-glyph" aria-hidden="true" />{{ t('common.account') }}</router-link>
            </p>
          </div>
        </div>
        <nav v-if="visibleMetrics.length" class="metrics">
          <component v-for="{ key, label, icon, to, value } in visibleMetrics" :key="key"
            :is="to ? 'router-link' : 'div'" :to="to" class="metric min-w-0" :data-metric="key">
            <span class="metric-title">
              <span class="metric-icon" aria-hidden="true"><OfflineIcon :name="icon" /></span>{{ t(label) }}
            </span>
            <span class="metric-value">
              <strong>{{ numberLabel(value) }}</strong>
              <span v-if="key === 'enabledUsers' && enabledShare != null" class="share">
                <span class="visually-hidden">{{ t('workbench.accountShare') }}</span>{{ ratioLabel(enabledShare) }}
              </span>
            </span>
          </component>
        </nav>
        <div class="heading-actions">
          <t-button v-if="canReadHistory" @click="deliveries = true" variant="outline" theme="default"><template #icon><component :is="Calendar" /></template>{{ t('wave.deliveries') }}</t-button>
          <t-button :loading="loading" @click="load()" variant="outline" theme="default"><template #icon><component :is="Refresh" /></template>{{ t('common.refresh') }}</t-button>
        </div>
      </header>
    </section>
    <ListQueryError :error="error" retryable @retry="load()" />

    <WorkbenchCharts v-if="data" :trend="data.activityTrend" :health="data.taskHealth" />
    <div v-if="data" class="activity-grid grid gap-4">
      <div class="primary-column flex min-w-0 flex-col gap-4">
        <section class="panel activity-card min-w-0">
          <header class="workflow-header">
            <div role="tablist" :aria-label="t('workbench.home.title')" @keydown="moveTab">
              <t-button variant="text" v-for="tab in tabs" :id="tabId + '-' + tab" :key="tab" role="tab"
                :aria-selected="selected === tab" :aria-controls="tabId + '-panel-' + tab"
                :tabindex="selected === tab ? 0 : -1" @click="selected = tab"><template #icon><component :is="tab === 'pending' ? Tickets : tab === 'notices' ? Bell : Warning" /></template>
                {{ t(tab === 'pending' ? 'dashboard.pending' : tab === 'notices' ? 'dashboard.notice' : 'workbench.alerts') }}
                <b>{{ tab === 'pending' ? data.todos.total : tab === 'notices' ? data.recentNotices.filter(n => !n.confirmed).length : data.alerts.length }}</b>
              </t-button>
            </div>
            <router-link to="/messages">
              <Message class="action-glyph" aria-hidden="true" />{{ t('messages.center.title') }}
            </router-link>
          </header>
          <div v-show="selected === 'pending'" :id="tabId + '-panel-pending'" role="tabpanel"
            :aria-labelledby="tabId + '-pending'" tabindex="0">
            <nav v-if="data.todos.groups.length || unread != null" class="groups" :aria-label="t('dashboard.pending')">
              <router-link v-for="group in data.todos.groups" :key="group.businessType" :to="groupPath(group)" :data-group="group.businessType">
                <OfflineIcon :name="groupIcons[group.businessType]" class="action-glyph" aria-hidden="true" />
                {{ t('business.' + group.businessType, {}, '—') }}<b>{{ numberLabel(group.count) }}</b>
              </router-link>
              <router-link v-if="unread != null" to="/messages?unreadOnly=true"
                :aria-label="t('messages.unreadCount', { count:unread })" data-group="unread">
                <OfflineIcon name="ri:mail-unread-line" class="action-glyph" aria-hidden="true" />
                {{ t('dashboard.unread') }}<b>{{ numberLabel(unread) }}</b>
              </router-link>
            </nav>
            <div v-if="!data.todos.total" class="quiet-state">
              <span><CircleCheck /></span>
              <div>{{ t('dashboard.emptyPending') }}<small>{{ t('workbench.pendingHint') }}</small></div>
            </div>
            <div v-else class="task-list">
              <div v-for="{ item, target, icon } in tasks" :key="item.id" class="activity-line">
                <div><strong>{{ item.title }}</strong>
                  <small>{{ [item.stepLabel, item.initiatorName, dateTime(item.updatedAt)].filter(Boolean).join(' · ') }}</small>
                </div>
                <t-button variant="text" v-if="target?.kind === 'notice-dialog'" @click="reading = target.id"><template #icon><component :is="icon" /></template>{{ item.actionLabel || t('common.view') }}</t-button>
                <router-link v-else-if="target" :to="target.path"><component :is="icon" class="action-glyph" aria-hidden="true" />{{ item.actionLabel || t('common.view') }}</router-link>
              </div>
            </div>
          </div>
          <section v-if="!session.tenant?.isPlatform" v-show="selected === 'notices'" class="notices" role="tabpanel" tabindex="0"
          :id="tabId + '-panel-notices'" :aria-labelledby="tabId + '-notices'">
          <header>
            <router-link :to="noticeInbox"><List class="action-glyph" aria-hidden="true" />{{ t('dashboard.all') }}</router-link>
          </header>
          <div v-if="!data.recentNotices.length" class="quiet-state">
            <span><Bell /></span>{{ t('dashboard.noNotices') }}
          </div>
          <div v-else class="notice-list">
            <div v-for="notice in data.recentNotices" :key="notice.id" class="activity-line">
              <div><t-button variant="text" @click="reading = notice.id"><template #icon><component :is="View" /></template>{{ notice.title }}</t-button>
                <small>{{ dateTime(notice.publishedAt) }}
                  <span v-if="notice.confirmed || notice.receiptMode === 'MANUAL'" :class="notice.confirmed ? 'confirmed' : 'waiting'">
                    · {{ t(notice.confirmed ? 'notice.confirmed' : 'dashboard.confirm') }}
                  </span>
                </small>
              </div>
              <SysDict code="notice_priority" :model-value="notice.priority" />
            </div>
          </div>
          </section>
          <div v-show="selected === 'alerts'" :id="tabId + '-panel-alerts'" role="tabpanel"
            :aria-labelledby="tabId + '-alerts'" tabindex="0" class="alerts">
            <div v-if="!data.alerts.length" class="quiet-state">
              <span><CircleCheck /></span>{{ t('workbench.noAlerts') }}
            </div>
            <div v-for="alert in data.alerts" :key="alert.id" class="activity-line" :class="{ unread: !alert.read }">
              <div><strong>{{ alert.title }}</strong>
                <small>{{ dateTime(alert.occurredAt) }} · {{ t(alert.read ? 'inbox.read' : 'inbox.unread') }}</small>
              </div>
              <router-link v-if="safeTarget(alert.targetPath)" :to="alert.targetPath"><View class="action-glyph" aria-hidden="true" />{{ t('common.view') }}</router-link>
            </div>
          </div>
        </section>

      </div>
      <aside class="secondary-column flex min-w-0 flex-col gap-4">
        <ShortcutCard :shortcuts="data.shortcuts" @saved="shortcuts => { if (data) replace({ ...data, shortcuts }) }" />
        <section v-if="reports.length" class="panel quick-reports min-w-0">
          <h2>{{ t('workbench.quickReports') }}</h2>
          <nav :aria-label="t('workbench.quickReports')">
            <router-link v-for="report in reports" :key="report.id" :to="'/reports?reportId=' + report.id"
              :title="report.description || undefined">
              <OfflineIcon name="ri:file-chart-line" aria-hidden="true" />
              <span>{{ report.name?.trim() || '—' }}</span>
              <OfflineIcon name="ri:arrow-right-up-line" aria-hidden="true" />
            </router-link>
          </nav>
        </section>
        <ExpiryCard v-if="expiry" :expiry="expiry" />
        <section v-if="plan" class="panel package-card min-w-0">
          <h2>{{ t('workbench.package') }}</h2>
          <strong class="plan-name"><OfflineIcon name="ri:vip-diamond-line" aria-hidden="true" />{{ plan.packageName || '—' }}</strong>
          <p>{{ t('wave.deadline') }}<span>{{ plan.expiresAt ? dateTime(plan.expiresAt) : t('platform.indefinite') }}</span></p>
          <p v-if="plan.expiresAt && plan.daysRemaining != null">
            {{ t('workbench.daysRemaining') }}
            <b :class="{ waiting: plan.daysRemaining <= 7 }">{{ plan.daysRemaining < 0 ? t('expiry.EXPIRED') : numberLabel(plan.daysRemaining) }}</b>
          </p>
          <p class="usage">
            {{ t('workbench.accountShare') }}
            <span>{{ numberLabel(plan.enabledUsers) }} / {{ numberLabel(plan.totalUsers) }} · <b>{{ ratioLabel(planShare) }}</b></span>
          </p>
          <t-progress v-if="planShare != null" role="progressbar" :aria-valuenow="planShare * 100" :percentage="planShare * 100"
            :label="false" :aria-label="t('workbench.accountShare')" :stroke-width="8" color="var(--accent)" />
        </section>

      </aside>
    </div>
    <p v-else-if="loading" class="muted">{{ t('common.loading') }}</p>
  </div>
  <NoticeDetail v-if="reading" :key="reading" :id="reading" perspective="mine" @close="reading = ''" />
  <HistoryDialog v-if="deliveries" @close="deliveries = false" />
</template>

<style scoped>
.workbench {
  --work-link:color-mix(in srgb,var(--accent) 76%,var(--ink));
  --work-columns:minmax(0,2fr) minmax(332px,1fr);
  container:workbench / inline-size;
  grid-template-columns:minmax(0,1fr);
  overflow-wrap:anywhere; font-variant-numeric:tabular-nums;
}
.identity-card {
  --glow:8%;
  position:relative; padding:var(--gap) var(--panel-inset);
  border-color:color-mix(in srgb,var(--accent) 12%,var(--border));
  background:linear-gradient(128deg,
    color-mix(in srgb,var(--accent) var(--glow),var(--panel)),
    color-mix(in srgb,var(--accent) 2%,var(--panel)) 52%,var(--panel));
}
[data-mode="dark"] .identity-card { --glow:12% }
.identity-card::before { content:''; position:absolute; inset-block:0; inset-inline-start:0; width:4px; background:var(--accent) }
.workbench b { font-weight:600 }
.workbench header, .profile p {
  display:flex; justify-content:space-between; align-items:center; flex-wrap:wrap; gap:12px;
}
.profile { display:flex; align-items:center; gap:12px; min-width:0 }
.profile > div { min-width:0 }
.profile .avatar {
  width:44px; border-radius:12px; font-size:18px; color:var(--work-link);
  background:color-mix(in srgb,var(--accent) 15%,var(--panel));
  border:1px solid color-mix(in srgb,var(--accent) 26%,var(--panel));
}
.profile h1 { font-size:19px; font-weight:700; color:var(--ink) }
.profile p { justify-content:flex-start; gap:4px 12px; margin-top:4px; font-size:13px; color:var(--muted) }
header a { color:var(--work-link); font-size:13px; font-weight:600 }
.metrics { display:flex; flex-wrap:wrap; margin-inline-start:auto; gap:16px }
.metric {
  --tone:var(--accent);
  position:relative; display:grid; grid-template-columns:minmax(0,1fr); align-content:center; gap:4px;
  padding:8px 12px; border:1px solid transparent; border-radius:8px;
}
@container workbench (width > 1040px) {
  .metric + .metric::before {
    content:''; position:absolute; inset-inline-start:-8px; inset-block:12px;
    border-inline-start:1px solid var(--hair); pointer-events:none;
  }
}
[data-metric="orgs"], [data-group="NOTICE_APPROVAL"] { --tone:#3774cb }
[data-metric="roles"], [data-group="NOTICE_PUBLISH"] { --tone:#8751be }
[data-metric="positions"], [data-group="TENANT_EXPIRY"] { --tone:var(--warning) }
[data-metric="enabledUsers"], [data-group="NOTICE_RECEIPT"] { --tone:var(--good) }
[data-metric="onlineSessions"] { --tone:#0787a3 }
[data-metric="tenants"] { --tone:#5365c9 }
.metric-title { display:flex; align-items:center; gap:8px; font-size:13px; color:var(--text); line-height:1.3 }
.metric-icon {
  display:inline-flex; align-items:center; justify-content:center; flex:none;
  width:24px; height:24px; border-radius:8px; font-size:16px;
  color:color-mix(in srgb,var(--tone) 75%,var(--ink)); background:color-mix(in srgb,var(--tone) 12%,var(--panel));
}
.metric-icon :deep(svg), .quiet-state > span :deep(svg) { width:1em; height:1em }
.metric-value { display:flex; align-items:center; flex-wrap:wrap; gap:4px 8px }
.metric-value strong { font-size:20px; font-weight:700; letter-spacing:normal; line-height:1.15; color:var(--ink) }
.share { padding:0 8px; line-height:20px; font-size:12px; font-weight:600; color:var(--good); background:color-mix(in srgb,var(--good) 9%,var(--panel)); border-radius:8px }
a.metric:is(:hover,:focus-visible) {
  background:var(--hover); border-color:color-mix(in srgb,var(--accent) 20%,transparent); text-decoration:none;
}
.quick-reports a:is(:hover,:focus-visible) {
  background:var(--hover); border-color:var(--accent); text-decoration:none;
}
.activity-grid { align-items:stretch; grid-template-columns:var(--work-columns) }
.task-list, .alerts, .notice-list { max-height:280px; overflow-y:auto; scrollbar-width:thin }
.alerts:has(.quiet-state) { max-height:none }
.alerts .activity-line { flex-shrink:0 }
.activity-card, .quick-reports, .package-card { display:flex; flex-direction:column; padding:var(--panel-inset) }
h2 { font-size:15px }
.quick-reports nav { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(100%,196px),1fr)); gap:8px; margin-top:var(--gap) }
.quick-reports a {
  display:flex; align-items:center; gap:8px; padding:12px; color:var(--work-link); font-size:17px;
  background:var(--sub); border:1px solid transparent; border-radius:8px;
}
.quick-reports span { flex:1; min-width:0; font-size:13px; font-weight:600; color:var(--ink) }
.quick-reports svg { flex:none }
.quick-reports svg:last-child { font-size:14px; color:var(--muted) }
.package-card { gap:8px }
.plan-name { display:flex; align-items:center; gap:8px; font-size:16px; color:var(--work-link) }
.plan-name svg { font-size:20px; flex:none }
.package-card p { display:flex; align-items:center; flex-wrap:wrap; justify-content:space-between; gap:4px 8px; color:var(--muted); font-size:13px }
.package-card p span { color:var(--ink) }
.usage { border-top:1px solid var(--hair); padding-top:8px; margin-top:4px }
.workbench .workflow-header { border-bottom:1px solid var(--hair); gap:8px 12px }
[role="tablist"] { display:flex; flex-wrap:wrap; gap:8px 16px }
.workbench .t-button[role="tab"] {
  height:auto; padding:4px 0 12px; line-height:20px; font-weight:600; color:var(--muted);
  background:transparent; border:0; border-radius:0; border-bottom:4px solid transparent;
}
.workbench .t-button[role="tab"]:is(:hover,:focus-visible,:active) {
  background:transparent; color:var(--ink); border-bottom-color:var(--border);
}
.workbench .t-button[role="tab"][aria-selected="true"] { color:var(--work-link); border-bottom-color:var(--accent) }
[role="tab"] b {
  display:inline-flex; justify-content:center; align-items:center; min-width:20px; padding:0 8px;
  line-height:20px; border-radius:20px; background:var(--sub); font-size:12px;
}
[aria-selected="true"] b, .activity-line > :is(a,button) {
  color:var(--work-link); background:color-mix(in srgb,var(--accent) 10%,var(--panel));
}
.workflow-header > a { padding-bottom:12px }
[role="tabpanel"] { display:flex; flex-direction:column; flex:1 }
.groups { display:flex; flex-wrap:wrap; gap:8px; margin-block:var(--gap) 4px }
.groups a {
  --pill:var(--tone,var(--accent));
  display:inline-flex; gap:4px; align-items:center; max-width:100%; font-size:13px;
  color:color-mix(in srgb,var(--pill) 65%,var(--ink)); background:color-mix(in srgb,var(--pill) 9%,var(--panel));
  padding:4px 8px 4px 12px; border-radius:24px;
}
.groups a:is(:hover,:focus-visible) { box-shadow:inset 0 0 0 1px currentColor; text-decoration:none }
.groups a b { background:var(--panel); border-radius:24px; text-align:center; min-width:20px; padding-inline:4px }
.groups .action-glyph { flex:none; margin:0 }
.activity-line { display:flex; align-items:center; justify-content:space-between; flex-wrap:wrap; gap:8px; padding-block:12px }
.activity-line + .activity-line { border-top:1px solid var(--hair) }
.activity-line:last-child { padding-bottom:0 }
.activity-line > div { flex:1 1 140px; min-width:0 }
.activity-line > :is(a,button) { padding:4px 12px; font-size:13px; border-radius:8px; font-weight:600 }
.activity-line small, .quiet-state small { display:block; margin-top:4px; font-size:12px; color:var(--muted) }
.alerts .activity-line::before { content:''; width:8px; height:8px; border-radius:50%; background:var(--border) }
.alerts .unread::before { background:var(--bad) }
.alerts .activity-line:not(.unread) strong { color:var(--muted); font-weight:500 }
.notices header { justify-content:flex-end; margin-bottom:4px }
.notices .activity-line button {
  height:auto; padding:4px 8px; margin-inline-start:-8px; text-align:start; max-width:100%; white-space:normal; line-height:1.45; overflow-wrap:anywhere; color:var(--ink); font-weight:600 }
.notices .activity-line button :deep(span) { min-width:0; white-space:normal; overflow-wrap:anywhere }
.notices .activity-line button:hover { color:var(--work-link) }
.confirmed { color:var(--good) }
.waiting { color:var(--warning) }
.quiet-state {
  display:grid; justify-items:center; align-content:center; gap:8px; text-align:center;
  padding:16px 0; flex:1; color:var(--ink); font-weight:600;
}
.quiet-state small { font-weight:400 }
.quiet-state > span {
  display:grid; place-items:center; width:36px; height:36px; padding:8px; font-size:20px; border-radius:50%;
  color:var(--good); background:color-mix(in srgb,var(--good) 12%,var(--panel));
}
.notices .quiet-state > span { color:var(--work-link); background:var(--hover) }
@media(width > 1050px) {
  .notices .activity-line { padding-block:12px }
}
@container workbench (max-width: 1040px) {
  .metrics { width:100%; order:2; display:grid; gap:8px; grid-template-columns:repeat(auto-fit,minmax(112px,1fr)) }
}
@container workbench (min-width: 840px) {
  /* 快捷入口的配置弹窗可能是同级节点，按最后一个 section 分配列内余量。 */
  .primary-column > .panel, .secondary-column > :deep(.panel:last-of-type) {
    flex:1 0 auto; display:flex; flex-direction:column;
  }
  .task-list, .notice-list { flex:1 0 auto }
  /* 入口稀少时居中排列，避免单行按钮被拉到整列高度。 */
  .quick-reports nav, .secondary-column > :deep(.shortcuts:last-of-type nav) {
    flex:1 0 auto; align-content:center; grid-auto-rows:minmax(min-content, 6.5rem);
  }
  .quick-reports nav { grid-auto-rows:minmax(min-content, 4.5rem) }
}
@container workbench (width < 840px) {
  .activity-grid { grid-template-columns:minmax(0,1fr) }
  .primary-column, .secondary-column { display:contents }
  .quick-reports { order:1 }
}
@container workbench (max-width: 640px) {
  .metrics { grid-template-columns:repeat(2,minmax(0,1fr)) }
  .workflow-header [role=tablist] { flex-wrap:wrap; gap:4px }
  .metric:last-child:nth-child(odd) { grid-column:1 / -1; justify-items:center }
  .metric-value strong { font-size:23px }
  .heading-actions { margin-inline-start:auto }
  .profile h1 { font-size:17px }
  .profile p, header a { font-size:12px }
  .workbench .workflow-header { gap:4px 8px }
  .workflow-header > a { margin-inline-start:auto }
  [role="tablist"] { gap:12px }
  [role="tab"] { font-size:13px }
}
</style>
