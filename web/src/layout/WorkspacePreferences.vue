<script setup lang="ts">
import AdaptiveSelect from '../components/AdaptiveSelect'
import { Drawer as TDrawer, RadioGroup as TRadioGroup, RadioButton as TRadioButton, Switch as TSwitch, Button as TButton } from 'tdesign-vue-next'
import { computed } from 'vue'
import { RollbackIcon as RefreshLeft } from 'tdesign-icons-vue-next'
import AppearanceControls from '../components/AppearanceControls.vue'
import { isChineseLocale, t } from '../modules/configuration/composables/messageStore'
import { motionOptions, options, type WorkspaceOptions } from './useWorkspaceOptions'

const open = defineModel<boolean>()
const layoutLabels = computed(() => isChineseLocale()
  ? { split: '双栏分列', classic: '经典单栏', top: '顶部通栏' }
  : { split: 'Split', classic: 'Classic', top: 'Top' })
function optionLabel(field: keyof typeof options, value: string) {
  return field === 'layoutMode' ? layoutLabels.value[value as WorkspaceOptions['layoutMode']] : t('workspace.' + value)
}
defineProps<{ preferences: WorkspaceOptions }>()
const emit = defineEmits<{ change: [patch: Partial<WorkspaceOptions>]; reset: [] }>()
const motionFields = computed(() => (Object.keys(motionOptions) as (keyof typeof motionOptions)[]).map(field => ({
  field,
  label: t('motion.' + field),
  items: motionOptions[field].map(value => ({ value, label: t('motion.' + value) })),
})))
</script>

<template>
  <t-drawer v-model:visible="open" destroy-on-close size="min(380px,100vw)" :header="t('workspace.preferences')">
    <AppearanceControls inline />
    <template v-for="(values,field) in options" :key="field">
      <section class="preference-section grid gap-3">
        <strong>{{ t('workspace.'+field) }}</strong>
        <t-radio-group theme="button" variant="default-filled" :aria-label="t('workspace.'+field)" :value="preferences[field]"
          @change="emit('change',{[field]:$event})">
          <t-radio-button v-for="value in values" :key="value" :value="value">{{ optionLabel(field, value) }}</t-radio-button>
        </t-radio-group>
      </section>
      <div v-if="field==='layoutMode'" class="preference-toggle">
        {{ t('workspace.darkSidebar') }}
        <t-switch :aria-label="t('workspace.darkSidebar')" :value="preferences.darkSidebar"
          @change="emit('change',{darkSidebar:$event===true})" />
      </div>
      <div v-if="field==='tableDensity'" class="preference-toggle">
        {{ t('workspace.tableStripe') }}
        <t-switch :aria-label="t('workspace.tableStripe')" :value="preferences.tableStripe"
          @change="emit('change',{tableStripe:$event===true})" />
      </div>
    </template>
    <section class="preference-section motion-preferences" :aria-label="t('motion.title')">
      <strong>{{ t('motion.title') }}</strong>
      <div class="preference-toggle">
        {{ t('motion.enabled') }}
        <t-switch :aria-label="t('motion.enabled')" :value="preferences.motionEnabled"
          @change="emit('change', { motionEnabled: $event === true })" />
      </div>
      <div v-for="{ field, label, items } in motionFields" :key="field" class="motion-option">
        <span>{{ label }}</span>
        <AdaptiveSelect :aria-label="label" :disabled="!preferences.motionEnabled" :options="items"
          :model-value="preferences[field]" @change="emit('change', { [field]: $event })" />
      </div>
    </section>
    <template #footer>
      <t-button @click="emit('reset')" variant="outline" theme="default"><template #icon><component :is="RefreshLeft" /></template>{{ t('workspace.reset') }}</t-button>
    </template>
  </t-drawer>
</template>
<style scoped>
.preference-section { display:grid; grid-template-columns:minmax(0,1fr); gap:var(--gap); margin-top:var(--panel-inset); padding-top:var(--panel-inset); border-top:1px solid var(--hair); font-size:var(--td-font-size-body-medium) }
.preference-section :deep(.t-radio-group.t-radio-group--filled) {
  display:flex; flex-wrap:nowrap; align-items:stretch; width:100%; min-width:0; padding:4px; border-radius:12px;
}
.preference-section :deep(.t-radio-group--filled .t-radio-button) {
  flex:1 1 0; min-width:0; height:auto; min-height:28px; padding:4px; justify-content:center;
  text-align:center; white-space:normal; overflow-wrap:anywhere; line-height:20px; border-radius:8px;
}
.preference-section :deep(.t-radio-group--filled .t-radio-button.t-is-checked) { color:var(--accent); font-weight:600; }
.preference-section :deep(.t-radio-group__bg-block) { border-radius:8px; box-shadow:0 1px 4px var(--border) }
.preference-toggle { display:flex; align-items:center; justify-content:space-between; margin-top:var(--gap); font-size:var(--td-font-size-body-medium) }
.motion-preferences .preference-toggle { margin:0 }
.motion-option { display:grid; grid-template-columns:minmax(0,1fr) minmax(0,1.15fr); align-items:center; gap:var(--gap) }
.motion-option span { overflow-wrap:anywhere }
@media (max-width:350px) { .motion-option { grid-template-columns:1fr; gap:4px } }
</style>
