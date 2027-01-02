<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { computed } from 'vue'
import { t } from '../../configuration/composables/messageStore'
import OfflineIcon from '../../../components/icons/OfflineIcon.vue'
import type { Card } from '../model/graph'

const props = defineProps<{ card: Card; active: boolean; interactive: boolean }>()
const emit = defineEmits<{choose:[]}>()
const icons:Record<string,string> = {
  START:'ri:send-plane-line', END:'ri:flag-line', APPROVAL:'ri:user-follow-line', CC:'ri:mail-send-line',
  CONDITION:'ri:git-branch-line', PARALLEL:'ri:git-fork-line', LANE:'ri:route-line',
  INCLUSIVE:'ri:git-merge-line', SUB_PROCESS:'ri:node-tree',
}
const name = computed(() => readableOaName(props.card.key,props.card.name))
const typeLabel = computed(() => props.card.type==='LANE' ? name.value || '—' : t('oa.node.'+props.card.type, {}, '—'))
const caption = computed(() => props.card.status === 'PENDING' ? t('oa.state.WAITING_STEP') :
  props.card.status ? t('oa.state.'+props.card.status, {}, '—') : props.card.subtitle)
</script>
<template>
  <div class="step" :class="[card.type,card.status,{active,interactive}]" :title="[typeLabel,name,caption].filter(Boolean).join(' · ')"
    :data-step="card.key" :role="interactive ? 'button' : undefined" :tabindex="interactive ? 0 : undefined"
    :aria-pressed="interactive ? active : undefined" @click="interactive && emit('choose')"
    @keydown.enter.stop.prevent="interactive && emit('choose')" @keydown.space.stop.prevent="interactive && emit('choose')">
    <div class="step-kind">
      <OfflineIcon :name="icons[card.type]" /><strong>{{ typeLabel }}</strong>
      <span v-if="card.status">{{ caption }}</span>
    </div>
    <div class="step-text">
      <b v-if="card.type!=='LANE'">{{ name || t('oa.nodeName') }}</b>
      <small v-if="!card.status && caption">{{ caption }}</small>
    </div>
  </div>
</template>
<style scoped>
.step { --tone:var(--td-brand-color); width:100%; height:100%; display:flex; flex-direction:column; box-sizing:border-box;
  border-radius:8px; overflow:hidden; border:1px solid color-mix(in srgb,var(--tone) 32%,var(--td-component-stroke));
  background:var(--td-bg-color-container); color:var(--td-text-color-primary); text-align:start; font:13px/1.4 var(--td-font-family,sans-serif); user-select:none }
.step.START, .step.CC { --tone:var(--td-success-color) }
.step.CONDITION, .step.LANE, .step.INCLUSIVE { --tone:var(--td-warning-color) }
.step.SUB_PROCESS { --tone:var(--td-brand-color) }
.step.PARALLEL { --tone:var(--violet) }
.step.END, .step.PENDING { --tone:var(--td-text-color-secondary) }
.step.PASSED { --tone:var(--td-success-color) }
.step.CURRENT { --tone:var(--td-brand-color) }
.step.REJECTED { --tone:var(--td-error-color) }
.step.interactive { cursor:pointer }
.step.interactive:not(.active,.CURRENT,.REJECTED):hover {
  background:var(--hover); border-color:color-mix(in srgb,var(--tone) 52%,var(--td-component-stroke));
}
.step:is(.active,.CURRENT,.REJECTED,:focus-visible) { outline:none; border-color:var(--tone); box-shadow:inset 0 0 0 1px var(--tone) }
.step-kind { display:flex; align-items:center; gap:4px; padding:8px 12px; color:color-mix(in srgb,var(--tone) 83%,var(--td-text-color-primary)); background:color-mix(in srgb,var(--tone) 11%,transparent) }
.step-kind :deep(svg) { width:16px; height:16px; flex:none }
.step-kind span { margin-inline-start:auto; font-size:var(--td-font-size-body-small); flex:none; white-space:nowrap }
.step-kind:has(span) { padding-inline:8px; font-size:var(--td-font-size-body-small) }
.step-kind:has(span) strong { white-space:normal; line-height:1.1 }
.step-text { padding:4px 12px; flex:1; display:flex; flex-direction:column; justify-content:center }
.step b, .step small, .step strong { white-space:nowrap; overflow:hidden; text-overflow:ellipsis }
.step b { font-size:var(--td-font-size-body-medium); font-weight:600 }
.step small { color:var(--td-text-color-secondary); font-size:var(--td-font-size-body-small) }
</style>
