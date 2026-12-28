<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElButton, ElDialog, ElOption } from 'element-plus'
import { Close, Switch } from '@element-plus/icons-vue'
import AdaptiveSelect from '../components/AdaptiveSelect'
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
async function show() {
  if (pending.value) return
  pending.value = true
  try {
    choices.value = await request<Tenant[]>('/tenants/switchable')
    selected.value = session.tenant?.id ?? ''
    open.value = true
  } catch (e) { showRequestError(e) }
  finally { pending.value = false }
}
async function change() {
  if (pending.value || !selected.value || selected.value === session.tenant?.id) return
  pending.value = true
  try {
    if (!await props.confirm()) return
    await session.changeTenant(selected.value, user => router.replace(user.mustChangePassword ? '/account' : '/home'))
    open.value = false
  } catch (e) {
    showRequestError(e)
    if (!session.current) await router.replace('/login')
  } finally { pending.value = false }
}
</script>

<template>
  <el-button text :icon="Switch" v-if="session.current?.canSwitchTenant" class="tenant-chip" :disabled="pending" :title="t('space.switch') + ' · ' + session.tenant?.name"
    :aria-label="t('space.switch') + ' · ' + session.tenant?.name" @click="show">{{ session.tenant?.name }}</el-button>
  <span v-else class="tenant-chip" :title="session.tenant?.name"><span>{{ session.tenant?.name }}</span></span>
  <el-dialog v-model="open" :title="t('space.switch')" width="min(440px,94vw)" append-to-body
    :before-close="done => !pending && done()">
    <AdaptiveSelect v-model="selected" :aria-label="t('space.tenant')" filterable :disabled="pending">
      <el-option v-for="item in choices" :key="item.id" :value="item.id" :label="item.name + ' · ' + item.code"
        :disabled="item.status != null && Number(item.status) !== 1" />
    </AdaptiveSelect>
    <template #footer>
      <el-button :icon="Close" :disabled="pending" @click="open = false">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Switch" type="primary" :loading="pending" :disabled="!selected || selected === session.tenant?.id" @click="change">{{ t('space.switch') }}</el-button>
    </template>
  </el-dialog>
</template>

<style scoped>
.tenant-chip { display:flex; align-items:center; gap:4px; max-width:clamp(86px,14vw,220px); font-size:13px; color:var(--text); background:var(--hover); border:0; padding:6px 8px; border-radius:8px }
.tenant-chip.el-button { flex: 0 1 auto; min-block-size: 0; color: var(--text); }
.tenant-chip :deep(> span) { display:block; overflow:hidden; white-space:nowrap; text-overflow:ellipsis }
.tenant-chip :deep(.el-icon) { color:var(--accent) }
@media(max-width:370px) { .tenant-chip { max-width:68px; padding-inline:5px } }
</style>
