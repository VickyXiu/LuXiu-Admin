<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { HomeIcon as House, RefreshIcon as RefreshRight, TicketIcon as Tickets, TimeIcon as Timer } from 'tdesign-icons-vue-next'
import { t } from '../../configuration/composables/messageStore'
import { useActivity, useSnapshot } from '../composables/useActivity'
import { useRefresh } from '../composables/useRefresh'
import { groupPath, type Pending } from '../model/collaboration'

const { pending, pendingBadge } = useActivity()
const { data, load, error } = useSnapshot<Pending>('/workbench/pending-summary')
const hidden = ref(false)
let timer: number
const signature = computed(() => JSON.stringify(data.value))
function later() {
  hidden.value = true
  window.clearTimeout(timer)
  timer = window.setTimeout(() => { hidden.value = false }, __LUXIU_PENDING_SNOOZE_MS__)
}
watch(data, value => { pendingBadge.value = value?.total ?? 0 }, { immediate:true })
watch(signature, () => { hidden.value = false })
watch(pending, () => load())
useRefresh(load)
onBeforeUnmount(() => window.clearTimeout(timer))
</script>

<template>
  <Transition name="grid-fold">
    <div v-if="error || (!hidden && data?.total)" class="grid-fold">
      <div>
        <aside class="pending-bar" :aria-label="t('dashboard.pending')">
          <template v-if="error">
            <span>{{ t('workbench.pendingFailed') }}</span>
            <t-button theme="default" variant="text" @click="load()"><template #icon><RefreshRight /></template>{{ t('common.retry') }}</t-button>
          </template>
          <template v-else-if="data">
            <strong aria-live="polite">{{ t('dashboard.pending') }} · {{ data.total }}</strong>
            <div class="pending-groups">
              <router-link v-for="group in data.groups" :key="group.businessType" :to="groupPath(group)">
                <Tickets class="action-glyph" aria-hidden="true" />{{ t('business.' + group.businessType, {}, '—') }} <b>{{ group.count }}</b>
              </router-link>
            </div>
            <router-link to="/home"><House class="action-glyph" aria-hidden="true" />{{ t('workbench.open') }}</router-link>
            <t-button theme="default" variant="text" :title="t('workbench.laterHint')" @click="later"><template #icon><Timer /></template>{{ t('workbench.later') }}</t-button>
          </template>
        </aside>
      </div>
    </div>
  </Transition>
</template>

<style scoped>
.pending-bar,.pending-groups { display:flex; align-items:center; gap:12px }
.pending-bar { flex-wrap:wrap; background:var(--hover); padding:4px var(--gutter); border-bottom:1px solid var(--border); font-size:var(--td-font-size-body-small); row-gap:4px }
.pending-bar .t-button { padding:4px 8px; height:auto; min-height:32px; border-radius:8px; font-size:inherit }
.pending-bar a { color:var(--accent); font-weight:500; white-space:nowrap }
.pending-bar a:hover { text-decoration:underline }
.pending-groups { flex:1; min-width:0; overflow:auto; padding:4px }
.pending-groups b { color:var(--ink) }
@media(max-width:720px) {
  .pending-bar { justify-content:space-between; font-size:var(--td-font-size-body-small); gap:4px 8px }
  .pending-groups { order:3; flex-basis:100% }
}
</style>
