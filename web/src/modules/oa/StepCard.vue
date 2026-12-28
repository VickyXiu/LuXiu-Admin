<script setup lang="ts">
import { computed } from 'vue'
import { t } from '../localization/messages'
import OfflineIcon from '../menu/OfflineIcon.vue'
import type { Card } from './graph'

const props = defineProps<{ card: Card; active: boolean; interactive: boolean }>()
const emit = defineEmits<{choose:[]}>()
const icons:Record<string,string> = {
  START:'ri:send-plane-line', END:'ri:flag-line', APPROVAL:'ri:user-follow-line', CC:'ri:mail-send-line',
  CONDITION:'ri:git-branch-line', PARALLEL:'ri:git-fork-line', LANE:'ri:route-line',
  INCLUSIVE:'ri:git-merge-line', SUB_PROCESS:'ri:node-tree',
}
const typeLabel = computed(() => props.card.type==='LANE' ? props.card.name : t('oa.node.' + props.card.type))
const caption = computed(() => props.card.status === 'PENDING' ? t('oa.state.WAITING_STEP') :
  props.card.status ? t('oa.state.' + props.card.status) : props.card.subtitle)
</script>
<template>
  <div class="step" :class="[card.type,card.status,{active,interactive}]" :title="[typeLabel,card.name,caption].filter(Boolean).join(' · ')"
    :data-step="card.key" :role="interactive ? 'button' : undefined" :tabindex="interactive ? 0 : undefined"
    :aria-pressed="interactive ? active : undefined" @click="interactive && emit('choose')"
    @keydown.enter.stop.prevent="interactive && emit('choose')" @keydown.space.stop.prevent="interactive && emit('choose')">
    <div class="step-kind">
      <OfflineIcon :name="icons[card.type]" /><strong>{{ typeLabel }}</strong>
      <span v-if="card.status">{{ caption }}</span>
    </div>
    <div class="step-text">
      <b v-if="card.type!=='LANE'">{{ card.name || t('oa.nodeName') }}</b>
      <small v-if="!card.status && caption">{{ caption }}</small>
    </div>
  </div>
</template>
<style scoped>
.step { --tone:var(--el-color-primary); width:100%; height:100%; display:flex; flex-direction:column; box-sizing:border-box;
  border-radius:11px; overflow:hidden; border:1px solid color-mix(in srgb,var(--tone) 32%,var(--el-border-color-lighter));
  background:var(--el-bg-color); color:var(--el-text-color-primary); text-align:start; font:13px/1.4 var(--el-font-family,sans-serif); user-select:none }
.step.START, .step.CC { --tone:var(--el-color-success) }
.step.CONDITION, .step.LANE, .step.INCLUSIVE { --tone:var(--el-color-warning) }
.step.SUB_PROCESS { --tone:var(--el-color-primary) }
.step.PARALLEL { --tone:light-dark(#7651be,#c4afff) }
.step.END, .step.PENDING { --tone:var(--el-text-color-secondary) }
.step.PASSED { --tone:var(--el-color-success) }
.step.CURRENT { --tone:var(--el-color-primary) }
.step.REJECTED { --tone:var(--el-color-danger) }
.step.interactive { cursor:pointer }
.step:is(.active,.CURRENT,.REJECTED,.interactive:hover,:focus-visible) { outline:none; border-color:var(--tone); box-shadow:inset 0 0 0 1px var(--tone) }
.step-kind { display:flex; align-items:center; gap:4px; padding:6px 10px; color:color-mix(in srgb,var(--tone) 83%,var(--el-text-color-primary)); background:color-mix(in srgb,var(--tone) 11%,transparent) }
.step-kind :deep(svg) { width:16px; height:16px; flex:none }
.step-kind span { margin-inline-start:auto; font-size:12px; flex:none; white-space:nowrap }
.step-kind:has(span) { padding-inline:6px; font-size:12px }
.step-kind:has(span) strong { white-space:normal; line-height:1.1 }
.step-text { padding:4px 10px; flex:1; display:flex; flex-direction:column; justify-content:center }
.step b, .step small, .step strong { white-space:nowrap; overflow:hidden; text-overflow:ellipsis }
.step b { font-size:14px; font-weight:550 }
.step small { color:var(--el-text-color-secondary); font-size:12px }
</style>
