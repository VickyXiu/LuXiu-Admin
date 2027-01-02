<script setup lang="ts">
import { Button as TButton, Progress as TProgress } from 'tdesign-vue-next'
import { ref, computed, onDeactivated, useId, watch } from 'vue'
import NoticeDetail from '../components/NoticeDetail.vue'
import HistoryDialog from '../components/HistoryDialog.vue'
import { NotificationIcon as Bell, CalendarIcon as Calendar, CheckCircleIcon as CircleCheck, ViewListIcon as List, MailIcon as Message, RefreshIcon as Refresh, CheckIcon as Check, SendIcon as Promotion, SealIcon as Stamp, TaskIcon as Tickets, UserIcon as User, BrowseIcon as View, ErrorCircleIcon as Warning } from 'tdesign-icons-vue-next'
import AccountAvatar from '../../../components/AccountAvatar.vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { dateTime } from '../../../utils/displayFormatters'
import { onPageVisit, useSnapshot, useActivity } from '../composables/useActivity'
import { safeTarget, groupPath, noticeInbox, noticeId, resolveNotificationAction, type Summary, type Business } from '../model/collaboration'
import ShortcutCard from '../components/ShortcutCard.vue'
import WorkbenchCharts from '../components/WorkbenchCharts.vue'
import OfflineIcon from '../../../components/icons/OfflineIcon.vue'
import { numberLabel, ratioLabel } from '../../operations/model/monitorFormat'
import SysDict from '../../../components/SysDict.vue'
import ListQueryError from '../../../components/ListQueryError.vue'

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
function accountShare(enabled?: number | null, total?: number | null) {
  return enabled != null && total != null && total > 0 ? enabled / total : undefined
}
const enabledShare = computed(() => accountShare(data.value?.statistics?.enabledUsers, data.value?.statistics?.users))
const plan = computed(() => !session.isSystem ? data.value?.tenantPackage : undefined)
const planShare = computed(() => accountShare(plan.value?.enabledUsers, plan.value?.totalUsers))
const reports = computed(() => (data.value?.quickReports ?? []).filter(report => report.id && /^[1-9]\d*$/.test(report.id)).slice(0, 6))
const groupIcons: Record<Business, string> = {
  NOTICE_APPROVAL: 'ri:survey-line', NOTICE_PUBLISH: 'ri:send-plane-line', NOTICE_RECEIPT: 'ri:checkbox-circle-line',
  TENANT_EXPIRY: 'ri:time-line', SYSTEM_ALERT: 'ri:alarm-warning-line',
  OA_APPROVAL: 'ri:task-line', OA_CC: 'ri:mail-unread-line', OA_RETURN: 'ri:arrow-go-back-line',
  OA_FINISHED: 'ri:checkbox-circle-line', OA_REMINDER: 'ri:time-line',
}
const unread = computed(() => activity.unreadCount.value ?? data.value?.unread?.unreadCount)
const canReadHistory = computed(() => ['system.tenants.view','system.tenants.manage','settings.view','settings.manage'].some(session.allowed))

const tabId = useId()
const identityLine = computed(() => {
  const tenant = data.value?.identity.tenantName || session.tenant?.name
  const org = data.value?.identity.orgName
  return [tenant, org === tenant ? undefined : org, session.current?.account].filter(Boolean).join(' · ')
})
type FocusTab = 'pending' | 'notices' | 'alerts'
const tabs = computed<FocusTab[]>(() => session.isSystem ? ['pending','alerts'] : ['pending','notices','alerts'])
const selected = ref<FocusTab>('pending')
// 只在本次激活期间切换工作流时播放局部反馈，缓存恢复不重播上次选择。
const feedSwitched = ref(false)
watch(selected, () => { feedSwitched.value = true })
onDeactivated(() => { feedSwitched.value = false })
const feedLabels = { pending:'dashboard.pending', notices:'dashboard.notice', alerts:'workbench.alerts' }
const feedCounts = computed(() => ({
  pending: data.value?.todos.total ?? 0,
  notices: data.value?.recentNotices.filter(notice => !notice.confirmed).length ?? 0,
  alerts: data.value?.alerts.length ?? 0,
}))
interface Metric {
  key: string
  label: string
  icon: string
  value?: number | null
  total?: number
  status?: 'good' | 'warning' | 'bad'
  to?: string
  tab?: FocusTab
}
const expiry = computed(() => {
  if (!session.isSystem || !session.allowed('system.tenants.view')) return
  const summary = data.value?.tenantExpiry
  if (summary?.expiredCount != null && summary.expiring7DaysCount != null) return summary
})
const visibleMetrics = computed<Metric[]>(() => {
  if (!data.value) return []
  const stats = data.value.statistics
  const { pending, alerts, notices } = feedCounts.value
  const pendingCard: Metric = { key:'pending', label:feedLabels.pending, icon:'ri:task-line', value:pending, tab:'pending' }
  const warnings: Metric = { key:'alerts', label:feedLabels.alerts, icon:'ri:alarm-warning-line',
    value:alerts, tab:'alerts', status:alerts ? 'bad' : 'good' }
  if (session.isSystem) {
    const system: Metric[] = []
    if (stats?.tenants != null) system.push({
      key:'tenants', label:'wave.tenants', icon:'ri:building-2-line', value:stats.tenants, to:'/tenants',
    })
    if (expiry.value) {
      // 只统计已过期和未来七天，避免与三十天口径重复计数。
      const { expiredCount, expiring7DaysCount } = expiry.value
      system.push({ key:'tenantExpiry', label:'workbench.expiry', icon:'ri:time-line', to:'/tenants',
        value:expiredCount + expiring7DaysCount, status:expiredCount ? 'bad' : expiring7DaysCount ? 'warning' : 'good' })
    }
    return [...system, pendingCard, warnings]
  }
  const inbox: Metric = { key:'unread', label:'dashboard.unread', icon:'ri:mail-unread-line',
    value:unread.value ?? 0, to:'/messages?unreadOnly=true' }
  const confirmations: Metric = { key:'notices', label:'messages.category.NOTICE', icon:'ri:notification-3-line',
    value:notices, tab:'notices' }
  if (stats?.users == null) return [pendingCard, inbox, confirmations, warnings]
  return [pendingCard, inbox, {
    key:'enabledUsers', label:'wave.enabledUsers', icon:'ri:user-follow-line', value:stats.enabledUsers,
    total:stats.users, to:'/users',
  }, stats.onlineSessions == null ? confirmations : {
    key:'onlineSessions', label:'workbench.onlineSessions', icon:'ri:computer-line', value:stats.onlineSessions,
    to:session.allowed('ops.view') ? '/online-users' : undefined,
  }]
})
function metricProps({ tab, to }: Metric) {
  if (!tab) return to ? { to } : {}
  return {
    type:'button', variant:'outline', theme:'default', 'aria-controls':tabId + '-panel-' + tab,
    onClick: () => {
      selected.value = tab
      document.getElementById(tabId + '-' + tab)?.focus()
    },
  } as const
}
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
  <div class="workbench grid min-w-0 tabular-nums" :aria-busy="loading">
    <section class="panel identity-card">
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
        <div class="heading-actions">
          <t-button v-if="canReadHistory" @click="deliveries = true" variant="outline" theme="default"><template #icon><component :is="Calendar" /></template>{{ t('wave.deliveries') }}</t-button>
          <t-button :loading="loading" @click="load()" variant="outline" theme="default"><template #icon><component :is="Refresh" /></template>{{ t('common.refresh') }}</t-button>
        </div>
      </header>
    </section>
    <ListQueryError :error="error" retryable @retry="load()" />

    <nav v-if="visibleMetrics.length" class="metrics" :aria-label="t('workbench.home.title')">
      <component v-for="item in visibleMetrics" :key="item.key" :is="item.tab ? TButton : item.to ? 'router-link' : 'div'"
        v-bind="metricProps(item)" class="panel metric min-w-0" :data-metric="item.key" :data-status="item.status">
        <span class="metric-title">
          <span class="metric-icon" aria-hidden="true"><OfflineIcon :name="item.icon" /></span>
          <span>{{ t(item.label) }}<template v-if="item.tab === 'notices'"> · {{ t('dashboard.confirm') }}</template></span>
        </span>
        <span class="metric-value">
          <strong>{{ numberLabel(item.value) }}<small v-if="item.total != null"> / {{ numberLabel(item.total) }}</small></strong>
          <span v-if="item.key === 'enabledUsers' && enabledShare != null" class="share">
            <span class="visually-hidden">{{ t('workbench.accountShare') }}</span>{{ ratioLabel(enabledShare) }}
          </span>
          <span v-if="item.key === 'tenantExpiry' && expiry" class="expiry-summary">
            <template v-if="item.value">
              <span>{{ t('expiry.EXPIRED') }} {{ numberLabel(expiry.expiredCount) }}</span>
              <span>{{ t('expiry.EXPIRING_7D') }} {{ numberLabel(expiry.expiring7DaysCount) }}</span>
            </template>
            <template v-else>{{ t('monitor.healthy') }}</template>
          </span>
        </span>
      </component>
    </nav>

    <div v-if="data" class="overview-grid">
      <section class="panel activity-card min-w-0" :class="{ 'feed-switched': feedSwitched }">
        <header class="workflow-header">
          <div role="tablist" :aria-label="t('workbench.home.title')" @keydown="moveTab">
            <t-button variant="text" v-for="tab in tabs" :id="tabId + '-' + tab" :key="tab" role="tab"
              :aria-selected="selected === tab" :aria-controls="tabId + '-panel-' + tab"
              :tabindex="selected === tab ? 0 : -1" @click="selected = tab"><template #icon><component :is="tab === 'pending' ? Tickets : tab === 'notices' ? Bell : Warning" /></template>
              {{ t(feedLabels[tab]) }}
              <b>{{ feedCounts[tab] }}</b>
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
        <section v-if="!session.isSystem" v-show="selected === 'notices'" class="notices" role="tabpanel" tabindex="0"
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

      <aside class="secondary-column min-w-0">
        <ShortcutCard :shortcuts="data.shortcuts" @saved="shortcuts => { if (data) replace({ ...data, shortcuts }) }" />
        <WorkbenchCharts :health="data.taskHealth" />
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
  --work-link:var(--accent);
  container:workbench / inline-size;
  grid-template-columns:minmax(0,1fr); gap:var(--gap);
  overflow-wrap:anywhere; font-variant-numeric:tabular-nums;
}
.workbench :deep(.panel) { border-radius:calc(var(--radius) + 4px) }
.identity-card {
  padding:12px var(--panel-inset);
  border-color:color-mix(in srgb,var(--accent) 12%,var(--border));
  background:linear-gradient(115deg,color-mix(in srgb,var(--accent) 6%,var(--panel)),var(--panel) 65%);
}
.workbench b { font-weight:600 }
.workbench header, .profile p {
  display:flex; justify-content:space-between; align-items:center; flex-wrap:wrap; gap:12px;
}
.profile { display:flex; align-items:center; gap:12px; min-width:0 }
.profile > div { min-width:0 }
.profile .avatar {
  inline-size:clamp(2.75rem,4cqi,3.25rem); border-radius:12px; font-size:18px; color:var(--work-link);
  background:color-mix(in srgb,var(--accent) 15%,var(--panel));
  border:1px solid color-mix(in srgb,var(--accent) 26%,var(--panel));
}
.profile h1 { font-size:19px; font-weight:700; color:var(--ink) }
.profile p { justify-content:flex-start; gap:4px 12px; margin-top:4px; font-size:var(--td-font-size-body-small); color:var(--muted) }
header a { color:var(--work-link); font-size:var(--td-font-size-body-small); font-weight:600 }
.metrics {
  display:grid; gap:12px;
  grid-template-columns:repeat(4,minmax(0,1fr));
}
@container workbench (max-width: 60rem) {
  .metrics { grid-template-columns:repeat(2,minmax(0,1fr)) }
}
.metrics .metric {
  display:flex; flex-direction:column; align-items:stretch; justify-content:space-between; gap:12px;
  min-inline-size:0; block-size:auto; padding:var(--panel-inset); text-align:start; white-space:normal;
  background:var(--panel); border:1px solid var(--border); border-radius:calc(var(--radius) + 4px);
  transition:background-color var(--motion-fast),border-color var(--motion-fast);
}
.metric :deep(.t-button__text) { display:contents }
.metric { --tone:var(--accent) }
[data-metric="notices"], [data-group="NOTICE_APPROVAL"] { --tone:var(--info) }
[data-metric="unread"], [data-group="NOTICE_PUBLISH"] { --tone:var(--violet) }
[data-status="warning"], [data-group="TENANT_EXPIRY"] { --tone:var(--warning) }
[data-status="bad"] { --tone:var(--bad) }
[data-status="good"], [data-metric="enabledUsers"], [data-group="NOTICE_RECEIPT"] { --tone:var(--good) }
[data-metric="onlineSessions"] { --tone:var(--cyan) }
[data-metric="tenants"] { --tone:var(--indigo) }
.metric-title { display:flex; align-items:center; gap:4px; font-size:var(--td-font-size-body-small); font-weight:500; color:var(--text); line-height:1.4 }
.metric-icon {
  display:grid; place-items:center; flex:none; padding:8px; border-radius:var(--radius); font-size:16px;
  color:color-mix(in srgb,var(--tone) 76%,var(--ink)); background:color-mix(in srgb,var(--tone) 12%,var(--panel));
}
.metric-icon :deep(svg), .quiet-state > span :deep(svg) { width:1em; height:1em }
.metric-value { display:flex; align-items:center; flex-wrap:wrap; gap:4px 8px }
.metric-value strong {
  font-size:clamp(1.75rem,1.5rem + .5cqi,2.125rem); font-variant-numeric:tabular-nums;
  font-weight:700; letter-spacing:normal; line-height:1.15; color:var(--ink);
}
.metric-value small { font-size:.7em; font-weight:500; color:var(--muted) }
.metric[data-status] strong, .expiry-summary { color:var(--tone) }
.expiry-summary { display:flex; flex-wrap:wrap; align-items:center; gap:4px 8px; font-size:var(--td-font-size-body-small); font-weight:500 }
.expiry-summary span + span { border-inline-start:1px solid var(--border); padding-inline-start:8px }
.share {
  padding-inline:8px; line-height:1.75; font-size:var(--td-font-size-body-small); font-weight:600; color:var(--good);
  background:color-mix(in srgb,var(--good) 10%,var(--panel)); border-radius:2em;
}
.metrics :is(a,button).metric:is(:hover,:focus-visible) {
  background:color-mix(in srgb,var(--tone) 4%,var(--panel));
  border-color:color-mix(in srgb,var(--tone) 45%,var(--border)); text-decoration:none;
}
.quick-reports a:is(:hover,:focus-visible) {
  background:var(--hover); border-color:var(--accent); text-decoration:none;
}
.overview-grid, .secondary-column {
  display:grid; grid-template-columns:minmax(0,1fr); gap:var(--gap); min-inline-size:0;
}
.overview-grid { align-items:stretch }
.secondary-column { align-items:start; align-content:start }
.activity-card, .quick-reports, .package-card { display:flex; flex-direction:column; padding:var(--panel-inset) }
.activity-card { min-block-size:clamp(16rem,32vb,24rem) }
@container workbench (min-width: 62rem) {
  .overview-grid { grid-template-columns:minmax(0,2fr) minmax(0,1fr) }
  /* 桌面双列下左卡不参与撑高行高，严格锁定与右栏等高，内容超出时由 tabpanel 内部滚动。 */
  .activity-card { block-size:0; min-block-size:100%; overflow:hidden }
}
h2 { font-size:var(--font-emphasis) }
.quick-reports nav { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(100%,13rem),1fr)); gap:8px; margin-top:var(--gap) }
.quick-reports a {
  display:flex; align-items:center; gap:4px; padding:12px; color:var(--work-link); font-size:17px;
  background:var(--sub); border:1px solid transparent; border-radius:8px;
}
.quick-reports span { flex:1; min-width:0; font-size:var(--td-font-size-body-small); font-weight:600; color:var(--ink) }
.quick-reports svg { flex:none }
.quick-reports svg:last-child { font-size:14px; color:var(--muted) }
.package-card { gap:8px }
.plan-name { display:flex; align-items:center; gap:8px; font-size:16px; color:var(--work-link) }
.plan-name svg { font-size:20px; flex:none }
.package-card p { display:flex; align-items:center; flex-wrap:wrap; justify-content:space-between; gap:4px 8px; color:var(--muted); font-size:var(--td-font-size-body-small) }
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
  line-height:20px; border-radius:20px; background:var(--sub); font-size:var(--td-font-size-body-small);
}
[aria-selected="true"] b, .activity-line > :is(a,button) {
  color:var(--work-link); background:color-mix(in srgb,var(--accent) 10%,var(--panel));
}
.workflow-header { flex:none }
.workflow-header > a { padding-bottom:12px }
[role="tabpanel"] { display:flex; flex-direction:column; flex:1; min-block-size:0; overflow-y:auto; overscroll-behavior:contain; padding-inline-end:4px }
.groups { display:flex; flex-wrap:wrap; gap:8px; margin-block:var(--gap) 4px }
.groups a {
  --pill:var(--tone,var(--accent));
  display:inline-flex; gap:4px; align-items:center; max-width:100%; font-size:var(--td-font-size-body-small);
  color:color-mix(in srgb,var(--pill) 65%,var(--ink)); background:color-mix(in srgb,var(--pill) 9%,var(--panel));
  padding:4px 8px 4px 12px; border-radius:24px;
}
.groups a:is(:hover,:focus-visible) { box-shadow:inset 0 0 0 1px currentColor; text-decoration:none }
.groups a b { background:var(--panel); border-radius:24px; text-align:center; min-width:20px; padding-inline:4px }
.groups .action-glyph { flex:none; margin:0 }
.activity-line { display:flex; align-items:center; justify-content:space-between; flex-wrap:wrap; gap:8px; padding-block:12px }
.activity-line + .activity-line { border-top:1px solid var(--hair) }
.activity-line:last-child { padding-bottom:0 }
.activity-line > div { flex:1 1 10rem; min-width:0 }
.activity-line > :is(a,button) { padding:4px 12px; font-size:var(--td-font-size-body-small); border-radius:8px; font-weight:600; max-inline-size:100%; height:auto; white-space:normal }
.activity-line small, .quiet-state small { display:block; margin-top:4px; font-size:var(--td-font-size-body-small); color:var(--muted) }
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
@container workbench (max-width: 34rem) {
  .metrics { gap:8px }
  .metrics .metric { gap:8px; padding:12px }
  .metric:last-child:nth-child(odd) { grid-column:1 / -1 }
  .workflow-header [role=tablist] { gap:4px 12px }
  .heading-actions { margin-inline-start:auto }
  .profile h1 { font-size:17px }
  .profile p, header a { font-size:var(--td-font-size-body-small) }
  .workbench .workflow-header { gap:4px 8px }
  .workflow-header > a { margin-inline-start:auto }
  .heading-actions .t-button { white-space:normal; height:auto; min-height:var(--td-comp-size-m); max-inline-size:100% }
  [role="tab"] { font-size:var(--td-font-size-body-small) }
}
</style>
