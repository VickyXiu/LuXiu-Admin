<script setup lang="ts">
import { CalendarIcon as Calendar, BuildingIcon as OfficeBuilding } from 'tdesign-icons-vue-next'
import { t } from '../../configuration/composables/messageStore'
import { dateTime } from '../../../utils/displayFormatters'
import type { Bucket, Expiry } from '../model/collaboration'

defineProps<{ expiry: Expiry }>()
const fields = {
  EXPIRED: 'expiredCount',
  EXPIRING_7D: 'expiring7DaysCount',
  EXPIRING_30D: 'expiring30DaysCount',
  UPDATED_TODAY: 'updatedTodayCount',
} as const satisfies Record<Bucket, keyof Expiry>
</script>

<template>
  <section class="panel expiry-card">
    <header>
      <h2>{{ t('workbench.expiry') }}</h2>
      <router-link to="/tenants"><OfficeBuilding class="action-glyph" aria-hidden="true" />{{ t('platform.tenants.title') }}</router-link>
    </header>
    <div class="expiry-track" aria-hidden="true">
      <span v-for="(field, key) in fields" :key="key" :data-bucket="key" :style="{ flexGrow: expiry[field] }" />
    </div>
    <div class="expiry-grid">
      <router-link v-for="(field, key) in fields" :key="key" :data-bucket="key" :to="'/tenants?expiryBucket=' + key">
        <span><Calendar class="action-glyph" aria-hidden="true" />{{ t('expiry.' + key) }}</span>
        <strong>{{ expiry[field] }}</strong>
      </router-link>
    </div>
    <footer>
      <span>{{ t('dashboard.active') }} {{ expiry.enabledCount }} · {{ t('dashboard.suspended') }} {{ expiry.disabledCount }}</span>
      <span>{{ dateTime(expiry.asOfTime) }} · {{ expiry.timeZone }}</span>
    </footer>
  </section>
</template>

<style scoped>
.expiry-card { display:flex; flex-direction:column; gap:12px; padding:var(--panel-inset) }
header, footer { display:flex; align-items:center; justify-content:space-between; flex-wrap:wrap; gap:4px 12px }
h2 { font-size:var(--font-emphasis) }
header a { color:var(--work-link); font-size:var(--td-font-size-body-small); font-weight:600 }
[data-bucket="EXPIRED"] { --tone:var(--bad) }
[data-bucket="EXPIRING_7D"] { --tone:var(--warning) }
[data-bucket="EXPIRING_30D"] { --tone:var(--muted) }
[data-bucket="UPDATED_TODAY"] { --tone:var(--good) }
.expiry-track { display:flex; height:8px; border-radius:8px; background:var(--sub); overflow:hidden }
.expiry-track span { flex-basis:0; background:var(--tone) }
.expiry-track [data-bucket="EXPIRING_30D"] { background:color-mix(in srgb,var(--accent) 45%,var(--sub)) }
.expiry-grid { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); grid-auto-rows:1fr; gap:8px; flex:1 }
.expiry-grid a {
  display:flex; flex-direction:column; justify-content:center; gap:4px; padding:16px;
  border-radius:8px; color:var(--text); font-size:var(--td-font-size-body-small);
  background:color-mix(in srgb,var(--tone) 8%,var(--panel));
  border:1px solid color-mix(in srgb,var(--tone) 24%,var(--border));
  transition:border-color var(--motion-fast);
}
.expiry-grid a:is(:hover,:focus-visible) { border-color:var(--tone); text-decoration:none }
.expiry-grid strong { font-size:26px; line-height:1.2; color:var(--tone) }
.expiry-grid [data-bucket="EXPIRING_30D"] strong { color:var(--ink) }
footer { font-size:var(--td-font-size-body-small); color:var(--muted) }
@media(max-width:640px) {
  .expiry-grid a { padding:12px 12px }
}
</style>
