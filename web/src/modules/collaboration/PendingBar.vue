<script setup lang="ts">
import { ElButton } from 'element-plus'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { House, RefreshRight, Tickets, Timer } from '@element-plus/icons-vue'
import { t } from '../localization/messages'
import { useActivity, useSnapshot } from './activity'
import { useRefresh } from './useRefresh'
import { groupPath, type Pending } from './model'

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
  <aside v-if="error || (!hidden && data?.total)" class="pending-bar" :aria-label="t('dashboard.pending')">
    <template v-if="error">
      <span>{{ t('workbench.pendingFailed') }}</span>
      <el-button link :icon="RefreshRight" @click="load()">{{ t('common.retry') }}</el-button>
    </template>
    <template v-else-if="data">
      <strong aria-live="polite">{{ t('dashboard.pending') }} · {{ data.total }}</strong>
      <div class="pending-groups">
        <router-link v-for="group in data.groups" :key="group.businessType" :to="groupPath(group)">
          <Tickets class="action-glyph" aria-hidden="true" />{{ t('business.' + group.businessType) }} <b>{{ group.count }}</b>
        </router-link>
      </div>
      <router-link to="/home"><House class="action-glyph" aria-hidden="true" />{{ t('workbench.open') }}</router-link>
      <el-button link :icon="Timer" :title="t('workbench.laterHint')" @click="later">{{ t('workbench.later') }}</el-button>
    </template>
  </aside>
</template>

<style scoped>
.pending-bar,.pending-groups { display:flex; align-items:center; gap:12px }
.pending-bar { flex-wrap:wrap; background:var(--hover); padding:5px var(--gutter); border-bottom:1px solid var(--border); font-size:13px; row-gap:2px }
.pending-bar .el-button { padding:0; font-size:inherit }
.pending-bar a { color:var(--accent); font-weight:550; white-space:nowrap }
.pending-bar a:hover { text-decoration:underline }
.pending-groups { flex:1; min-width:0; overflow:auto; padding:2px }
.pending-groups b { color:var(--ink) }
@media(max-width:720px) {
  .pending-bar { justify-content:space-between; font-size:12px; gap:3px 8px }
  .pending-groups { order:3; flex-basis:100% }
}
</style>
