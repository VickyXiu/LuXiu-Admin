<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { CloseIcon as Close } from 'tdesign-icons-vue-next'
import { computed, onMounted, ref } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import ListQueryError from '../../../components/ListQueryError.vue'
import SysDict from '../../../components/SysDict.vue'
import { useSessionStore, type Menu } from '../../tenancy/composables/sessionStore'
import { displayError, request, type Row } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { t, listSeparator } from '../../configuration/composables/messageStore'
import { activeLanguages } from '../../configuration/composables/activeLanguagesStore'
import { menuTitle } from '../../../layout/contextMenu'
import { flatten, dictionaries, hasDirectoryId, labelKey, resources, scopedMenus, visibleFields, type Resource } from '../model/resources'
import EmployeeActions from './EmployeeActions.vue'
import ChangeRecord from '../../operations/components/ChangeRecord.vue'
import MenuChoices from '../../configuration/components/MenuChoices.vue'

const props = defineProps<{ resource:Resource; id:string }>()
const emit = defineEmits<{ close:[]; changed:[] }>()
const session = useSessionStore()
const record = ref<Row>()
const menus = ref<Menu[]>([])
const organizations = ref(new Map<string,string>())
const permissions = computed(() => new Map(flatten(menus.value).filter(m => m.permissionCode)
  .map(m => [m.permissionCode, menuTitle(m as Menu)])))
function names(values?:string[]) {
  return values?.map(name => name?.trim() || '—').join(listSeparator()) || '—'
}
function orgNames(ids?:string[]) {
  return ids?.map(id => organizations.value.get(id)?.trim() || '—').join(listSeparator()) || '—'
}
const error = ref('')
const resource = props.resource
const title = computed(() => resource === 'roles' ? t('roles.details') : t(resources[resource].title) + ' · ' + t('common.detail'))
const fields = computed(() => visibleFields(resource,record.value!,true).filter(key => !['menuIds','isAdmin','permissionScopes'].includes(key)))
function value(key:string) {
  const row = record.value!
  if (typeof row[key] === 'boolean') return t(row[key] ? 'common.yes' : 'common.no')
  if (key === 'leaderUserId') return row.leaderName?.trim() || '—'
  if (key === 'managerUserId') return row.managerName?.trim() || '—'
  if (key === 'languageCode') return activeLanguages.value.find(lang => lang.code === row.languageCode)?.name?.trim() || '—'
  if (resource === 'users' && ['jobNum','joinDate','remark'].includes(key)) return row[key]?.trim() || '—'
  if (key === 'roleIds') return names(row.roleNames)
  if (key === 'customOrgIds') return orgNames(row.customOrgIds)
  if (key === 'expireTime') return dateTime(row[key])
  if (key === 'connection' || key === 'slaveConnections') {
    return t((key === 'connection' ? row.hasConnection : row.hasSlaveConnections) ? 'parameters.configured' : 'parameters.unconfigured')
  }
  if (key === 'extraOrgIds') return names(row.extraOrgNames)
  if (key === 'orgId') return row.orgName?.trim() || '—'
  if (key === 'posIds') return names(row.posNames)
  if (key === 'posId') return hasDirectoryId(row.posId) ? row.posName?.trim() || '—' : '—'
  if (Array.isArray(row[key])) return row[key].join(listSeparator()) || '—'
  return row[key] || row[key] === 0 ? row[key] : '—'
}
async function load() {
  error.value = ''
  try {
    const row = await request<Row>('/' + resource + '/' + props.id)
    if (row.id !== props.id) throw new Error(t('client.failed'))
    if (resource === 'roles' || resource === 'tenant-packages') {
      const [tree, orgs] = await Promise.all([
        request<Menu[]>('/' + resource + '/grantable-menus'),
        resource === 'roles' && ['dept.view','dept.manage','user.view','user.manage','role.manage'].some(code => session.allowed(code))
          && (row.customOrgIds?.length || row.permissionScopes?.some((scope:Row) => scope.customOrgIds?.length))
          ? request<Row[]>('/orgs/tree').catch(() => []) : [],
      ])
      organizations.value = new Map(flatten(orgs).map(org => [org.id,org.name]))
      menus.value = resource === 'roles' ? scopedMenus(tree,session.isSystem) : tree
    }
    record.value = row
  } catch (e) { error.value = displayError(e as Error) }
}
onMounted(load)
</script>
<template>
  <PageDialog :model-value="true" :title="title"
    align-center :width="resource === 'roles' || resource === 'tenant-packages' ? 'min(1040px,94vw)' : 'min(780px,94vw)'"
    :before-close="() => emit('close')">
    <div class="grid grid-cols-1 gap-4">
      <ListQueryError v-if="error" :error="error" retryable @retry="load" />
      <template v-else-if="record">
        <EmployeeActions v-if="resource === 'users'" :key="record.version" :row="record" @changed="load(); emit('changed')" />
        <dl class="detail-grid">
          <template v-for="key in fields" :key="key">
            <dt>{{ t(labelKey(key)) }}</dt>
            <dd>
              <SysDict v-if="dictionaries[key]" :code="resource === 'tenants' && key === 'status' ? 'tenant_status' : dictionaries[key]" :model-value="record[key]" />
              <template v-else>{{ value(key) }}</template>
            </dd>
          </template>
        </dl>
        <section v-if="resource === 'roles' || resource === 'tenant-packages'">
          <h3>{{ t('space.menuIds') }}</h3>
          <p v-if="!record.menuIds?.length">{{ t('roles.empty') }}</p>
          <MenuChoices :model-value="record.menuIds ?? []" :menus="menus" disabled />
        </section>
        <div v-for="scope in record.permissionScopes" :key="scope.permissionCode" class="inline-actions">
          <strong>{{ permissions.get(scope.permissionCode)?.trim() || '—' }}</strong>
          <SysDict code="data_scope" :model-value="scope.dataScope" /> <span v-if="scope.customOrgIds?.length">{{ orgNames(scope.customOrgIds) }}</span>
        </div>
        <ChangeRecord :row="record" />
      </template>
      <p v-else>{{ t('common.loading') }}</p>
    </div>
    <template #footer><t-button theme="default" variant="outline" @click="$emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
