<script setup lang="ts">
import { Button as TButton, Option as TOption } from 'tdesign-vue-next'
import { CheckIcon as Check } from 'tdesign-icons-vue-next'
import { computed, ref } from 'vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import SysDict from '../../../components/SysDict.vue'
import { t } from '../../configuration/composables/messageStore'
import { menuTitle } from '../../../layout/contextMenu'
import type { Menu } from '../../tenancy/composables/sessionStore'
import type { Row } from '../../../utils/apiClient'
import type { PermissionScope } from '../../../types/v1.generated'
import { flatten } from '../model/resources'

const props = defineProps<{ menus:Menu[]; ids:string[]; orgs:Row[]; disabled:boolean }>()
const model = defineModel<PermissionScope[]>({required:true})
const bulk = ref<number>()
const selected = computed(() => {
  const ids = new Set(props.ids)
  const map = new Map<string,string>()
  for (const row of flatten(props.menus)) {
    if (ids.has(row.id) && row.permissionCode) map.set(row.permissionCode,menuTitle(row)?.trim() || '—')
  }
  return [...map].map(([code,label]) => ({code,label,scope:model.value.find(v=>v.permissionCode===code)}))
})
function apply(codes:string[],value?:number) {
  const updated = model.value.filter(v => !codes.includes(v.permissionCode!))
  if (value) for (const permissionCode of codes) updated.push({permissionCode,dataScope:value,customOrgIds:[]})
  model.value = updated
}
</script>
<template>
  <section v-if="selected.length" class="scopes full-line">
    <strong>{{ t('wave.scopes') }}</strong>
    <div class="scope-row">
      <SysDict v-model="bulk" code="data_scope" mode="select" numeric :filter="o=>Number(o.value)!==5" :disabled="disabled" :aria-label="t('wave.scopes')" />
      <t-button theme="default" variant="outline" :disabled="disabled || !bulk" @click="apply(selected.map(v=>v.code),bulk)"><template #icon><Check /></template>{{ t('wave.apply') }}</t-button>
    </div>
    <div v-for="item in selected" :key="item.code" class="scope-row">
      <span>{{ item.label }}</span>
      <SysDict :model-value="item.scope?.dataScope" code="data_scope" numeric clearable mode="select" :disabled="disabled"
        :aria-label="t('permissions.scopeFor',{name:item.label})" :placeholder="t('wave.inherit')" @update:model-value="v=>apply([item.code],Number(v))" />
      <AdaptiveSelect v-if="item.scope?.dataScope===5" v-model="item.scope.customOrgIds" multiple filterable :disabled="disabled" :aria-label="t('permissions.departmentsFor',{name:item.label})" :placeholder="t('permissions.chooseOrgs')">
        <t-option v-for="o in orgs" :key="o.value" :label="o.label" :value="o.value" :disabled="o.disabled" />
      </AdaptiveSelect>
    </div>
  </section>
</template>
<style scoped>
.scopes { display:grid; gap:8px; max-height:40dvh; overflow:auto }
.page-dialog .scopes { max-height:none; overflow:visible }
.scope-row { display:grid; gap:8px; align-items:center; grid-template-columns:repeat(auto-fit,minmax(min(180px,100%),1fr)); overflow-wrap:anywhere }
</style>
