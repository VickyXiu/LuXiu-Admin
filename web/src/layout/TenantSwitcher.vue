<script setup lang="ts">
import AdaptiveSelect from '../components/AdaptiveSelect'
import { Button as TButton, Dialog as TDialog, Option as TOption } from 'tdesign-vue-next'
import { computed, ref } from 'vue'
import { useRouter } from 'vue-router'
import { CloseIcon as Close, SwapIcon as Switch } from 'tdesign-icons-vue-next'
import { request } from '../utils/apiClient'
import { useSessionStore, type Tenant } from '../modules/identity/stores/sessionStore'
import { t } from '../modules/localization/messages'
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
const switchHint = computed(() => managing.value
  ? t('platform.impersonationBanner', { actor: session.current?.realName, tenant: session.actingTenant?.name }) + ' · ' + t('platform.exitImpersonation')
  : t('space.switch') + ' · ' + name.value)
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
  <t-button variant="text" v-if="session.current?.canSwitchTenant" class="tenant-chip" :disabled="pending" :title="switchHint"
    :aria-label="switchHint" @click="managing ? change('0') : show()"><template #icon><component :is="Switch" /></template>{{ managing ? t('platform.exitImpersonation') + ' · ' + name : name }}</t-button>
  <span v-else class="tenant-chip" :title="name"><span>{{ name }}</span></span>
  <t-dialog attach="body" placement="center" dialog-class-name="page-dialog" v-model:visible="open" :header="t('space.switch')" width="min(440px,94vw)"
    :close-on-overlay-click="!pending" :close-on-esc-keydown="!pending" :close-btn="!pending">
    <p v-if="!choices.length" class="muted">{{ t('common.noRecords') }}</p>
    <AdaptiveSelect v-else v-model="selected" :aria-label="t('space.tenant')" filterable :disabled="pending">
      <t-option v-for="item in choices" :key="item.id" :value="item.id" :label="item.name + ' · ' + item.code"
        :disabled="item.status != null && Number(item.status) !== 1" />
    </AdaptiveSelect>
    <template #footer>
      <t-button :disabled="pending" @click="open = false" variant="outline" theme="default"><template #icon><component :is="Close" /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :loading="pending" :disabled="!selected || selected === session.tenant?.id" @click="change(selected)"><template #icon><component :is="Switch" /></template>{{ t('space.switch') }}</t-button>
    </template>
  </t-dialog>
</template>

<style scoped>
.tenant-chip { display:flex; align-items:center; gap:4px; max-width:clamp(86px,14vw,220px); font-size:13px; color:var(--text); background:var(--hover); border:0; padding:8px 8px; border-radius:8px }
.tenant-chip.t-button { flex: 0 1 auto; min-block-size: 0; color: var(--text); }
.tenant-chip :deep(> span) { display:block; overflow:hidden; white-space:nowrap; text-overflow:ellipsis }
.tenant-chip :deep(.t-icon) { color:var(--accent) }
@media(max-width:370px) { .tenant-chip { max-width:68px; padding-inline:4px } }
</style>
