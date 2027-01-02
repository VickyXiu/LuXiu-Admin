<script setup lang="ts">
import TableEmpty from '../components/TableEmpty.vue'
import { PageDialog } from '../components/PageOverlays'
import AdaptiveSelect from '../components/AdaptiveSelect'
import { Button as TButton, Option as TOption } from 'tdesign-vue-next'
import { computed, ref } from 'vue'
import { useRouter } from 'vue-router'
import { CloseIcon as Close, RollbackIcon, SwapIcon as Switch } from 'tdesign-icons-vue-next'
import { request } from '../utils/apiClient'
import { useSessionStore, type Tenant } from '../modules/tenancy/composables/sessionStore'
import { t } from '../modules/configuration/composables/messageStore'
import { useRequestError } from '../hooks/useRequestError'

const showRequestError = useRequestError()

const props = defineProps<{ confirm: () => Promise<boolean> }>()
const session = useSessionStore()
const router = useRouter()
const open = ref(false)
const pending = ref(false)
const choices = ref<Tenant[]>([])
const selected = ref('')
const managing = computed(() => session.isSuperAdmin && !!session.actingTenant)
const name = computed(() => session.isSystem ? t('workspace.platform') : session.tenant?.name)
const switchHint = computed(() => t('space.switch') + ' · ' + name.value)
const managementNotice = computed(() => {
  const role = t('platform.users.superAdmin')
  const operator = session.current?.realName?.trim()
  return t('platform.impersonationBanner', {
    actor: operator && operator !== role ? role + ' · ' + operator : role,
    tenant: session.actingTenant?.name?.trim() || name.value,
  })
})
async function show() {
  if (pending.value) return
  pending.value = true
  try {
    choices.value = (await request<Tenant[]>('/tenants/switchable')).filter(item => item.id && item.id !== '0')
    selected.value = session.isSystem ? '' : session.tenant?.id ?? ''
    open.value = true
  } catch (e) { showRequestError(e) }
  finally { pending.value = false }
}
async function change(target: string) {
  if (pending.value || !target || target === session.tenant?.id) return
  pending.value = true
  try {
    if (!await props.confirm()) return
    await session.changeTenant(target, user => router.replace(user.mustChangePassword ? '/account' : '/home'))
    open.value = false
  } catch (e) {
    showRequestError(e)
    if (!session.current) await router.replace('/login')
  } finally { pending.value = false }
}
</script>

<template>
  <div v-if="managing" class="tenant-management-banner">
    <span role="status" class="min-w-0 wrap-anywhere">{{ managementNotice }}</span>
    <t-button theme="primary" variant="outline" size="small" :disabled="pending || !session.current?.canSwitchTenant" @click="change('0')">
      <template #icon><RollbackIcon /></template>{{ t('platform.exitImpersonation') }}
    </t-button>
  </div>
  <t-button variant="text" v-else-if="session.current?.canSwitchTenant" class="tenant-chip" :disabled="pending" :title="switchHint"
    :aria-label="switchHint" @click="show"><template #icon><component :is="Switch" /></template>{{ name }}</t-button>
  <span v-else class="tenant-chip" :title="name"><span>{{ name }}</span></span>
  <PageDialog v-if="!managing" v-model="open" :title="t('space.switch')" width="min(440px,94vw)"
    :close-on-click-modal="!pending" :close-on-press-escape="!pending" :show-close="!pending">
    <TableEmpty v-if="!choices.length" />
    <AdaptiveSelect v-else v-model="selected" :aria-label="t('space.tenant')" filterable :disabled="pending">
      <t-option v-for="item in choices" :key="item.id" :value="item.id" :label="item.name + ' · ' + item.code"
        :disabled="item.status != null && Number(item.status) !== 1" />
    </AdaptiveSelect>
    <template #footer>
      <t-button :disabled="pending" @click="open = false" variant="outline" theme="default"><template #icon><component :is="Close" /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :loading="pending" :disabled="!selected || selected === session.tenant?.id" @click="change(selected)"><template #icon><component :is="Switch" /></template>{{ t('space.switch') }}</t-button>
    </template>
  </PageDialog>
</template>

<style scoped>
.tenant-management-banner {
  display:flex; align-items:center; justify-content:space-between; gap:8px; min-width:0;
  padding:8px var(--gutter); border-block-end:1px solid var(--border);
  background:var(--hover); color:var(--ink); font-size:var(--td-font-size-body-small); font-weight:500;
}
.tenant-management-banner .t-button { flex:none; max-width:100%; height:auto; min-height:28px; white-space:normal }
@media (max-width:640px) {
  .tenant-management-banner { flex-direction:column; align-items:stretch; padding-inline:12px }
  .tenant-management-banner .t-button { align-self:flex-start; min-height:32px }
}
.tenant-chip { display:flex; align-items:center; gap:4px; max-width:clamp(86px,14vw,220px); font-size:var(--td-font-size-body-small); color:var(--text); background:var(--hover); border:0; padding:8px 8px; border-radius:8px }
.tenant-chip.t-button { flex: 0 1 auto; min-block-size: 0; color: var(--text); }
.tenant-chip :deep(> span) { display:block; overflow:hidden; white-space:nowrap; text-overflow:ellipsis }
.tenant-chip :deep(.t-icon) { color:var(--accent) }
@media(max-width:370px) { .tenant-chip { max-width:68px; padding-inline:4px } }
</style>
