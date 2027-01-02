<script setup lang="ts">
import { Button as TButton, Checkbox as TCheckbox, Tag as TTag } from 'tdesign-vue-next'
import { RefreshIcon as RefreshRight } from 'tdesign-icons-vue-next'
import { computed } from 'vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { useDirectoryChoices } from '../../organization/composables/useDirectoryChoices'
import { displayError } from '../../../utils/apiClient'
import type { OpenGrant } from '../../../types/v1.generated'
import { policyLabel, targetField, type Endpoint } from '../api/governance'

const props = defineProps<{ endpoints:Endpoint[]; scopes:string[]; readonly?:boolean; pending?:boolean }>()
const grants = defineModel<OpenGrant[]>({required:true})
const session = useSessionStore()
const platform = session.isSystem
const selected = computed(() => props.scopes.map(code => {
  const endpoint = props.endpoints.find(e => e.code === code)
  const grant = grants.value.find(g => g.code === code)
  return { code, endpoint, grant, field:endpoint && targetField(endpoint) }
}))
const { visible, pagination } = useLocalPagination(() => selected.value, [() => props.scopes])
function restrict(code:string, field:'tenantIds'|'orgIds', active:boolean) {
  const others = grants.value.filter(item => item.code !== code)
  grants.value = active ? [...others, {code,[field]:[]}] : others
}
const { canRead, options, loading, problem, reload } = useDirectoryChoices(platform ? 'tenant' : 'org',
  () => selected.value.some(row => row.grant && row.field))
const targetNames = computed(() => new Map(options.value.map(item => [item.value,item.label])))
function grantNames(grant:OpenGrant) {
  return (grant.tenantIds ?? grant.orgIds)?.map(id => targetNames.value.get(id) || '—').join(' · ') || '—'
}
</script>
<template>
  <div class="full-line min-w-0">
    <p v-if="!readonly" class="muted mb-3">{{ t('wave.scopeHint') }}</p>
    <p v-if="!selected.length">{{ t('openapi.noGrants') }}</p>
    <Transition name="form-feedback">
      <p v-if="problem" role="alert">{{ displayError(problem) }} <t-button theme="primary" variant="text" @click="reload()"><template #icon><RefreshRight /></template>{{ t('common.retry') }}</t-button></p>
    </Transition>
    <template v-if="selected.length">
      <AdaptiveTable class="selected-interfaces" :data="visible" row-key="code" size="small" data-card-below="560">
        <RecordColumn :title="t('openapi.endpoint')" min-width="180">
          <template #default="{ row }">
            <strong>{{ row.endpoint?.description?.trim() || '—' }}</strong>
            <small class="block text-muted">{{ row.endpoint?.method }} {{ row.endpoint?.path }}</small>
          </template>
        </RecordColumn>
        <RecordColumn :title="t('common.status')" min-width="128">
          <template #default="{ row }">
            <t-tag variant="light-outline" :theme="row.endpoint?.policy?.maintenance ? 'warning' : row.endpoint?.policy?.enabled ? 'success' : 'default'">{{ policyLabel(row.endpoint?.policy) }}</t-tag>
          </template>
        </RecordColumn>
        <RecordColumn :title="t('integrations.scopes')" min-width="252" :ellipsis="false">
          <template #default="{ row }">
            <template v-if="readonly">
              <span v-if="row.grant">{{ t(row.grant.tenantIds ? 'openapi.tenantScope' : 'wave.orgRange') }} · {{ grantNames(row.grant) }}</span>
              <span v-else>{{ t('wave.allTargets') }}</span>
            </template>
            <div v-else-if="row.field" class="grid min-w-0 gap-1">
              <t-checkbox :checked="!!row.grant" :disabled="pending || !canRead || !!problem || loading" @change="restrict(row.code,row.field,!!$event)">
                {{ t(platform ? 'openapi.selectedTenants' : 'wave.orgRange') }}
              </t-checkbox>
              <AdaptiveSelect v-if="row.grant" v-model="row.grant[row.field]" multiple filterable collapse-tags collapse-tags-tooltip
                :options="options" :multiple-limit="500" :loading="loading" :disabled="pending || !canRead || !!problem"
                :placeholder="t('form.pick')" :aria-label="(row.endpoint?.description || '—') + ' ' + t('wave.limited')" />
              <small v-else>{{ t('wave.allTargets') }}</small>
            </div>
            <span v-else>{{ t('wave.allTargets') }}</span>
          </template>
        </RecordColumn>
      </AdaptiveTable>
      <ListPagination v-bind="pagination" />
    </template>
  </div>
</template>
