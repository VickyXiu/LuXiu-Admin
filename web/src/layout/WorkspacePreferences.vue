<script setup lang="ts">
import { computed } from 'vue'
import { ElButton, ElDrawer, ElSegmented, ElSelect, ElSwitch } from 'element-plus'
import { RefreshLeft } from '@element-plus/icons-vue'
import AppearanceControls from '../components/AppearanceControls.vue'
import { t } from '../modules/localization/locale'
import { motionOptions, options, type WorkspaceOptions } from './useWorkspaceOptions'

const open = defineModel<boolean>()
defineProps<{ preferences: WorkspaceOptions }>()
const emit = defineEmits<{ change: [patch: Partial<WorkspaceOptions>]; reset: [] }>()
const motionFields = computed(() => (Object.keys(motionOptions) as (keyof typeof motionOptions)[]).map(field => ({
  field,
  label: t('motion.' + field),
  items: motionOptions[field].map(value => ({ value, label: t('motion.' + value) })),
})))
</script>

<template>
  <el-drawer v-model="open" append-to-body destroy-on-close size="min(380px,100vw)" :title="t('workspace.preferences')">
    <AppearanceControls inline />
    <template v-for="(values,field) in options" :key="field">
      <section class="preference-section">
        <strong>{{ t('workspace.'+field) }}</strong>
        <el-segmented block :aria-label="t('workspace.'+field)" :model-value="preferences[field]"
          :options="values.map(value => ({ value, label:t('workspace.'+value) }))"
          @change="emit('change',{[field]:$event})" />
      </section>
      <div v-if="field==='layoutMode'" class="preference-toggle">
        {{ t('workspace.darkSidebar') }}
        <el-switch :aria-label="t('workspace.darkSidebar')" :model-value="preferences.darkSidebar"
          @change="emit('change',{darkSidebar:$event===true})" />
      </div>
      <div v-if="field==='tableDensity'" class="preference-toggle">
        {{ t('workspace.tableStripe') }}
        <el-switch :aria-label="t('workspace.tableStripe')" :model-value="preferences.tableStripe"
          @change="emit('change',{tableStripe:$event===true})" />
      </div>
    </template>
    <section class="preference-section motion-preferences" :aria-label="t('motion.title')">
      <strong>{{ t('motion.title') }}</strong>
      <div class="preference-toggle">
        {{ t('motion.enabled') }}
        <el-switch :aria-label="t('motion.enabled')" :model-value="preferences.motionEnabled"
          @change="emit('change', { motionEnabled: $event === true })" />
      </div>
      <div v-for="{ field, label, items } in motionFields" :key="field" class="motion-option">
        <span>{{ label }}</span>
        <el-select :aria-label="label" :disabled="!preferences.motionEnabled" :options="items"
          :model-value="preferences[field]" @change="emit('change', { [field]: $event })" />
      </div>
    </section>
    <template #footer>
      <el-button :icon="RefreshLeft" @click="emit('reset')">{{ t('workspace.reset') }}</el-button>
    </template>
  </el-drawer>
</template>
<style scoped>
.preference-section { display:grid; gap:var(--gap); margin-top:var(--panel-inset); padding-top:var(--panel-inset); border-top:1px solid var(--hair); font-size:14px }
.preference-section :deep(.el-segmented__item) { min-height:calc(34px + 2 * var(--density-step)); font-size:13px }
.preference-toggle { display:flex; align-items:center; justify-content:space-between; margin-top:var(--gap); font-size:14px }
.motion-preferences .preference-toggle { margin:0 }
.motion-option { display:grid; grid-template-columns:minmax(0,1fr) minmax(0,1.15fr); align-items:center; gap:var(--gap) }
.motion-option span { overflow-wrap:anywhere }
@media (max-width:350px) { .motion-option { grid-template-columns:1fr; gap:4px } }
</style>
