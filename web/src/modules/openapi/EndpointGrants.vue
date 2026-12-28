<script setup lang="ts">
import { RefreshRight } from '@element-plus/icons-vue'
import { computed, ref, shallowRef, watch } from 'vue'
import { ElButton, ElCheckbox, ElOption, ElTag } from 'element-plus'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { flatten } from '../directory/resources'
import { collectPaginatedItems, displayError, request, type Row } from '../../utils/apiClient'
import type { OpenGrant } from '../../types/v1.generated'
import { policyLabel, targetField, type Endpoint } from './governance'

const props = defineProps<{ endpoints:Endpoint[]; scopes:string[]; readonly?:boolean; pending?:boolean }>()
const grants = defineModel<OpenGrant[]>({required:true})
const session = useSessionStore()
const platform = !!session.tenant?.isPlatform
const options = shallowRef<Row[]>([])
const loading = ref(false)
const error = ref('')
const selected = computed(() => props.scopes.map(code => {
  const endpoint = props.endpoints.find(e => e.code === code)
  const grant = grants.value.find(g => g.code === code)
  return { code, endpoint, grant, field:endpoint && targetField(endpoint) }
}))
function restrict(code:string, field:'tenantIds'|'orgIds', active:boolean) {
  const others = grants.value.filter(item => item.code !== code)
  grants.value = active ? [...others, {code,[field]:[]}] : others
}
const canRead = platform ? ['platform.tenants.view','platform.tenants.manage'].some(session.allowed)
  : ['dept.view','dept.manage','user.view','user.manage','role.manage'].some(session.allowed)
async function load() {
  if (!canRead || loading.value || props.readonly) return
  loading.value = true
  error.value = ''
  try {
    options.value = platform
      ? (await collectPaginatedItems<Row>((page,pageSize) => request('/tenants',{query:{page,pageSize}}),
          undefined,session.pagination.maxSize)).filter(row => !row.isPlatform)
      : flatten(await request<Row[]>('/orgs/tree')).filter(row => row.status === 1)
  } catch (e) { error.value = displayError(e as Error) }
  finally { loading.value = false }
}
watch(() => selected.value.some(row => row.grant && row.field), enabled => {
  if (enabled && !options.value.length) void load()
}, {immediate:true})
</script>
<template>
  <div class="full-line">
    <p v-if="!readonly" class="muted">{{ t('wave.scopeHint') }}</p>
    <p v-if="!selected.length">{{ t('openapi.noGrants') }}</p>
    <Transition name="form-feedback">
      <p v-if="error" role="alert">{{ error }} <el-button :icon="RefreshRight" link type="primary" @click="load">{{ t('common.retry') }}</el-button></p>
    </Transition>
    <article v-for="row in selected" :key="row.code">
      <div>
        <strong>{{ row.code }}</strong>
        <el-tag size="small" :type="row.endpoint?.policy?.enabled && !row.endpoint.policy.maintenance ? 'success' : 'info'">{{ policyLabel(row.endpoint?.policy) }}</el-tag>
        <div>{{ row.endpoint?.description }}</div>
        <small>{{ row.endpoint?.method }} {{ row.endpoint?.path }}</small>
      </div>
      <div v-if="readonly">
        <span v-if="row.grant">{{ t(row.grant.tenantIds ? 'openapi.tenantScope' : 'wave.orgRange') }} · {{ (row.grant.tenantIds || row.grant.orgIds)?.join(', ') }}</span>
        <span v-else>{{ t('wave.allTargets') }}</span>
      </div>
      <div v-else-if="row.field">
        <el-checkbox :model-value="!!row.grant" :disabled="pending" @change="restrict(row.code,row.field!,!!$event)">
          {{ t(platform ? 'openapi.selectedTenants' : 'wave.orgRange') }}
        </el-checkbox>
        <AdaptiveSelect v-if="row.grant" v-model="row.grant[row.field]" multiple filterable collapse-tags collapse-tags-tooltip
          :allow-create="!canRead || !!error" :multiple-limit="500" :loading="loading" :disabled="pending"
          :placeholder="t(!canRead || error ? 'wave.idEntry' : 'form.pick')" :aria-label="row.code + ' ' + t('wave.limited')">
          <el-option v-for="target in options" :key="target.id" :label="target.name + ' · ' + target.id" :value="target.id" />
        </AdaptiveSelect>
        <small v-else>{{ t('wave.allTargets') }}</small>
      </div>
      <span v-else>{{ t('wave.allTargets') }}</span>
    </article>
  </div>
</template>
<style scoped>
article { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(250px,100%),1fr)); gap:10px; padding:12px 0; border-top:1px solid var(--border); overflow-wrap:anywhere }
article > div { min-width:0 }
.el-tag { margin-inline-start:6px }
small { display:block; color:var(--muted) }
</style>
